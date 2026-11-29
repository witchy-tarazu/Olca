using System;
using Olca.Core.Logic.Integration;
using Olca.Unity;

namespace Olca.Application.Management
{
    /// <summary>表示から独立した攻略の所有範囲。新たなUpdateや時計は作らず、既存時計を引き受ける。</summary>
    public sealed class GameplayRuntimeSession : IDisposable
    {
        private object driver;
        private object owner;
        private bool stopped, pumping, ownsLoop = true;
        public UnityLogicalLoop Loop { get; }
        public UnityInputProvider Input { get; private set; }
        public UnityRandomProvider Random { get; private set; }
        public UnityLogger Logger { get; private set; }
        public DungeonBattleManager Dungeon { get; private set; }
        public bool IsStopped => stopped;
        public GameplayRuntimeSession(object driver, UnityLogicalLoop loop)
        { this.driver = driver ?? throw new ArgumentNullException(nameof(driver)); Loop = loop ?? throw new ArgumentNullException(nameof(loop)); }
        internal void Claim(object candidate)
        { if (stopped) throw new ObjectDisposedException(nameof(GameplayRuntimeSession)); if (owner != null && !ReferenceEquals(owner,candidate)) throw new InvalidOperationException("攻略runtimeの所有者が重複しています"); owner=candidate; }
        public void Initialize(int? seed)
        {
            if (stopped) throw new ObjectDisposedException(nameof(GameplayRuntimeSession));
            if (Input != null) throw new InvalidOperationException("攻略入力は既に生成されています");
            Random = seed.HasValue ? new UnityRandomProvider(seed.Value) : new UnityRandomProvider();
            Logger = new UnityLogger(); Input = new UnityInputProvider();
        }
        public DungeonBattleManager CreateDungeon(Func<DungeonBattleManager> factory)
        {
            if (stopped || Input == null) throw new InvalidOperationException("攻略runtimeが開始できません");
            if (Dungeon != null) throw new InvalidOperationException("攻略Coreが重複しています");
            return Dungeon = (factory ?? throw new ArgumentNullException(nameof(factory)))() ?? throw new InvalidOperationException("攻略Coreがありません");
        }
        public void ReplaceDungeon(DungeonBattleManager dungeon)
        { if (stopped || Input == null) throw new InvalidOperationException("攻略runtimeは停止中です"); Dungeon=dungeon??throw new ArgumentNullException(nameof(dungeon)); }
        public void Pump(object caller,bool active,Action<long,int,LogicalInput> tick,Func<bool> canAdvance,Func<bool> advanceHeldTime)
        {
            if (stopped) return;
            if (Input==null || !ReferenceEquals(caller,driver) || pumping) throw new InvalidOperationException("攻略runtimeの更新所有者が不正です");
            pumping=true;
            try { Loop.PumpTimestamped(active,Input.CaptureTimestamped(),tick,canAdvance,advanceHeldTime); }
            finally { pumping=false; }
        }
        // 起動失敗は既存Controllerの再試行用時計へ所有を戻す。通常終了やView再生成では使わない。
        public void ReturnLoopForInitializationRetry() { ownsLoop=false; Dispose(); }
        public void Dispose()
        {
            if (stopped) return; stopped=true;
            if(Input!=null){Input.Dispose();Input.GamepadGameplayActive=null;Input.GamepadContext=null;Input.GamepadPauseAvailable=null;}
            if(ownsLoop) Loop.Dispose();
            Dungeon?.SuspendForCheckpoint(); Dungeon=null;Input=null;owner=null;driver=null;Random=null;Logger=null;
        }
    }
}

namespace Olca.Application.Management
{
    /// <summary>外界Sessionの単一時計。hostは借用して駆動し、View終了では時計/位置を破棄しない。</summary>
    public sealed class OutsideExplorationRuntime : System.IDisposable
    {
        private readonly Olca.Core.Logic.Integration.OutsideExplorationSession session;
        private Olca.Unity.UnityLogicalLoop loop;
        private object driver;private Olca.Unity.UnityInputProvider input;private System.Action<int> itemUse;
        private bool disposed,active,armed,pumping,covered,resumeSelection;
        private bool focusActive=true;
        private bool directionRequested,directionResumed,chargeResumed;private int directionDelay;
        public bool ResumeDirectionAfterExplicitPause(object owner){if(disposed||!ReferenceEquals(driver,owner)||!focusActive||!covered||active||!session.IsPresented)return false;directionRequested=true;return true;}
        public void CancelDirectionResume(object owner){if(ReferenceEquals(driver,owner)){directionRequested=directionResumed=chargeResumed=false;directionDelay=0;}}
        private readonly Olca.Core.Logic.Integration.OutsideSelectionRepeat selection=new Olca.Core.Logic.Integration.OutsideSelectionRepeat();
        public void SetCovered(object owner,bool value){if(!ReferenceEquals(driver,owner)||covered==value)return;if(covered&&!value)resumeSelection=true;covered=value;if(value){ClearRedraw502();directionRequested=directionResumed=chargeResumed=false;directionDelay=0;session.CancelAttackReservation();session.CancelChargeInput();}}
        public void ResetInputForFocus(object owner,bool focused=true){if(!disposed&&ReferenceEquals(driver,owner)){focusActive=focused;if(!focused){armed=false;ClearRedraw502();}CancelDirectionResume(owner);session.CancelChargeInput();session.CancelAttackReservation();loop?.ReleaseInput();}}
        private Olca.Core.Logic.Integration.OutsideExplorationCards redrawCards502;private long redrawRevision502;private int redrawCost502;private object redrawToken502;private bool redrawReady502;
        private void ClearRedraw502(){redrawCards502=null;redrawCost502=0;redrawToken502=null;redrawReady502=false;}
        public bool CanQueueTrialRedraw502(object owner,int cost)=>cost>0&&!disposed&&ReferenceEquals(driver,owner)&&active&&armed&&focusActive&&!covered&&!Olca.Unity.GameplayPause.InputBlocked&&redrawCards502==null&&session.CanRedrawTrialHand502&&session.Core.CardGauge.CurrentUnits>=(long)cost*Olca.Core.Logic.Integration.OutsideCardGauge.UnitsPerPoint;
        public bool QueueTrialRedraw502(object owner,int cost)
        {
            if(!CanQueueTrialRedraw502(owner,cost))return false;
            redrawCards502=session.Cards;redrawRevision502=session.Cards.HandRevision;redrawCost502=cost;
            // 描画の遅延時もクリックより前の未処理frameへ先行させない。取消後の旧commandは世代トークンで無効にする。
            var token=redrawToken502=new object();redrawReady502=false;
            loop.QueueTimestampedCommand(input.PointerClickTimestamp,()=>{if(ReferenceEquals(token,redrawToken502))redrawReady502=true;});return true;
        }
        public long Frame=>loop?.Clock.Frame??0;
        public OutsideExplorationRuntime(Olca.Core.Logic.Integration.OutsideExplorationSession session){this.session=session??throw new System.ArgumentNullException(nameof(session));}
        public void Attach(object owner,Olca.Unity.UnityInputProvider provider,System.Action<int> useItem=null)
        {
            if(disposed)throw new System.ObjectDisposedException(nameof(OutsideExplorationRuntime));
            if(owner==null||provider==null)throw new System.ArgumentNullException(nameof(owner));
            if(driver!=null&&!ReferenceEquals(driver,owner))throw new System.InvalidOperationException("外界driverが重複しています");
            if(loop==null)loop=new Olca.Unity.UnityLogicalLoop(true,()=>active&&session.IsPresented&&!session.IsEnded&&session.Player?.IsDead!=true);session.EnableTrialNormalKick();session.EnableTrialHitStop();driver=owner;input=provider;itemUse=useItem;covered=resumeSelection=false;selection.Reset();Reset();
        }
        private void Reset(){ClearRedraw502();directionRequested=directionResumed=chargeResumed=false;directionDelay=0;session.CancelAttackReservation();session.CancelChargeInput();active=false;armed=false;loop?.Observe(false);loop?.ReleaseInput();input?.CaptureTimestamped();input?.QueueSnapshot();}
        public void Detach(object owner){if(!ReferenceEquals(driver,owner))return;Reset();selection.Reset();covered=resumeSelection=false;driver=null;input=null;itemUse=null;}
        public void Pump(object owner,bool canPlay)
        {
            if(disposed||!ReferenceEquals(driver,owner)||pumping)return;
            pumping=true;
            try{
                if(!canPlay||session.Player?.IsDead==true){ClearRedraw502();if(active)Reset();loop.Observe(false);input.CaptureTimestamped();return;}
                if(!active){bool direction=directionRequested;Reset();directionResumed=chargeResumed=direction;directionDelay=direction?2:0;selection.Reset(resumeSelection);resumeSelection=false;active=true;}
                // 時刻順/floor/未来保留は既存loopだけが判断する。未採用イベントでneutralを解除しない。
                var samples=new System.Collections.Generic.List<Olca.Unity.TimestampedLogicalInput>();
                foreach(var entry in input.CaptureTimestamped()){
                    if(entry.Input==null){samples.Add(entry);continue;}var value=entry.Input.Copy();var filtered=value.Copy();if(filtered.HasSelectionSample)filtered.AnyKey=filtered.AnyKeyExceptSelection;
                    samples.Add(new Olca.Unity.TimestampedLogicalInput(entry.Timestamp,filtered,entry.Command));long time=entry.Timestamp;
                    samples.Add(new Olca.Unity.TimestampedLogicalInput(time,null,()=>selection.Queue(time,value.SelectionPreviousHeld,value.SelectionNextHeld,value.SelectionPreviousDown,value.SelectionNextDown,value.SelectionSnapshot,value.AnyKey,value.SelectionPreviousAt,value.SelectionNextAt)));
                }
                loop.PumpTimestamped(true,samples,(frame,ms,value)=>{
                    var redraw=redrawReady502?redrawCards502:null;long redrawRevision=redrawRevision502;int redrawCost=redrawCost502;if(redrawReady502)ClearRedraw502();
                    if(session.AdvanceHitStopFrame()){ClearRedraw502();return;}
                    bool selectionChanged=selection.AdvanceFrame(session.Cards,!Olca.Unity.GameplayPause.InputBlocked&&!session.IsDeckEditingLocation);
                    if(!armed&&focusActive&&!input.IsFocusResynchronizing&&value.HasInputSample&&!value.AnyKey&&System.Math.Abs(value.Horizontal)<.01f&&(!value.HasOutsideHorizontalSample||System.Math.Abs(value.OutsideHorizontal)<.01f))armed=true;
                    bool accept=armed&&!Olca.Unity.GameplayPause.InputBlocked;
                    int facing=session.Core.Facing;bool grounded=session.Core.IsGrounded;
                    bool move=accept&&session.AllowsTraversalInput;
                    // 明示再開の方向だけを別levelで採用する。共有Pause/Padのアクション遮断は解除しない。
                    bool direction=directionResumed&&directionDelay==0&&value.HasOutsideHorizontalSample&&!Olca.Unity.GameplayPause.IsPaused&&session.AllowsTraversalInput;
                    float horizontal=move?value.Horizontal:direction?value.OutsideHorizontal:0;
                    if(directionDelay>0)directionDelay--;
                    bool chargeInputAllowed=focusActive&&!input.IsFocusResynchronizing&&!Olca.Unity.GameplayPause.IsPaused&&(accept||chargeResumed);
                    if(armed)directionResumed=chargeResumed=false;
                    session.TickTraversal(horizontal,move&&value.JumpButtonDown,move&&value.JumpButton,move&&value.DashButtonDown,move&&value.DashButton);
                    bool requested=value.CardUseButtonDown;long cardAt=value.CardUsePressedAt;
                    if(accept&&!session.IsDeckEditingLocation&&value.OutsideHandPress>=0&&value.OutsideHandLease?.IsCurrent==true&&ReferenceEquals(value.OutsideHandLease.Core,session.Core)&&ReferenceEquals(value.OutsideHandOwner,session.Cards)&&value.OutsideHandRevision==session.Cards?.HandRevision){
                        int index=value.OutsideHandPress;if(index<session.Cards.Hand.Count){selectionChanged|=value.OutsideHandSelectionChanged;if(index!=session.Cards.SelectedIndex){session.Cards.TrySelect(index);selectionChanged=true;}else{cardAt=requested?(cardAt==0||value.OutsideHandPressedAt==0?0:System.Math.Max(cardAt,value.OutsideHandPressedAt)):value.OutsideHandPressedAt;requested=true;}}
                    }
                    var attackInput=value.Copy();attackInput.CardUseButtonDown=requested;attackInput.CardUsePressedAt=cardAt;
                    session.ProcessAttackInput(attackInput,selectionChanged,accept,chargeInputAllowed,out _);
                    // 試用UI要求は次の論理frameで一度だけ検査。同時操作は優先順位を製品仕様化せず拒否する。
                    if(redraw!=null&&accept&&!selectionChanged&&!requested&&!value.BasicAttackButton&&!value.ChargeHoldButton&&!value.JumpButton&&!value.DashButton&&!value.CustomScreenButtonDown&&!value.MenuConfirmButtonDown&&!value.MenuDecideButtonDown&&value.HorizontalDown==0&&value.TouchHorizontalDown==0&&!value.SelectionPreviousHeld&&!value.SelectionNextHeld&&!value.SelectionPreviousDown&&!value.SelectionNextDown&&value.OutsideHandPress<0&&value.OutsideItemDownMask==0&&!value.JumpButtonDown&&!value.DashButtonDown&&!value.BasicAttackButtonDown&&!value.BasicAttackButtonUp&&System.Math.Abs(horizontal)<.01f&&System.Math.Abs(value.Vertical)<.01f)
                        session.TryRedrawTrialHand502(redraw,redrawRevision,redrawCost);

                    if(accept&&session.CanPerformAttack&&itemUse!=null)for(int slot=0;slot<4;slot++)if((value.OutsideItemDownMask&(1<<slot))!=0){
                        // 既得frameは保持し、同期保存の待ち時間だけを次の観測から除外する。
                        loop.Observe(true);try{itemUse(slot);}finally{loop.Observe(false);}
                    }
                },()=>session.IsPresented&&!session.IsEnded&&session.Player?.IsDead!=true);
            }finally{pumping=false;}
        }
        public void Dispose(){if(disposed)return;disposed=true;Reset();driver=null;input=null;itemUse=null;loop?.Dispose();}
    }
}
