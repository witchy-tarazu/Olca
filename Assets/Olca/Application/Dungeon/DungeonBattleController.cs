using System.Linq;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using Cysharp.Threading.Tasks;
using Olca.Core.Logic.Integration;
using Olca.Core.Logic.Battle;
using Olca.Core.Logic.Dungeon;
using Olca.Core.Domain;
using Olca.Unity;
using Olca.Presentation.Field;
using Olca.Presentation.Battle;
using Olca.Presentation.CustomScreen;
using Olca.Presentation.Dungeon;
using Olca.Application.Battle;
using Vector2Int = Olca.Core.Domain.Vector2Int;

namespace Olca.Application.Dungeon
{
    /// <summary>
    /// ダンジョンとバトルの統合コントローラー
    ///
    /// 遷移方針（統合フィールド）:
    /// - GameFieldView がフィールド（プレイヤー・敵・グリッド）を世界空間で常時管理
    /// - バトル開始: 接敵アニメーション → HUD退場 → グリッド出現 → バトルCardUI登場
    /// - バトル終了: CardUI退場 → グリッド消滅 → HUD復帰
    ///
    /// バトル中の共通操作（カスタム画面開閉・ゲージ管理）は BattleSessionController に委譲する。
    /// </summary>
    public class DungeonBattleController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameFieldView gameFieldView;
        [SerializeField] private BattleView battleView;
        [SerializeField] private CustomScreenView customScreenView;

        [Header("Settings")]
        [SerializeField] private int dungeonCellCount = 20;
        [SerializeField] private int playerMaxHp = 100;
        [SerializeField] private int playerAttackPower = 10;
        [Tooltip("正の強靭度削りを受けなくなってから蓄積をリセットする論理フレーム数。仮値180=3秒。新規出撃に適用する。")]
        [SerializeField, Min(1)] private int playerPoiseRecoveryFrames = 180;
        [SerializeField] private float dashDistanceCells = 3f;  // ダッシュで進むマス数
        [SerializeField] private float dashCooldown = 0.1f;   // ダッシュのクールタイム（秒）

        [Header("戦闘の暫定調整値")]
        [Tooltip("敵味方共通ののけぞり論理フレーム数。仮値18=0.3秒。新規出撃用。")]
        [SerializeField, Min(1)] private int battleStaggerFrames = 18;
        [Tooltip("既定AI攻撃・基本攻撃・マグマの被弾後無敵。仮値600ms。共通のけぞり時間より長く設定する。カードの個別設定は変更しない。")]
        [SerializeField, Min(1)] private int commonHitInvincibilityMs = 600;
        [Tooltip("探索通常速度。旧10000から20%減速。ダッシュ速度/ジャンプ期間/戦闘移動時間は独立。") ]
        [SerializeField, Min(1)] private int explorationNormalSpeedMilliPerSecond = 8000;
        [SerializeField, Min(0)] private int swordPoiseDamage = 15;
        [SerializeField, Min(0)] private int bombPoiseDamage = 20;
        [SerializeField, Min(0)] private int fireSwordPoiseDamage = 30;
        [SerializeField, Min(1)] private int normalEnemyPoise = 30;
        [SerializeField, Min(1)] private int bossEnemyPoise = 60;
        [Tooltip("既定マップの敵の自然回復待ち。仮値180=3秒。外部マップ定義は上書きしない。")]
        [SerializeField, Min(1)] private int enemyPoiseRecoveryFrames = 180;

        [Header("クリア成長・超過変換の暫定値")]
        [SerializeField, Min(1)] private int clearExperience = 100;
        [SerializeField, Min(1)] private int experiencePerLevel = 100;
        [SerializeField, Min(1)] private int maximumPlayerLevel = 99;
        [SerializeField, Min(0)] private int hpGrowthPerLevel = 5;
        [SerializeField, Min(0)] private int attackGrowthPerLevel = 1;
        [SerializeField, Min(1)] private int standardOverflowTokens = 1;
        [SerializeField, Min(1)] private int limitedOverflowTokens = 2;
        [SerializeField, Min(1)] private int ultimateOverflowTokens = 3;

        [Header("敵配置設定")]
        [Tooltip("敵と敵の間隔（セル数）")]
        [SerializeField] private int enemySpacing = 30;
        [Tooltip("最初の敵が出現するセルインデックス")]
        [SerializeField] private int firstEnemyCell = 10;

        [Header("遷移設定")]
        [SerializeField] private float hudFadeDuration = 0.25f;
        [SerializeField] private ContactAnimator contactAnimator;
        [Tooltip("バトル終了後、ダンジョン移動を再開するまでの待機時間（ミリ秒）")]
        [SerializeField] private int returnToDungeonDelayMs = 1000;

        [Header("Dungeon UI")]
        [SerializeField] private DungeonHudView dungeonHudView;
        [SerializeField] private CardSelectionView cardSelectionView;

        private Olca.Application.Management.GameSystem configuredGameSystem, gameSystem;
        private Olca.Application.Management.GameSystem.Session gameSystemSession;
        private const string ManagedKeyboardScreen = "keyboard-settings";
        private const string ManagedGamepadScreen = "gamepad-settings", ManagedAudioScreen = "audio-settings";
        public Olca.Application.Management.GameSystem ManagedGameSystem => gameSystem;
        public void ConfigureGameSystem(Olca.Application.Management.GameSystem services)
        {
            if (manager != null || inputProvider != null) throw new System.InvalidOperationException("GameSystemは起動前に供給してください");
            configuredGameSystem = services ?? throw new System.ArgumentNullException(nameof(services));
        }

        private DungeonBattleManager manager;
        private UnityRandomProvider randomProvider;
        private UnityLogger logger;
        private UnityInputProvider inputProvider;
        private readonly UnityLogicalLoop logicalLoop = new UnityLogicalLoop(observeEditor: true);
        private Olca.Application.Management.GameplayRuntimeSession runtimeSession;
        public long LogicalFrame => logicalLoop.Clock.Frame;
        public long PendingLogicalFrames => logicalLoop.Clock.PendingFrames;
        private BattleSessionController battleSession;

        private float dashStartPosition = -1f;    // ダッシュ開始位置（-1=非ダッシュ中）
        private int dashCooldownRemaining; // クールタイム残り論理フレーム

        [Header("基本攻撃の暫定調整（Planning/暫定実装一覧）")]
        [SerializeField, Min(1)] private int basicAttackChargeFrames = 60;
        [SerializeField, Min(1)] private int basicAttackChargeMultiplier = 2;
        [SerializeField, Min(1)] private int basicAttackIntervalFrames = 12;
        private readonly Olca.Core.Logic.Battle.BasicAttackInputState basicAttackInput = new Olca.Core.Logic.Battle.BasicAttackInputState();
        private BasicAttackHud basicAttackHud;
        private bool queuedTouchJump, queuedTouchDash, queuedTouchCard;
        private bool ExplorationUiAvailable => manager?.Dungeon.ActiveVisit==null && manager?.CurrentPhase==GamePhase.Dungeon && !IsUserPaused && !GameplayPause.InputBlocked &&
            !clearReturnVisible && !collectionOpen && !awaitingCheckpointChoice && !manager.Dungeon.IsCheckpointBlocked && manager.Dungeon.IsExplorationMoving;
        private void QueueExplorationFromUi(bool jump)
        {
            if(!ExplorationUiAvailable)return;
            logicalLoop.QueueTimestampedCommand(inputProvider.PointerClickTimestamp,()=>{
                if(!ExplorationUiAvailable)return;
                if(jump)queuedTouchJump=true;else queuedTouchDash=true;
            });
        }
        private bool TouchCardAvailable => manager?.CurrentPhase==GamePhase.Battle && battleFieldReady && !manager.CurrentBattle.IsPaused &&
            !IsUserPaused && !GameplayPause.InputBlocked && !clearReturnVisible && !collectionOpen && !manager.CurrentBattle.CardUsage.IsEmpty &&
            (manager.CurrentBattle.CardUsage.CanUseCurrentCard || manager.CurrentBattle.HasPlayerAction) && !manager.CurrentBattle.Player.IsActionPrevented && !manager.CurrentBattle.PlayerMovement.IsNormalMoving;
        private void QueueTouchCard()
        {
            if(!TouchCardAvailable)return;
            long at = inputProvider.PointerClickTimestamp;
            logicalLoop.QueueTimestampedCommand(at,()=>{if(TouchCardAvailable){queuedTouchCard=true;}});
        }
        private void RefreshTouchContext()
        {
            bool enabled=manager?.CurrentPhase==GamePhase.Battle && battleFieldReady && !manager.CurrentBattle.IsPaused &&
                !IsUserPaused && !clearReturnVisible && !collectionOpen && !awaitingCheckpointChoice;
            // contextの準備はneutral待ち中に済ませる。実入力の受付はTickLogicalFrame/UI側で遮断する。
            if(inputProvider!=null&&inputProvider.SetTouchMovementEnabled(enabled)) { logicalLoop.ReleaseInput();inputProvider.QueueSnapshot(); }
        }
        private bool uiAttackHeld, uiAttackDown, uiAttackUp;
        private void ResetTouchInput(bool preserveCharge = false)
        {
            queuedTouchJump=queuedTouchDash=queuedTouchCard=false;
            if (preserveCharge) basicAttackInput.SuspendForUserPause(); else basicAttackInput.CancelCharge();
            uiAttackHeld = uiAttackDown = uiAttackUp = false; basicAttackHud?.CancelAttackPointer();
            queuedBasicAttackTap=false;TouchUiCancelGuard.CancelAll();logicalLoop.ReleaseInput();inputProvider?.QueueSnapshot();
        }
        private bool applicationFocused=true;
        private void OnApplicationFocus(bool focused)
        {
            applicationFocused=focused;CancelOutsideDirectionResume();
            if(!focused)StopGamepadVibration();
            ResetTouchInput();
            // PCは継続するが、復帰同期で到着した古い押下edgeは再生しない。
            outsideExploration?.ResetInputForFocus(focused);pairBinding445?.ResetInputForFocus(focused);
            inputProvider?.ResetCapturedInput();
        }
        private bool applicationInactive;
        private void OnApplicationPause(bool paused)
        {
            applicationInactive = paused;if(paused)CancelOutsideDirectionResume();
            if(paused)StopGamepadVibration();
            ResetTouchInput();
            // 復帰通知は入力を取り直すだけ。再開は必ずメニューから明示する。
            if (paused) RequestAutomaticPause();
        }
        private bool queuedBasicAttackTap;
        private bool BasicAttackUiAvailable => manager?.CurrentPhase == GamePhase.Battle && !IsUserPaused && !GameplayPause.InputBlocked &&
            !clearReturnVisible && !collectionOpen && manager.CurrentBattle.CanPlayerBasicAttack && (basicAttackInput.CooldownFrames == 0 || manager.CurrentBattle.CanCancelPlayerRecovery);
        private bool BasicAttackInputAvailable => BasicAttackUiAvailable ||
            (manager?.CurrentPhase == GamePhase.Battle && battleFieldReady && !IsUserPaused && !GameplayPause.InputBlocked &&
             !clearReturnVisible && !collectionOpen && !manager.CurrentBattle.IsPaused && !manager.CurrentBattle.CustomScreen.IsOpen &&
             manager.CurrentBattle.HasPlayerAction && !manager.CurrentBattle.Player.IsActionPrevented && !manager.CurrentBattle.PlayerMovement.IsNormalMoving);
        private void QueueBasicAttackFromUi()
        {
            if (!BasicAttackInputAvailable || basicAttackInput.IsCharging || uiAttackHeld) return;
            long at = inputProvider.PointerClickTimestamp;
            logicalLoop.QueueTimestampedCommand(at, () => { queuedBasicAttackTap = true; });
        }
        private void QueueBasicAttackHoldFromUi(bool held)
        {
            if (held && !BasicAttackInputAvailable) return;
            long at = inputProvider.PointerClickTimestamp;
            logicalLoop.QueueTimestampedCommand(at, () => {
                if (held) { uiAttackDown |= !uiAttackHeld; uiAttackHeld = true; }
                else { uiAttackUp |= uiAttackHeld; uiAttackHeld = false; }
            });
        }
        private void CancelBasicAttackFromUi()
        {
            logicalLoop.QueueTimestampedCommand(inputProvider.PointerClickTimestamp, () => {
                uiAttackHeld = uiAttackDown = uiAttackUp = false; basicAttackInput.CancelBasicInput();
            });
        }
        private void RefreshBasicAttackHud()
        {
            bool visible = !OutsideRouteBusy && manager?.Dungeon.ActiveVisit==null && (manager?.CurrentPhase == GamePhase.Battle || manager?.CurrentPhase == GamePhase.Dungeon) && !clearReturnVisible && !collectionOpen &&
                (keyboardSettingsView == null || !keyboardSettingsView.gameObject.activeSelf) && (gamepadSettingsView==null||!gamepadSettingsView.gameObject.activeSelf);
            if(!visible){gameFieldView?.SetBasicChargePresentation(null,false,0,0);if(basicAttackHud!=null)basicAttackHud.gameObject.SetActive(false);return;}
            // 復帰案内より後に初回HUDを生成して、案内の入力面を覆わない。
            if(basicAttackHud==null&&(awaitingCheckpointChoice||manager.IsSuspended||manager.Dungeon.IsCheckpointBlocked))return;
            if(basicAttackHud==null)hostPanels.Show("basic-attack-hud");
            basicAttackHud.gameObject.SetActive(true);
            if(manager.CurrentPhase==GamePhase.Dungeon) { gameFieldView?.SetBasicChargePresentation(null,false,0,0);basicAttackHud.RenderExploration(ExplorationUiAvailable,GameplayKeyboardProfile); return; }
            var battle = manager.CurrentBattle;
            int chargeLimit=battle.ResolveBasicChargeFrames(basicAttackChargeFrames);
            gameFieldView?.SetBasicChargePresentation(battle,basicAttackInput.IsCharging&&!basicAttackInput.IsResumePending,basicAttackInput.ChargeFrames,chargeLimit);
            bool chargeReady=battle.CanPlayerBasicAttack && basicAttackInput.IsCharging && basicAttackInput.ChargeFrames>=chargeLimit;
            string charge=$"タメ {basicAttackInput.ChargeFrames}/{chargeLimit}";
            string held=basicAttackInput.ChargeFrames>0?$" / {charge}保持":"";
            string state = IsUserPaused ? "ポーズ中"+held : battle.IsHitStopped ? "ヒットストップ"+held : battle.CustomScreen.IsOpen || battle.IsPaused ? "カスタム中"+held :
                battle.Player.IsStaggered ? "のけぞり中" : battle.Player.IsActionPrevented ? "状態異常中" : battle.PlayerMovement.IsNormalMoving ? "移動中"+(basicAttackInput.IsCharging?$" / {charge}":"") :
                battle.CardUsage.InFlightCard != null ? "カード使用中" :
                basicAttackInput.CooldownFrames > 0 && !battle.CanCancelPlayerRecovery ? "固有攻撃 再使用待ち" :
                battle.HasPlayerAction && !battle.CanCancelPlayerRecovery ? "固有攻撃中" :
                GameplayPause.InputBlocked && !basicAttackInput.IsCharging ? "キーを離してください"+held : basicAttackInput.IsResumePending ? "再押下でタメ再開"+held :
                chargeReady ? "タメ完了 / 離して攻撃" : basicAttackInput.IsCharging ? charge+" / 離すと通常攻撃" : "短押し: 通常 / 長押し: タメ";
            basicAttackHud.Render(GameplayKeyboardProfile.Bindings[("keyboard", "battle", "AttackPrimary")], state, BasicAttackInputAvailable, TouchCardAvailable,GameplayKeyboardProfile,chargeReady,selectingCards:battle.CustomScreen.IsOpen);
        }
        private bool battleFieldReady;
        private GameObject pauseCanvas;
        private Olca.Presentation.Management.ViewManager pauseViews;
        private Olca.Presentation.Management.GameplayPauseView managedPauseView;
        private const string ManagedPauseScreen="gameplay-pause";
        private Olca.Presentation.Management.RetreatConfirmationDialog retreatDialog;
        private bool pauseViewRegistered;
        private void SetPausePanelVisible(bool visible)
        {
            // 図鑑の内部停止では、実際に表示しないPauseを先行生成しない。
            if(visible&&cardCollectionOpen)return;
            if(!pauseViewRegistered){if(visible)hostPanels?.Show(ManagedPauseScreen).SetActive(true);else if(pauseOverlay!=null)pauseOverlay.SetActive(false);return;}
            if(!visible){pauseViews.CloseCurrent();return;}
            if(!isActiveAndEnabled)return;
            if(managedPauseView?.Context?.IsCurrent==true)return;
            ShowManagedPauseAsync().Forget();
        }
        private async UniTaskVoid ShowManagedPauseAsync()
        {
            var result=await pauseViews.ShowAsync(ManagedPauseScreen);
            if(!result.Succeeded&&!result.Cancelled)logger?.LogWarning(result.Error);
        }
        private void RegisterPauseView()
        {
            if(gameSystem!=null){pauseViews=gameSystem.Views.GetLayer("system-pause");pauseViewRegistered=true;}
            hostPanels.Register(ManagedPauseScreen,"system-pause",BuildPausePanel,
                (panel,context)=>{if(!IsUserPaused||!isActiveAndEnabled)throw new System.OperationCanceledException();managedPauseView.Show(context);managedPauseView.SetOutsidePresentation(OutsideRouteBusy);var itemButton=panel.transform.Find("OutsideItemsButton");if(itemButton!=null)itemButton.gameObject.SetActive(OutsideRouteBusy);var equipmentButton=panel.transform.Find("OutsideEquipmentButton")?.GetComponent<Button>();if(equipmentButton!=null){equipmentButton.interactable=customizationCatalog!=null&&customizationAbilityCatalog!=null&&!clearReturnSession.HasPendingSave;equipmentButton.GetComponentInChildren<Text>().text=customizationCatalog==null?"装備・パーツ（未登録）":Olca.Application.Management.TrialCustomizationDefinitions.IsTrialBoard(customizationCatalog.BoardId)?"装備・パーツ（仮）":"装備・パーツ";}managedPauseView.RestrictControls(OutsideRouteBusy?new[]{"LoadCheckpointButton","OwnedCardsButton","RetreatButton"}:System.Array.Empty<string>());},
                panel=>{if(panel!=null)panel.GetComponent<Olca.Presentation.Management.GameplayPauseView>().Hide();});
        }
        private void RegisterReturnViews(){RegisterReturnView(false);RegisterReturnView(true);}
        private void RegisterReturnView(bool collection)
        {
            string key=collection?"card-collection":"return-hub";
            var layer=gameSystem?.Views.GetLayer(key);
            hostPanels.Register(key,key,()=>{
                var view=panelFactory.Component<ClearReturnView>(collection?"CardCollectionPanel":"ClearReturnPanel",created=>{
                    if(collection)created.Initialize(panelFactory.Font,null,null,null,null);
                    else created.Initialize(panelFactory.Font,ToggleCarryCard,ConfirmCarryCards,ConfirmClearReturn,RetryClearReturn,StartNextDeparture,CloseOwnedCards,OpenOwnedDeparture,OpenSavedDeckMenu,dungeonSelectionEnabled?(System.Action)OpenDungeonSelection:null,OpenStyleSelection,OpenTokenExchange);
                    if(!collection)created.ConfigureMenuNavigation(()=>new[]{cardCollectionButton,manualSaveButton,newGameButton,customizationEditorButton,customizationUnlockButton},owned=>ResolveOwnedDefinition(owned,out var resolved)?resolved:null,card=>customScreenView!=null?customScreenView.GetCardIconForCard(card):null);
                    if(layer!=null)created.ConfigureManagement(()=>hostPanels.Show(key),layer.CloseCurrent,gameSystem.Dialogs);
                });
                if(collection)cardCollectionView=view;else clearReturnView=view;return view.gameObject;
            },(panel,context)=>{if(!isActiveAndEnabled||runtimeReleased||runtimeReleasing)throw new System.OperationCanceledException();panel.GetComponent<ClearReturnView>().ShowManaged(context);},panel=>{if(panel!=null)panel.GetComponent<ClearReturnView>().HideManaged();});
        }
        private Olca.Presentation.Management.ViewManager customizationViews;
        private bool CustomizationUiLive=>this!=null&&isActiveAndEnabled&&!runtimeReleased&&!runtimeReleasing;
        private void RegisterCustomizationViews()
        {
            customizationViews=gameSystem?.Views.GetLayer("customization");
            RegisterCustomizationView<CustomizationLoadoutView>("equipment-loadout","CustomizationEditor",view=>{view.Initialize(panelFactory.Font,SaveCustomizationEditor,CloseCustomizationEditor,RetryCustomizationEditorSave);customizationEditorView=view;},(v,c)=>v.ShowManaged(c),v=>v.HideManaged(),(v,a,b)=>v.ConfigureManagement(a,b));
            RegisterCustomizationView<CustomizationUnlockView>("equipment-unlock","CustomizationUnlocks",view=>{view.Initialize(panelFactory.Font,ApplyCustomizationUnlockFromUi,CloseCustomizationUnlocks,RetryCustomizationUnlockSave);customizationUnlockView=view;},(v,c)=>v.ShowManaged(c),v=>v.HideManaged(),(v,a,b)=>v.ConfigureManagement(a,b));
            RegisterCustomizationView<CustomizationAcquisitionView>("equipment-acquisition","CustomizationAcquisitions",view=>{view.Initialize(panelFactory.Font,ClaimCustomizationAcquisition,CloseCustomizationAcquisitions,RetryCustomizationAcquisition);customizationAcquisitionView=view;},(v,c)=>v.ShowManaged(c),v=>v.HideManaged(),(v,a,b)=>v.ConfigureManagement(a,b));
        }
        private void RegisterCustomizationView<T>(string key,string name,System.Action<T> initialize,System.Action<T,Olca.Presentation.Management.ManagedScreenContext> show,System.Action<T> hide,System.Action<T,System.Action,System.Action> configure) where T:Component
        {
            hostPanels.Register(key,"customization",()=>panelFactory.Component<T>(name,view=>{initialize(view);if(customizationViews!=null)configure(view,()=>hostPanels.Show(key),customizationViews.CloseCurrent);}).gameObject,
                (panel,context)=>{if(!CustomizationUiLive)throw new System.OperationCanceledException();show(panel.GetComponent<T>(),context);},panel=>{if(panel!=null)hide(panel.GetComponent<T>());});
        }
        private bool managedUiContent,managedDungeonHud;
        private Olca.Application.Management.GameplayCameraBinding managedCameraBinding;
        private Olca.Application.Management.BattlePresentationBinding managedBattlePresentation;
        private Olca.Application.Management.WorldPresentationBinding managedWorldPresentation;
        private Olca.Application.Management.CardRewardPresentationBinding managedCardRewardPresentation;
        private GameObject CreateOutsideWorldView504(Olca.Application.Management.GameSystem services,Font font)
        {
            var panel=Olca.Presentation.Exploration.OutsideExplorationView.Create(services.UI.ViewParent,font,services.Resources);
            try{if(gameFieldView?.PresentationCamera==null||managedWorldPresentation==null)throw new System.InvalidOperationException("外界に貸し出す既存world/cameraがありません");panel.GetComponent<Olca.Presentation.Exploration.OutsideExplorationView>().ConfigureWorldPresentation(gameFieldView.PresentationCamera,managedWorldPresentation.SuspendForOutside);return panel;}
            catch{if(UnityEngine.Application.isPlaying)Destroy(panel);else DestroyImmediate(panel);throw;}
        }
        public void PrepareWorldPresentation(Olca.Application.Management.GameSystem services)
        {
            if(gameFieldView!=null)return;
            managedWorldPresentation=new Olca.Application.Management.WorldPresentationBinding(this,services.Resources,services.Views,transform);
            gameFieldView=managedWorldPresentation.Field;
        }

        private void PrepareBattlePresentation()
        {
            if(!UnityEngine.Application.isPlaying||gameSystem==null||gameFieldView==null||battleView!=null||customScreenView!=null)return;
            managedBattlePresentation=new Olca.Application.Management.BattlePresentationBinding(this,gameSystem.Resources,gameSystem.Views,gameFieldView.transform);
            battleView=managedBattlePresentation.Battle;customScreenView=managedBattlePresentation.Custom;customScreenView.ConfigureDetailsManagement(gameSystem.Dialogs);
        }
        public void ConfigureManagedCamera(Olca.Application.Management.GameSystem services)
        {
            if(managedCameraBinding!=null)throw new System.InvalidOperationException("カメラの束縛が重複しています");
            var roots=gameObject.scene.GetRootGameObjects();
            var cameras=roots.SelectMany(x=>x.GetComponentsInChildren<Camera>(true)).ToArray();
            if(cameras.Length!=1||services.Cameras==null)throw new System.InvalidOperationException("互換ホストのカメラ構成が不正です");
            ConfigureManagedCamera(services,cameras[0]);
        }
        public void ConfigureManagedCamera(Olca.Application.Management.GameSystem services,Camera legacyCamera)
        {
            if(managedCameraBinding!=null)throw new System.InvalidOperationException("カメラの束縛が重複しています");
            var backgrounds=gameFieldView.GetComponentsInChildren<Olca.Presentation.Field.ScrollingBackgroundView>(true);
            managedCameraBinding=new Olca.Application.Management.GameplayCameraBinding(this,services.Cameras,gameFieldView,legacyCamera,backgrounds);
        }
        private void PrepareCardRewardPresentation()
        {
            if(!UnityEngine.Application.isPlaying||gameSystem==null||cardSelectionView!=null)return;
            managedCardRewardPresentation=new Olca.Application.Management.CardRewardPresentationBinding(this,gameSystem.Resources,gameSystem.Views,transform);
            cardSelectionView=managedCardRewardPresentation.View;
        }
        private void PrepareGameplayHud()
        {
            if(!UnityEngine.Application.isPlaying||gameSystem==null||gameFieldView==null||dungeonHudView!=null)return;
            var layer=gameSystem.Views.GetLayer("gameplay");
            layer.Register(this,"dungeon-hud",ct=>{ct.ThrowIfCancellationRequested();return System.Threading.Tasks.Task.FromResult(Instantiate(gameSystem.Resources.GetShared<GameObject>("OlcaSystem/DungeonHud"),gameFieldView.transform,false));},
                (panel,context)=>{dungeonHudView=panel.GetComponent<DungeonHudView>();if(dungeonHudView==null)throw new System.InvalidOperationException("探索HUDのViewがありません");managedDungeonHud=true;gameFieldView.ConfigureDungeonHud(dungeonHudView);},panel=>{if(panel!=null)panel.SetActive(false);});
            using(var cancellation=new System.Threading.CancellationTokenSource()){
                var showing=layer.ShowAsync("dungeon-hud",cancellation.Token);
                if(!showing.IsCompleted){cancellation.Cancel();throw new System.InvalidOperationException("起動HUDは同期ロード可能なPrefabが必要です");}
                var result=showing.GetAwaiter().GetResult();if(!result.Succeeded)throw new System.InvalidOperationException(result.Error??"探索HUDを開始できません");
            }
        }
        private void ReleasePresentationBindings()
        {
            ReleasePair445();explorationDeckLibrary?.Dispose();explorationDeckLibrary=null;ResetOutsideMapTravel();AbortOutsideFastTravel();AbortOutsideObjectives();
            outsideExploration?.Dispose();outsideExploration=null;outsideExplorationOpening=false;gameplayChrome?.SetCovered(false);gameplayChrome=null;
            if(dialogueViews!=null&&dialogueView!=null)dialogueView.HideManaged();dialogueViews=null;
            currencyChoice?.TrySetCanceled();itemRewardChoice?.TrySetCanceled();CloseResourceReward(currencyOverlay);CloseResourceReward(itemRewardOverlay);
            resourceRewardMenu?.Dispose();resourceRewardMenu=null;resourceRewardViews=null;resourceRewardContexts.Clear();currencyChoice=itemRewardChoice=null;
            // Customの素材を借りる帰還画面を先に閉じ、生成物の終端解放より後に表示を残さない。
            if(clearReturnView!=null)clearReturnView.Hide();
            if(cardCollectionView!=null)cardCollectionView.Hide();
            customizationEditorView?.ReleaseManagement();customizationUnlockView?.ReleaseManagement();customizationAcquisitionView?.ReleaseManagement();
            customizationDraft=null;customizationUnlockWasOpen=false;customizationViews=null;
            outsideEquipmentEpoch++;outsideEquipmentView?.ReleaseManagement();outsideEquipmentView=null;outsideEquipmentDraft=null;outsideEquipmentCandidate=null;outsideEquipmentHost=null;outsideEquipmentActor=null;outsideEquipmentPending=outsideEquipmentInterrupted=false;
            if(managedCardRewardPresentation!=null){managedCardRewardPresentation.Dispose();managedCardRewardPresentation=null;cardSelectionView=null;}
            if(managedBattlePresentation!=null){battleSession?.Detach();battleSession=null;managedBattlePresentation.Dispose();managedBattlePresentation=null;battleView=null;customScreenView=null;}
            if(managedDungeonHud){gameFieldView?.ConfigureDungeonHud(null);dungeonHudView=null;managedDungeonHud=false;}
            AbortOutsideShop();AbortOutsideFastTravel();AbortOutsideObjectives();AbortOutsideWheel(release:true);hostPanels?.Dispose();hostPanels=null;panelFactory=null;
            managedCameraBinding?.Dispose();managedCameraBinding=null;
            if(managedWorldPresentation!=null){managedWorldPresentation.Dispose();managedWorldPresentation=null;gameFieldView=null;}
        }
        private GameObject pauseOverlay;
        private GameplayKeyboardSettingsView keyboardSettingsView,gamepadSettingsView;
        private float timeScaleBeforePause;
        [SerializeField, HideInInspector] private string checkpointDirectoryOverride;
        private bool awaitingCheckpointChoice;
        private DungeonConfig configuredDungeon;
        private Deck configuredDepartureDeck;
        private FloorSequenceDefinitions floorDefinitions;
        private FloorSequenceSession floorSession;
        private FloorSequenceFileStore floorStore;
        private bool floorSwapPending;
        public int CurrentFloorIndex { get; private set; }
        public int FloorCount => floorDefinitions?.FloorCount ?? 1;

        private sealed class DungeonChoice
        {
            public FloorSequenceDefinitions Floors;
            public CheckpointDefinitions Single;
            public string DisplayName;
            public IEvaluationRewardProvider Rewards;
            public string Id => Floors?.RouteId ?? Single.DungeonId;
            public string Key => Floors?.RouteHash ?? Single.MapHash;
            public string Label => DisplayName ?? Map().DungeonName + (Floors == null ? "" : " / " + Id);
            public DungeonConfig Map() => Floors?.CreateInitialMap(0) ?? Single.CreateInitialMap();
        }
                private bool exchangeOpen;
        private string exchangeSelectedId, exchangeRequestId, exchangeRound;
        private void OpenTokenExchange()
        {
            if (!CanSelectDungeon || styleSelectionOpen) return;
            exchangeOpen = true; exchangeSelectedId = exchangeRequestId = exchangeRound = null;
            EnsureTokenExchange(); ShowTokenExchange();
        }
        private void EnsureTokenExchange()
        {
            var factory=CreateCardFactory();var settings=ReturnSettings();
            TokenExchangeProduct Product(string id, bool random) {
                var card=factory.CreateById(id);long overflow=settings.Tokens(card.Rarity,card.ExceedLevel);
                return new TokenExchangeProduct("card-"+id,card,checked(overflow*3),overflow,random?ExchangeLimit.PerRefresh:ExchangeLimit.Unlimited,random?1:0);
            }
            clearReturnSession.EnsureExchange(new[]{Product(SimpleCardFactory.Sword,false)},
                new[]{Product(SimpleCardFactory.Bomb,true),Product(SimpleCardFactory.Heal,true),Product(SimpleCardFactory.Shield,true)},2,randomProvider);
        }
        private void ShowTokenExchange()
        {
            var profile=clearReturnSession.Snapshot;
            EnsureReturnView();
            clearReturnView.RenderTokenExchange(profile, exchangeSelectedId,
                !CanSelectDungeon, clearReturnSession.Error,
                id => { if(!exchangeOpen || !CanSelectDungeon || profile.ExchangeStock==null || !profile.ExchangeStock.Offers.Any(o=>o.Id==id))return;
                    exchangeSelectedId=id;exchangeRound=profile.ExchangeStock.RoundId;exchangeRequestId=System.Guid.NewGuid().ToString("N");ShowTokenExchange(); },
                () => { if(!exchangeOpen || !CanSelectDungeon || exchangeSelectedId==null)return;
                    if(clearReturnSession.PurchaseExchange(exchangeRequestId,exchangeRound,exchangeSelectedId)) exchangeSelectedId=exchangeRequestId=exchangeRound=null;
                    ShowTokenExchange(); },
                () => { if(!exchangeOpen || !CanSelectDungeon)return;exchangeSelectedId=exchangeRequestId=exchangeRound=null;ShowTokenExchange(); },
                () => { if(!exchangeOpen || !CanSelectDungeon)return;exchangeOpen=false;if(initialHub||dungeonSelectionOpen)ShowDungeonSelection();else ShowClearReturn(); },
                () => { if(!exchangeOpen)return;
                    if(clearReturnSession.Retry()) {exchangeSelectedId=exchangeRequestId=exchangeRound=null;EnsureTokenExchange();}ShowTokenExchange(); });
        }

        private DepartureStyleDefinition[] departureStyles = { DepartureStyleDefinition.Basic, DepartureStyleDefinition.TrialFire };
        private bool styleSelectionOpen;
        private int styleDraft;
        /// <summary>製品定義の登録口。基本以外の種類・数値はここで生成しない。</summary>
        public void ConfigureDepartureStyles(IReadOnlyList<DepartureStyleDefinition> styles)
        {
            if (manager != null) throw new System.InvalidOperationException("起動後のスタイル登録はできません");
            if (styles == null || styles.Count == 0 || styles.Any(s => s == null) || styles.Select(s => s.Id).Distinct().Count() != styles.Count ||
                !styles.Any(s => s.Id == DepartureStyleDefinition.BasicId)) throw new System.ArgumentException("基本を含む重複しないスタイル定義が必要です");
            departureStyles = styles.ToArray();
        }
        private DepartureStyleDefinition SelectedStyle => departureStyles.SingleOrDefault(s => s.Id == (clearReturnSession.Snapshot.SelectedStyleId ?? DepartureStyleDefinition.BasicId));
        private string SelectedStyleDisplayName => SelectedStyle==null?"未登録スタイル":ClearReturnView.FormatDepartureStyleName(SelectedStyle);
        private void OpenStyleSelection()
        {
            if (exchangeOpen || !CanSelectDungeon) return;
            styleDraft = System.Array.FindIndex(departureStyles, s => s.Id == (clearReturnSession.Snapshot.SelectedStyleId ?? DepartureStyleDefinition.BasicId));
            styleSelectionOpen = true; ShowStyleSelection();
        }
        private void ShowStyleSelection()
        {
            EnsureReturnView();
            clearReturnView.RenderStyleSelection(departureStyles.Select(ClearReturnView.FormatDepartureStyleChoice).ToArray(),
                departureStyles.Select(s => s.IsUnlocked(clearReturnSession.Snapshot)).ToArray(), styleDraft,
                i => { if (styleSelectionOpen && CanSelectDungeon && i >= 0 && i < departureStyles.Length && departureStyles[i].IsUnlocked(clearReturnSession.Snapshot)) { styleDraft = i; ShowStyleSelection(); } },
                () => { if (!styleSelectionOpen || !CanSelectDungeon || styleDraft < 0 || styleDraft >= departureStyles.Length) return;
                    if (!clearReturnSession.SelectDepartureStyle(departureStyles[styleDraft])) { ShowStyleSelection(); return; } CloseStyleSelection(); },
                () => { if (styleSelectionOpen && CanSelectDungeon) CloseStyleSelection(); },
                !CanSelectDungeon, clearReturnSession.Error, RetryStyleSelection,
                System.Array.FindIndex(departureStyles,s=>s.Id==(clearReturnSession.Snapshot.SelectedStyleId??DepartureStyleDefinition.BasicId)));
        }
        // 出撃先から開いた子画面は、未確定の選択先を保って同じ画面へ戻す。
        private void CloseStyleSelection() { styleSelectionOpen = false; if (initialHub || dungeonSelectionOpen) ShowDungeonSelection(); else ShowClearReturn(); }
        private void RetryStyleSelection()
        {
            if (!styleSelectionOpen) return;
            if (clearReturnSession.Retry()) CloseStyleSelection(); else ShowStyleSelection();
        }
        private List<DungeonChoice> dungeonChoices;
        private bool dungeonSelectionEnabled, initialHub, dungeonSelectionOpen, debugUnlockDungeons;
        private int selectedDungeon, selectionBeforeOpen;
        /// <summary>登録順に解放する既存定義。デバッグ全開放は保存したクリア履歴を書き換えない。</summary>
        public void ConfigureDungeonSelection(IReadOnlyList<FloorSequenceDefinitions> choices, bool debugUnlockAll = false)
        {
            if (manager != null) throw new System.InvalidOperationException("起動後はダンジョン一覧を変更できません");
            if (choices == null || choices.Count == 0 || choices.Any(c => c == null) || choices.Select(c => c.RouteId).Distinct().Count() != choices.Count)
                throw new System.ArgumentException("重複しない既存ダンジョン定義が必要です");
            dungeonChoices = choices.Select(c => new DungeonChoice { Floors = c }).ToList();
            dungeonSelectionEnabled = true; debugUnlockDungeons = debugUnlockAll; floorDefinitions = choices[0];
        }
        private bool DungeonUnlocked(int index) => index >= 0 && index < dungeonChoices.Count &&
            (debugUnlockDungeons || dungeonChoices[index].Id==Olca.Application.Management.DungeonCoreFactory.TrialSlimePulseRoute503 || dungeonChoices[index].Id==Olca.Application.Management.DungeonCoreFactory.TrialGuardRoute488 || dungeonChoices[index].Id==Olca.Application.Management.DungeonCoreFactory.TrialCrossfireRoute477 || dungeonChoices[index].Id==Olca.Application.Management.DungeonCoreFactory.TrialMortarRoute473 || dungeonChoices[index].Id==Olca.Application.Management.DungeonCoreFactory.TrialMixedRoute462 || dungeonChoices[index].Id==Olca.Application.Management.DungeonCoreFactory.TrialSequenceRoute456 || dungeonChoices[index].Id==Olca.Application.Management.DungeonCoreFactory.TrialFlyingRoute455 || dungeonChoices[index].Id==Olca.Application.Management.DungeonCoreFactory.TrialPairRouteId447 || dungeonChoices[index].Id==Olca.Application.Management.DungeonCoreFactory.TrialStepArcherRouteId || dungeonChoices[index].Id==Olca.Application.Management.DungeonCoreFactory.TrialArcherRouteId || index == 0 || clearReturnSession.Snapshot.ClearedDungeons.Contains(dungeonChoices[index].Id) || clearReturnSession.Snapshot.ClearedDungeons.Contains(dungeonChoices[index - 1].Id));
        private Olca.Application.Management.OutsideExplorationPresentationBinding outsideExploration;
        private bool outsideExplorationOpening;
        private bool outsideLandingRoute,outsideDungeonSelection,outsideEntranceRequest;
        private bool departureQuoteOpen;
        private readonly Dictionary<string,DepartureCostData> departureCosts=new Dictionary<string,DepartureCostData>(System.StringComparer.Ordinal);
        public void ConfigureDepartureCost(string dungeonId,DepartureCostData cost){if(string.IsNullOrWhiteSpace(dungeonId)||cost==null)throw new System.ArgumentException("対象と費用が必要です");cost.Validate();departureCosts[dungeonId]=cost.Copy();}
        private DepartureCostData DepartureCost(string id)=>departureCosts.TryGetValue(id,out var value)?value.Copy():new DepartureCostData();
        private string outsideDepartureError;
        private bool outsideRecoveryPending,outsideRecoveryRelocate;private int outsideRecoveryAppliedFrame=-1,outsideRecoveryAttemptFrame=-1;private string outsideRecoveryError;
        private bool CanRestoreOutsideRecovery=>CustomizationUiLive&&outsideLandingRoute&&outsideRecoveryPending&&clearReturnSession?.HasPendingSave==true&&!progressStartupBlocked&&clearReturnVisible;
        private bool OutsideRecoveryReady=>outsideExploration?.IsOpen==true&&!IsUserPaused&&!outsideWheelPaused&&gameSystem.Dialogs.ActiveCount==0&&Time.frameCount!=outsideRecoveryAppliedFrame&&Time.frameCount!=outsideRecoveryAttemptFrame&&(outsideRecoveryPending||OutsideHubEligible&&outsideExploration.View.CanPlay&&gameSystem.OutsideExploration.Player?.IsDead==false&&Olca.Core.Logic.Integration.OutsideTrialRoute.CanRecover(gameSystem.OutsideExploration.Core));
        private void UseOutsideRecovery()
        {
            if(!OutsideRecoveryReady)return;outsideRecoveryAttemptFrame=Time.frameCount;
            outsideExploration.Pump(false);
            if(!outsideRecoveryPending)outsideRecoveryRelocate=false;
            bool saved=outsideRecoveryPending?clearReturnSession.Retry():clearReturnSession.TrySaveOutsideRecoveryPoint(Olca.Core.Logic.Integration.OutsideTrialRoute.RecoveryPointId,gameSystem.OutsideExploration.Player);
            outsideRecoveryPending=clearReturnSession.HasPendingSave;outsideRecoveryError=saved?null:clearReturnSession.Error;
            if(saved){recoveryVisitError=null;gameSystem.OutsideExploration.RecoverOutside(clearReturnSession.Snapshot.OutsideRecoveryPointId,outsideRecoveryRelocate);gameSystem.OutsideExploration.AcknowledgeRecovery(clearReturnSession.Snapshot.OutsidePlayerSave);outsideRecoveryRelocate=false;outsideRecoveryAppliedFrame=Time.frameCount;ResetOutsideRouteInput();}
        }
        private Olca.Core.Logic.Integration.OutsideExplorationSession recoveryVisitOwner;private string recoveryVisitGeneration,recoveryVisitError;private long recoveryVisitObserved;
        private void ObserveOutsideRecoveryVisit()
        {
            if(!OutsideHubEligible||gameSystem==null||outsideExploration?.IsOpen!=true||recoveryVisitOwner?.IsEnded!=false||!recoveryVisitOwner.IsPresented||!ReferenceEquals(recoveryVisitOwner,gameSystem.OutsideExploration))return;
            var notice=recoveryVisitOwner.RecoveryVisitNotice;if(notice.Serial<=recoveryVisitObserved||notice.PointId==null)return;
            recoveryVisitObserved=notice.Serial;
            var generation=clearReturnSession.Snapshot.CheckpointGeneration;
            if(recoveryVisitGeneration!=generation){recoveryVisitGeneration=generation;recoveryVisitError=null;return;}
            recoveryVisitError=clearReturnSession.TryDiscoverOutsideRecoveryPoint(notice.PointId,out var error)?null:error;
        }
        private Olca.Core.Logic.Integration.OutsideExplorationSession mapVisitOwner;
        private string mapVisitGeneration;private long mapVisitObserved,mapVisitAttempted,mapVisitRetryAt;
        private void ObserveOutsideMapVisit()
        {
            var model=gameSystem?.OutsideExploration;
            if(!OutsideHubEligible||outsideExploration?.IsOpen!=true||model?.IsEnded!=false||!model.IsPresented||IsUserPaused||outsideWheelPaused||progressStartupBlocked)return;
            if(!ReferenceEquals(mapVisitOwner,model))return;
            long serial=model.MapVisitSerial;if(serial<=mapVisitObserved||serial==mapVisitAttempted&&model.MapVisitClock<mapVisitRetryAt)return;
            // 既知セルに留まる各描画frameでは進行全体のdeep copyを作らない。
            var generation=clearReturnSession.Snapshot.CheckpointGeneration;
            if(mapVisitGeneration!=generation)return;
            mapVisitAttempted=serial;mapVisitRetryAt=model.MapVisitClock+60;
            if(clearReturnSession.TryRecordOutsideMapVisits(model.CaptureMapVisits(),out _))mapVisitObserved=serial;
        }
        private string OutsideRecoveryVisitText()=>recoveryVisitError!=null?"チテン キロク シッパイ / サイホウモンか カイフクで サイシコウ":clearReturnSession.IsOutsideRecoveryPointDiscovered(Olca.Core.Logic.Integration.OutsideTrialRoute.RecoveryPointId)?"ハッケンずみ":"ミハッケン";
        private void BindOutsideRecovery()
        {
            var model=gameSystem.OutsideExploration;var generation=clearReturnSession.Snapshot.CheckpointGeneration;
            if(!ReferenceEquals(recoveryVisitOwner,model)||recoveryVisitGeneration!=generation){recoveryVisitOwner=model;recoveryVisitGeneration=generation;recoveryVisitObserved=model.RecoveryVisitNotice.Serial;recoveryVisitError=null;}
            model.BeginMapVisitGeneration(generation);
            if(!ReferenceEquals(mapVisitOwner,model)||mapVisitGeneration!=generation){mapVisitOwner=model;mapVisitGeneration=generation;mapVisitObserved=model.MapVisitSerial;mapVisitAttempted=0;mapVisitRetryAt=0;}
            outsideExploration.View.ConfigureRecovery(UseOutsideRecovery,()=>OutsideRecoveryReady,()=>outsideRecoveryPending?"ホゾン シッパイ / オシテ サイシコウ":outsideRecoveryError!=null?outsideRecoveryError:"ケンショウ カイフク（カリ）\n"+(Olca.Core.Logic.Integration.OutsideTrialRoute.CanRecover(gameSystem.OutsideExploration.Core)?inputProvider.OutsideInteractionLabel+" デ カイフク・ホゾン":"チカヅイテ シラベル")+"\n"+OutsideRecoveryVisitText());
        }

        private readonly System.Collections.Generic.Dictionary<string,string> outsideSupplyMessages=new System.Collections.Generic.Dictionary<string,string>();private int outsideSupplyAttemptFrame=-1;
        private static readonly OutsideSupplyDefinition[] outsideSupplies={OutsideSupplyDefinition.Provisional,OutsideSupplyDefinition.PoisonProvisional};
        private bool NearOutsideSupply(OutsideSupplyDefinition definition)=>definition==OutsideSupplyDefinition.PoisonProvisional?Olca.Core.Logic.Integration.OutsideTrialRoute.CanClaimPoisonSupply(gameSystem.OutsideExploration.Core):Olca.Core.Logic.Integration.OutsideTrialRoute.CanClaimSupply(gameSystem.OutsideExploration.Core);
        private bool OutsideSupplyReady(OutsideSupplyDefinition definition)=>OutsideHubEligible&&!GameplayPause.InputBlocked&&outsideLandingRoute&&outsideExploration?.IsOpen==true&&outsideExploration.View.CanPlay&&!IsUserPaused&&!outsideWheelPaused&&!DialogueOpen&&gameSystem.Dialogs.ActiveCount==0&&Time.frameCount!=outsideSupplyAttemptFrame&&gameSystem.OutsideExploration.Player?.IsDead==false&&NearOutsideSupply(definition)&&!clearReturnSession.HasClaimedOutsideSupply(definition.Id);
        private void ClaimOutsideSupply(OutsideSupplyDefinition definition)
        {
            if(!OutsideSupplyReady(definition))return;outsideSupplyAttemptFrame=Time.frameCount;outsideExploration.Pump(false);
            outsideSupplyMessages[definition.Id]=clearReturnSession.TryClaimOutsideSupply(definition,out var amount,out var error)?(definition==OutsideSupplyDefinition.PoisonProvisional?"ドクケシ ":"カイフクヤク ")+amount+"コを ウケトリました / メニューでトウロク":error;
            ResetOutsideRouteInput();outsideExploration.View.Render();
        }
        private string OutsideSupplyMessage(OutsideSupplyDefinition definition)
        {string title=definition==OutsideSupplyDefinition.PoisonProvisional?"ドクケシバコ（カリ）":"ホキュウバコ（カリ）";string body=outsideSupplyMessages.TryGetValue(definition.Id,out var message)?message:clearReturnSession.HasClaimedOutsideSupply(definition.Id)?"ウケトリズミ":(definition==OutsideSupplyDefinition.PoisonProvisional?"ドクケシ":"カイフク")+definition.Count+"コ / ジョウゲン"+definition.Maximum+"\n"+(NearOutsideSupply(definition)?inputProvider.OutsideInteractionLabel+" デ ウケトル":"チカヅイテ シラベル");return title+"\n"+body;}
        private void BindOutsideSupply(){outsideSupplyMessages.Clear();var heal=OutsideSupplyDefinition.Provisional;var poison=OutsideSupplyDefinition.PoisonProvisional;outsideExploration.View.ConfigureSupply(()=>ClaimOutsideSupply(heal),()=>OutsideSupplyReady(heal),()=>OutsideSupplyMessage(heal));outsideExploration.View.ConfigurePoisonSupply(()=>ClaimOutsideSupply(poison),()=>OutsideSupplyReady(poison),()=>OutsideSupplyMessage(poison));}

        private bool outsideMapTravelBusy,outsideMapTravelNeedsBind;private long outsideMapTravelEpoch;private string outsideMapTravelError;
        private bool OutsideMapDoorReady=>CustomizationUiLive&&!outsideMapTravelBusy&&OutsideHubEligible&&!GameplayPause.InputBlocked&&outsideLandingRoute&&outsideExploration?.IsOpen==true&&outsideExploration.View.CanPlay&&!IsUserPaused&&!outsideWheelPaused&&!DialogueOpen&&!outsideRecoveryPending&&gameSystem.Dialogs.ActiveCount==0&&gameSystem.OutsideExploration.CanPerformAttack&&Olca.Core.Logic.Integration.OutsideTrialRoute.CanUseDoor(gameSystem.OutsideExploration.Core);
        private void ResetOutsideMapTravel(){outsideMapTravelEpoch++;outsideMapTravelBusy=outsideMapTravelNeedsBind=false;outsideMapTravelError=null;}
        private void BindOutsideMapDoor()=>outsideExploration.View.ConfigureMapDoor(()=>TravelOutsideMap().Forget(),()=>OutsideMapDoorReady,()=>outsideMapTravelError??"シヨウ マップ イドウ（カリ）\n"+(Olca.Core.Logic.Integration.OutsideTrialRoute.CanUseDoor(gameSystem.OutsideExploration.Core)?inputProvider.OutsideInteractionLabel+" デ シラベル":gameSystem.OutsideExploration.Core.IsGrounded?"チカヅイテ シラベル":"チャクチして シラベル"));
        private UniTask TravelOutsideMap()=>TravelOutsideMapCore(false);
        private async UniTask TravelOutsideMapCore(bool fastTravel)
        {
            if(fastTravel?(!OutsideFastTravelReady||!OutsideFastTravelOwnerLive||gameSystem.Views.CurrentKey!=ManagedOutsideFastTravel):!OutsideMapDoorReady)return;outsideMapTravelBusy=true;if(fastTravel)outsideFastTravelView?.SetBusy(true,null);var owner=gameSystemSession;var binding=outsideExploration;long epoch=++outsideMapTravelEpoch;
            bool SameOwner()=>epoch==outsideMapTravelEpoch&&ReferenceEquals(owner,gameSystemSession)&&ReferenceEquals(binding,outsideExploration);
            bool Live()=>CustomizationUiLive&&SameOwner();
            bool presentationFailed=false;
            try{
                string error;bool saved=fastTravel?gameSystem.OutsideExploration.TryFastTravelToRecovery(clearReturnSession,memoryCheckpoints?.Definitions,out error):gameSystem.OutsideExploration.TryTravelThroughDoor(clearReturnSession,memoryCheckpoints?.Definitions,out error);
                if(!saved){
                    outsideMapTravelError=error;if(fastTravel)outsideFastTravelView?.SetBusy(false,error);if(clearReturnSession.LastOutsideMapTravelError!=null)logger?.LogWarning(clearReturnSession.LastOutsideMapTravelError);binding.View.Render();return;
                }
                outsideMapTravelError=null;if(fastTravel){gameSystem.Views.CloseCurrent();SetUserPaused(false);outsideManualPause=false;}ResetOutsideRouteInput();var result=await binding.ReopenAfterMapTravelAsync();
                if(!Live()){if(SameOwner())outsideMapTravelNeedsBind=true;return;}
                // 保存は確定済み。View失敗を保存エラーへ混ぜず、busy解除後に再表示の入口を出す。
                if(!result.Succeeded){presentationFailed=true;logger?.LogWarning(result.Error??"探索画面の表示が取り消されました");return;}
                BindOutsidePresentation();
            }finally{if(SameOwner()){outsideMapTravelBusy=false;if(presentationFailed&&CustomizationUiLive)ShowDungeonSelectionWithNotice("マップ移動は保存済みです。外界探索から画面を再表示してください。");}}
        }
        private void BindOutsidePresentation()
        {
            if(outsideLandingRoute)gameSystem.OutsideExploration.EnableTrialCardPolish();
            outsideExploration.View.ConfigurePairEntry445(()=>OpenPair445Async().Forget());
            outsideExploration.View.ConfigureFlyingEntry454(()=>OpenTrial445Async(false,null,0,true).Forget());
            outsideExploration.View.ConfigureForestEntry460(()=>OpenTrial445Async(false,null,0,false,true).Forget());
            outsideExploration.ResetInputForFocus(applicationFocused);outsideExploration.View.ConfigureItemInventory(()=>clearReturnSession.OutsideInventorySnapshot,()=>clearReturnSession.InventoryRevision,outsideItemDefinitions);
            outsideExploration.View.ConfigureItemUse(slot=>inputProvider.QueueOutsideItemPress(slot),id=>gameSystem.OutsideExploration.ItemCooldownRemaining(id),OutsideItemKeyLabel,id=>OutsideUseDefinition(id)?.CooldownFrames??0);
            outsideExploration.View.ConfigureMiniMap(()=>clearReturnSession.InventoryRevision,()=>Olca.Core.Logic.Integration.OutsideTrialMapOverview.Build(clearReturnSession.Snapshot,gameSystem.OutsideExploration.Core));
            outsideExploration.View.ConfigureNavigation(()=>OutsideNavigation);
            outsideExploration.View.ConfigureKamuiShortcut(OpenOutsideWheelFromHud);
            outsideExploration.View.ConfigureCombatFeedback(gameFieldView!=null?gameFieldView.FeedbackNumberStyle:null);BindOutsideRecovery();BindOutsideSupply();BindOutsideCardSupply();BindOutsideTrialPoison();BindOutsideShop();BindOutsideMapDoor();
        }
        private Olca.Application.Management.OutsideExplorationPresentationBinding pairBinding445;
        private Olca.Application.Management.OutsideExplorationRuntime pairRuntime445;
        private Olca.Core.Logic.Integration.OutsideExplorationSession pairSession445;
        private bool pairOpening445,pairPaused445;private long pairEpoch445;
        private bool PairRequestCurrent445(long epoch,object owner,Olca.Application.Management.OutsideExplorationPresentationBinding binding,Olca.Core.Logic.Integration.OutsideExplorationSession session)
            =>this!=null&&epoch==pairEpoch445&&ReferenceEquals(owner,gameSystemSession)&&ReferenceEquals(binding,pairBinding445)&&ReferenceEquals(session,pairSession445);
        private UniTask OpenPair445Async(bool retry=false,System.Func<System.Threading.CancellationToken,System.Threading.Tasks.Task<GameObject>> factory=null,int handVariant=0)=>OpenTrial445Async(retry,factory,handVariant,false);
        private async UniTask OpenTrial445Async(bool retry,System.Func<System.Threading.CancellationToken,System.Threading.Tasks.Task<GameObject>> factory,int handVariant,bool flying,bool forest=false)
        {
            if(pairSession445!=null||pairOpening445||!CustomizationUiLive||!OutsideHubEligible||!retry&&outsideExploration?.View?.CanEnterPair445!=true)return;
            pairOpening445=true;var owner=gameSystemSession;long epoch=++pairEpoch445;
            Olca.Application.Management.OutsideExplorationPresentationBinding openingBinding=null;Olca.Core.Logic.Integration.OutsideExplorationSession openingSession=null;
            bool Current()=>PairRequestCurrent445(epoch,owner,openingBinding,openingSession);
            try{
                openingSession=pairSession445=forest?Olca.Core.Logic.Integration.OutsideExplorationSession.CreateForestTrial460(gameSystem.OutsideExploration,memoryCheckpoints?.Definitions):flying?Olca.Core.Logic.Integration.OutsideExplorationSession.CreateFlyingTrial454(gameSystem.OutsideExploration,memoryCheckpoints?.Definitions):Olca.Core.Logic.Integration.OutsideExplorationSession.CreatePairTrial445(gameSystem.OutsideExploration,memoryCheckpoints?.Definitions,handVariant);
                pairRuntime445=new Olca.Application.Management.OutsideExplorationRuntime(pairSession445);pairPaused445=false;
                var services=gameSystem;var font=panelFactory.GameplayFont;
                openingBinding=pairBinding445=new Olca.Application.Management.OutsideExplorationPresentationBinding(services.Views,pairSession445,
                    factory??(ct=>{ct.ThrowIfCancellationRequested();return System.Threading.Tasks.Task.FromResult(CreateOutsideWorldView504(services,font));}),
                    ()=>Current(),()=>{if(Current())ReturnPair445Async().Forget();},pairRuntime445,inputProvider,
                    icon:card=>customScreenView!=null?customScreenView.GetCardIconForCard(card):null,screenKey:forest?Olca.Core.Logic.Integration.OutsideExplorationSession.ForestDefinition460:flying?Olca.Core.Logic.Integration.OutsideExplorationSession.FlyingDefinition454:Olca.Core.Logic.Integration.OutsideExplorationSession.PairDefinition445);
                var result=await openingBinding.OpenAsync();
                if(!Current())return;
                if(!result.Succeeded)throw new System.InvalidOperationException(result.Error??"連戦試用を開けませんでした");
                pairBinding445.View.ConfigurePairControls445(()=>RestartPair445(),()=>pairPaused445=!pairPaused445,()=>PairStatus445(),flying||forest?(System.Action)null:()=>RestartPair445((pairSession445.PairHandVariant445+1)%3));
                if(!flying&&!forest)pairBinding445.View.ConfigureTrialRedraw502(()=>{if(Current()&&!pairPaused445)pairBinding445.RequestTrialRedraw502();},()=>Current()&&!pairPaused445&&pairBinding445.CanRedrawTrialHand502);
                pairBinding445.View.ConfigureCombatFeedback(gameFieldView!=null?gameFieldView.FeedbackNumberStyle:null);pairBinding445.ResetInputForFocus(applicationFocused);
            }catch(System.Exception e)when(e is System.ArgumentException||e is System.InvalidOperationException||e is System.OperationCanceledException){
                if(!Current())return;ReleasePair445();if(ReferenceEquals(owner,gameSystemSession)&&CustomizationUiLive){logger?.LogWarning("連戦試用: "+e.Message);ReturnPair445Async().Forget();}
            }finally{if(Current())pairOpening445=false;}
        }
        private string PairStatus445()
        {
            var s=pairSession445;if(s==null)return "";
            if(s.IsForest460)return "モリ / カベは ジャンプ・タマは クウチュウから\n"+(s.Player.IsDead?"HP0 / モウイチド":s.PairCompleted445?"2タイ ゲキハ / モドる":pairPaused445?"テイシチュウ":s.PairStage445==1?"1/2 ゴブリン / コエテ ケルか カード":"2/2 ヒコウ / クウチュウか チャクチを ネラう")+" / ホゾン・ホウシュウなし";
            if(s.IsFlyingTrial454)return "ヒコウ（カリ） / ハセンの チャクチを ヨケテ ハンゲキ\n"+(s.Player.IsDead?"HP0 / モウイチド":s.PairCompleted445?"ゲキハ / モウイチド・モドる":pairPaused445?"テイシチュウ":"フユウは タカい / チャクチゴに スキ")+" / ホゾン・ホウシュウなし";
            string state=s.Player.IsDead?"HP0 / モウイチド":s.PairCompleted445?"2タイ ゲキハ / モウイチド・モドる":pairPaused445?"テイシチュウ":s.PairIntermissionRemaining445>0?"ゴブリン ゲキハ / ツギは スライム":s.PairStage445==1?"1/2 ゴブリン / カードを ツカうか ノコす":"2/2 スライム / チャクチを ヨム";
            return "テフダ "+(s.PairHandVariant445==0?"キホン":s.PairHandVariant445==1?"A":"B")+" / ベツテフダで ハジメカラ・モウイチドは キホン\n"+state+"  |  ノコリ "+(s.Cards.Hand.Count+s.Cards.RemainingCount)+"マイ / ホゾン・ホウシュウなし";
        }
        private void ReleasePair445()
        {
            pairEpoch445++;var binding=pairBinding445;var runtime=pairRuntime445;var session=pairSession445;pairBinding445=null;pairRuntime445=null;pairSession445=null;pairPaused445=false;pairOpening445=false;
            binding?.Dispose();runtime?.Dispose();session?.Dispose();
        }
        private void RestartPair445(int handVariant=0){if(pairOpening445||pairSession445==null)return;bool flying=pairSession445.IsFlyingTrial454,forest=pairSession445.IsForest460;ReleasePair445();OpenTrial445Async(true,null,handVariant,flying,forest).Forget();}
        private async UniTask ReturnPair445Async()
        {
            ReleasePair445();if(!CustomizationUiLive||!OutsideHubEligible||outsideExploration==null)return;
            long epoch=pairEpoch445;var owner=gameSystemSession;var binding=outsideExploration;
            bool Current()=>this!=null&&epoch==pairEpoch445&&ReferenceEquals(owner,gameSystemSession)&&ReferenceEquals(binding,outsideExploration);
            outsideExplorationOpening=true;try{var result=await binding.OpenAsync();if(Current()&&result.Succeeded&&binding.View!=null){ResetOutsideRouteInput();BindOutsidePresentation();}}finally{if(Current())outsideExplorationOpening=false;}
        }

        private string outsideCardSupplyMessage;private int outsideCardSupplyAttemptFrame=-1;
        private bool OutsideCardSupplyReady=>OutsideHubEligible&&!GameplayPause.InputBlocked&&outsideLandingRoute&&outsideExploration?.IsOpen==true&&outsideExploration.View.CanPlay&&!IsUserPaused&&!outsideWheelPaused&&!DialogueOpen&&gameSystem.Dialogs.ActiveCount==0&&Time.frameCount!=outsideCardSupplyAttemptFrame&&gameSystem.OutsideExploration.Player?.IsDead==false&&Olca.Core.Logic.Integration.OutsideTrialRoute.CanClaimCardSupply(gameSystem.OutsideExploration.Core)&&!clearReturnSession.HasClaimedOutsideSupply(Olca.Core.Logic.Integration.OutsideTrialRoute.CardSupplyId);
        private void ClaimOutsideCardSupply(){if(!OutsideCardSupplyReady)return;outsideCardSupplyAttemptFrame=Time.frameCount;outsideExploration.Pump(false);outsideCardSupplyMessage=clearReturnSession.TryClaimTrialExplorationCards(ReturnSettings(),out var count,out var tokens,out var error)?"カード "+count+"マイ / チョウカ "+tokens+"トークン\nヘンセイチテンに モドって30マイへ":error;outsideExploration.View.Render();}
        private void BindOutsideCardSupply(){outsideCardSupplyMessage=null;outsideExploration.View.ConfigureCardSupply(ClaimOutsideCardSupply,()=>OutsideCardSupplyReady,()=>"シヨウ カードバコ（カリ）\n"+(outsideCardSupplyMessage??(clearReturnSession.HasClaimedOutsideSupply(Olca.Core.Logic.Integration.OutsideTrialRoute.CardSupplyId)?"ウケトリズミ":"ソード★4 / ボム★4 / ソード★★2\n"+(Olca.Core.Logic.Integration.OutsideTrialRoute.CanClaimCardSupply(gameSystem.OutsideExploration.Core)?inputProvider.OutsideInteractionLabel+" デ ウケトル":"チカヅイテ シラベル"))));}

        private const string ManagedOutsideShop="outside-trial-shop";private bool outsideShopOpening,outsideShopActive;private long outsideShopEpoch;
        private bool OutsideShopReady=>!outsideShopOpening&&!outsideShopActive&&OutsideHubEligible&&!GameplayPause.InputBlocked&&outsideLandingRoute&&outsideExploration?.IsOpen==true&&outsideExploration.View.CanPlay&&!IsUserPaused&&!outsideWheelPaused&&!DialogueOpen&&gameSystem.Dialogs.ActiveCount==0&&Olca.Core.Logic.Integration.OutsideTrialRoute.CanVisitShop(gameSystem.OutsideExploration.Core);
        private void BindOutsideShop()=>outsideExploration.View.ConfigureShop(OpenOutsideShop,()=>OutsideShopReady,()=>"シヨウ ショップ（カリ）\n"+(Olca.Core.Logic.Integration.OutsideTrialRoute.CanVisitShop(gameSystem.OutsideExploration.Core)?inputProvider.OutsideInteractionLabel+" デ ハイル":"チカヅイテ シラベル"));
        private void OpenOutsideShop(){if(!OutsideShopReady)return;outsideExploration.Pump(false);outsideShopOpening=outsideShopActive=true;long epoch=++outsideShopEpoch;SetUserPaused(true);SetPausePanelVisible(false);ShowOutsideShopAsync(epoch).Forget();}
        private async UniTaskVoid ShowOutsideShopAsync(long epoch){var owner=gameSystemSession;var result=await gameSystem.Views.ShowAsync(ManagedOutsideShop);if(this==null||epoch!=outsideShopEpoch||!ReferenceEquals(owner,gameSystemSession))return;outsideShopOpening=false;if(!result.Succeeded){outsideShopActive=false;if(!result.Cancelled)logger?.LogWarning(result.Error);SetUserPaused(false);}}
        private void AbortOutsideShop(){outsideShopEpoch++;outsideShopOpening=outsideShopActive=false;if(gameSystem?.Views.CurrentKey==ManagedOutsideShop)gameSystem.Views.CloseCurrent();}
        private void CloseOutsideShop(){if(!outsideShopActive)return;AbortOutsideShop();SetUserPaused(false);ResetOutsideRouteInput();}
        private void RegisterOutsideShop()
        {
            if(gameSystem==null)return;gameSystem.Views.Register(this,ManagedOutsideShop,
                ct=>{ct.ThrowIfCancellationRequested();return System.Threading.Tasks.Task.FromResult(panelFactory.Component<Olca.Presentation.Management.OutsideShopView>("OutsideShopView",view=>view.Initialize(panelFactory.Font,clearReturnSession,Olca.Application.Management.TrialCustomizationDefinitions.OutsideShop(customizationCatalog,customizationAbilityCatalog,CurrentCollectionDefinitions(),ReturnSettings()),CloseOutsideShop,isAlive:()=>this!=null&&isActiveAndEnabled&&outsideShopActive&&IsUserPaused&&outsideExploration?.IsOpen==true)).gameObject);},
                (panel,context)=>{if(!outsideShopActive||!isActiveAndEnabled||!IsUserPaused||outsideExploration?.IsOpen!=true)throw new System.OperationCanceledException();SetPausePanelVisible(false);var view=panel.GetComponent<Olca.Presentation.Management.OutsideShopView>();view.RebindDefinition(Olca.Application.Management.TrialCustomizationDefinitions.OutsideShop(customizationCatalog,customizationAbilityCatalog,CurrentCollectionDefinitions(),ReturnSettings()));view.Open(context);},
                panel=>{if(panel!=null)panel.GetComponent<Olca.Presentation.Management.OutsideShopView>().Hide();});
        }

        private string outsideTrialPoisonMessage;private int outsideTrialPoisonAttemptFrame=-1;
        private bool OutsideTrialPoisonReady=>OutsideHubEligible&&!GameplayPause.InputBlocked&&outsideLandingRoute&&outsideExploration?.IsOpen==true&&outsideExploration.View.CanPlay&&!IsUserPaused&&!outsideWheelPaused&&!DialogueOpen&&gameSystem.Dialogs.ActiveCount==0&&Time.frameCount!=outsideTrialPoisonAttemptFrame&&gameSystem.OutsideExploration.CanTryTrialPoison;
        private void ApplyOutsideTrialPoison()
        {
            if(!OutsideTrialPoisonReady)return;outsideTrialPoisonAttemptFrame=Time.frameCount;outsideExploration.Pump(false);
            outsideTrialPoisonMessage=gameSystem.OutsideExploration.TryApplyTrialPoison(clearReturnSession,memoryCheckpoints?.Definitions,out var error)?"ドクをフヨ・ホゾンしました":error;ResetOutsideRouteInput();outsideExploration.View.Render();
        }
        private void BindOutsideTrialPoison()
        {
            outsideTrialPoisonMessage=null;outsideExploration.View.ConfigureTrialPoison(ApplyOutsideTrialPoison,()=>OutsideTrialPoisonReady,()=>"シヨウ ドク（カリ）\n"+(Olca.Core.Logic.Integration.OutsideExplorationSession.TrialPoisonDurationFrames/60)+"ビョウ / "+(Olca.Core.Logic.Integration.OutsideExplorationSession.TrialPoisonIntervalFrames/60)+"ビョウごとHP"+Olca.Core.Logic.Integration.OutsideExplorationSession.TrialPoisonDamage+"\n"+(outsideTrialPoisonMessage??(Olca.Core.Logic.Integration.OutsideTrialRoute.CanTryPoison(gameSystem.OutsideExploration.Core)?inputProvider.OutsideInteractionLabel+" デ フヨ・ソクホゾン":"チカヅイテ シラベル")));
        }
        /// <summary>通常Bootstrapだけの導線。旧直起動/明示fixtureは従来の入口を維持する。</summary>
        public void ConfigureOutsideLandingRoute(){if(manager!=null)throw new System.InvalidOperationException("起動前に導線を設定してください");outsideLandingRoute=true;}
        // 完了した攻略のmarkerは残る。現在の帰還に対して準備済みの計画だけを優先する。
        private bool HasPreparedOutsideDeparture => clearReturnSession?.Snapshot.NextDeparture!=null&&clearReturnSession.Snapshot.NextDeparture.ParentRunId==(clearReturnSession.Snapshot.Flow?.RunId??NextDepartureData.InitialParent);
        private bool OutsideHubEligible => clearReturnSession?.Ready==true&&!clearReturnSession.HasPendingSave&&!progressStartupBlocked&&clearReturnError==null&&clearReturnSession.Error==null&&(!awaitingCheckpointChoice||clearReturnSession.Snapshot.Flow?.Stage==ClearReturnStage.Returned)&&!HasIncompleteReturn&&!HasPreparedOutsideDeparture&&(initialHub||clearReturnSession.Snapshot.Flow?.Stage==ClearReturnStage.Returned);
        private bool IsOutsideEntranceCandidate(Olca.Core.Logic.Integration.OutsideExplorationCore core)=>outsideLandingRoute&&Olca.Core.Logic.Integration.OutsideTrialRoute.CanInspect(core);
        private bool OutsideEntranceReady => IsOutsideEntranceCandidate(gameSystem?.OutsideExploration.Core)&&outsideExploration?.IsOpen==true&&outsideExploration.View.CanPlay&&OutsideHubEligible&&!IsUserPaused&&!DialogueOpen&&!outsideWheelPaused&&!GameplayPause.InputBlocked&&gameSystem.Dialogs.ActiveCount==0;
        private void EnterOutsideDungeon(){
            if(!OutsideEntranceReady)return;
            // モーダルへ渡す境界で旧loopの観測/floorを閉じる。未消化時間を後から移動へ流さない。
            outsideExploration.Pump(false);outsideClosedFrame=Time.frameCount;ResetOutsideRouteInput();outsideEntranceRequest=true;try{outsideExploration.ReturnToHub();}finally{outsideEntranceRequest=false;}
        }
        private Olca.Presentation.Management.GameplayPanelFactory.ChromeBinding gameplayChrome;
        private int outsideClosedFrame=-1;
        private bool OutsideRouteBusy=>pairSession445!=null||pairOpening445||outsideMapTravelBusy||outsideMapTravelNeedsBind||outsideExplorationOpening||outsideExploration?.IsOpen==true;
        private Olca.Presentation.Management.OutsideKamuiWheelDialog outsideWheel;
        private bool outsideWheelPaused,outsideWheelHeld;private object outsideWheelInputContext;
        private enum OutsideWheelInputOwner{None,Pad,Pc,Menu,Hud}
        private OutsideWheelInputOwner outsideWheelInputOwner;private int outsideWheelKeyboard=-1;
        private int outsideWheelPad=-1;
        private long outsideWheelEpoch;
        private void SetOutsideWheelPaused(long epoch,bool value)
        {
            if(epoch!=outsideWheelEpoch)return;
            outsideWheelPaused=value;
            GameplayPause.SetPaused(value||IsUserPaused||DialogueOpen);
            gameplayAudio?.SetPaused(value||IsUserPaused||!isActiveAndEnabled);
            ResetOutsideRouteInput();
        }
        private void AbortOutsideWheel(bool release=false)
        {
            if(outsideWheel!=null)outsideWheel.Abort();
            if(outsideWheelPaused)SetOutsideWheelPaused(outsideWheelEpoch,false);
            if(release){outsideWheelInputContext=null;outsideWheelHeld=false;outsideWheelEpoch++;if(outsideWheel!=null){if(UnityEngine.Application.isPlaying)Destroy(outsideWheel.gameObject);else DestroyImmediate(outsideWheel.gameObject);}outsideWheel=null;}
            outsideWheelPad=outsideWheelKeyboard=-1;outsideWheelInputOwner=OutsideWheelInputOwner.None;
        }
        private bool SampleOutsideWheelOpen(object context,bool held)
        {
            if(!ReferenceEquals(outsideWheelInputContext,context)){
                AbortOutsideWheel();outsideWheelInputContext=context;outsideWheelHeld=held;return false;
            }
            bool edge=held&&!outsideWheelHeld;outsideWheelHeld=held;return context!=null&&edge;
        }
        private void UpdateOutsideWheel()
        {
            if(inputProvider==null)return;
            var context=outsideExploration?.IsOpen==true?outsideExploration.Context:null;
            bool same=ReferenceEquals(outsideWheelInputContext,context);
            bool found=inputProvider.ReadOutsideWheel(same&&outsideWheel?.IsOpen==true&&outsideWheelInputOwner==OutsideWheelInputOwner.Pad?outsideWheelPad:-1,out var pad,out var held,out var decide,out var stick);
            bool edge=SampleOutsideWheelOpen(context,held);
            var pc=inputProvider.ReadOutsidePcWheel(context,outsideWheel?.IsOpen==true&&outsideWheelInputOwner==OutsideWheelInputOwner.Pc?outsideWheelKeyboard:-1,out var keyboard);
            if(outsideWheel?.IsOpen==true){if(outsideWheelInputOwner==OutsideWheelInputOwner.Menu||outsideWheelInputOwner==OutsideWheelInputOwner.Hud){if(outsideWheelInputOwner==OutsideWheelInputOwner.Hud&&pc.ToggleDown)outsideWheel.Abort();else outsideWheel.RefreshMenu();return;}if(outsideWheelInputOwner==OutsideWheelInputOwner.Pc)outsideWheel.TickPc(pc);else{
                var samples=inputProvider.ReadOutsideWheelSamples(outsideWheelPad);
                // 切断時は古い決定より取消を優先。生存中はA時点の方向から順番に適用する。
                if(found)foreach(var sample in samples){if(!outsideWheel.IsOpen)break;outsideWheel.Tick(sample.Held,sample.Confirm,sample.Direction);}
                if(outsideWheel.IsOpen)outsideWheel.Tick(found&&held,decide,stick);
            }return;}
            bool pcOpen=pc.ToggleDown&&pc.KeyboardAvailable;
            // 同時開始も既存の最後に使った入力機器に従う。表示中は開始した入力方式を固定する。
            if(edge&&pcOpen&&InputGuideActivity.Current==InputGuideDevice.Gamepad)pcOpen=false;
            if((!edge&&!pcOpen)||outsideExploration?.IsOpen!=true||!CustomizationUiLive||IsUserPaused||DialogueOpen||GameplayPause.InputBlocked||Time.timeScale<=0||gameSystem.Dialogs.ActiveCount!=0||context.DialogBlocksInput)return;
            if(outsideWheel==null)outsideWheel=panelFactory.Component<Olca.Presentation.Management.OutsideKamuiWheelDialog>("OutsideKamuiWheelDialog",v=>v.Initialize(panelFactory.Font));
            var owner=context;long epoch=++outsideWheelEpoch;
            System.Func<bool> alive=()=>CustomizationUiLive&&outsideExploration?.IsOpen==true&&ReferenceEquals(outsideExploration.Context,owner);
            System.Func<bool> allowed=()=>!IsUserPaused&&!DialogueOpen;
            ConfigureOutsideWheelChoices(alive,epoch);
            if(pcOpen){outsideWheelInputOwner=OutsideWheelInputOwner.Pc;outsideWheelKeyboard=keyboard;
                string label=inputProvider.KeyboardProfile.Bindings.TryGetValue(("keyboard","outside","WheelPrimary"),out var key)&&key!=null?key:"ミワリアテ";
                outsideWheel.OpenPc(gameSystem.Dialogs,owner,alive,allowed,value=>SetOutsideWheelPaused(epoch,value),pc,label);
            }else{outsideWheelInputOwner=OutsideWheelInputOwner.Pad;outsideWheelPad=pad;
                string ButtonLabel(string key)=>inputProvider.GamepadProfile.Bindings.TryGetValue(("gamepad",key=="WheelPrimary"?"outside":"menu",key),out var value)&&value!=null?UnityInputProvider.GamepadBindingLabel(value):"ミワリアテ";
                outsideWheel.Open(gameSystem.Dialogs,owner,alive,allowed,value=>SetOutsideWheelPaused(epoch,value),decide,stick,ButtonLabel("WheelPrimary"),ButtonLabel("Decide"));
            }
        }
        private void ConfigureOutsideWheelChoices(System.Func<bool> alive,long epoch)
        {
            var choices=departureStyles.Where(v=>(v.Id==DepartureStyleDefinition.BasicId||v.Id==DepartureStyleDefinition.TrialFire.Id)&&v.IsUnlocked(clearReturnSession.Snapshot)).ToArray();
            outsideWheel.ConfigureChoices(choices.Select(v=>v.Id==DepartureStyleDefinition.BasicId?"ツウジョウ ジョウタイ":v.Name+" / ヒ・キック カリ").ToArray(),System.Array.FindIndex(choices,v=>v.Id==gameSystem.OutsideExploration.Player?.DepartureStyle.Id),index=>alive()&&epoch==outsideWheelEpoch&&index>=0&&index<choices.Length&&gameSystem.OutsideExploration.TrySwitchOutsideStyle(clearReturnSession,choices[index],memoryCheckpoints?.Definitions,out _));
        }
        // 専用HUDボタンは既存の項目クリック確定/取消と停止所有を使い、Pad保持を要求しない。
        private void OpenOutsideWheelFromHud()
        {
            if(outsideExploration?.IsOpen!=true||outsideExploration.View.CanPlay!=true||!CustomizationUiLive||IsUserPaused||DialogueOpen||GameplayPause.InputBlocked||Time.timeScale<=0||gameSystem.Dialogs.ActiveCount!=0||outsideWheel?.IsOpen==true)return;
            if(outsideWheel==null)outsideWheel=panelFactory.Component<Olca.Presentation.Management.OutsideKamuiWheelDialog>("OutsideKamuiWheelDialog",v=>v.Initialize(panelFactory.Font));
            var owner=outsideExploration.Context;long epoch=++outsideWheelEpoch;
            System.Func<bool> alive=()=>CustomizationUiLive&&outsideExploration?.IsOpen==true&&ReferenceEquals(outsideExploration.Context,owner);
            ConfigureOutsideWheelChoices(alive,epoch);outsideWheelInputOwner=OutsideWheelInputOwner.Hud;outsideWheelInputContext=owner;outsideWheelHeld=false;
            outsideWheel.OpenMenu(gameSystem.Dialogs,owner,alive,()=>!IsUserPaused&&!DialogueOpen,value=>SetOutsideWheelPaused(epoch,value),"項目をタップ / クリック: 確定\n戻る: 閉じる");
        }
        private void OpenOutsideWheelFromPause()
        {
            if(!IsUserPaused||outsideExploration?.IsOpen!=true||managedPauseView?.Context?.IsCurrent!=true||managedPauseView.Covered||gameSystem.Dialogs.ActiveCount!=0)return;
            if(outsideWheel==null)outsideWheel=panelFactory.Component<Olca.Presentation.Management.OutsideKamuiWheelDialog>("OutsideKamuiWheelDialog",v=>v.Initialize(panelFactory.Font));
            var owner=managedPauseView.Context;var outside=outsideExploration.Context;long epoch=++outsideWheelEpoch;
            System.Func<bool> alive=()=>this!=null&&CustomizationUiLive&&IsUserPaused&&owner.IsCurrent&&outsideExploration?.IsOpen==true&&ReferenceEquals(outsideExploration.Context,outside);
            ConfigureOutsideWheelChoices(alive,epoch);outsideWheelInputOwner=OutsideWheelInputOwner.Menu;managedPauseView.CoverForDialog();
            string guide=Olca.Presentation.Management.GameplayPauseView.InputGuideText(GameplayGamepadProfile,InputGuideActivity.Current==InputGuideDevice.Gamepad);
            bool opened=false;
            try{opened=outsideWheel.OpenMenu(gameSystem.Dialogs,owner,alive,()=>alive()&&!DialogueOpen,value=>{SetOutsideWheelPaused(epoch,value);if(!value&&this!=null&&epoch==outsideWheelEpoch&&owner.IsCurrent&&IsUserPaused)managedPauseView.RestoreAfterDialog();},guide);}
            finally{if(!opened&&this!=null&&owner.IsCurrent&&IsUserPaused)managedPauseView.RestoreAfterDialog();}
        }
        private void ResetOutsideRouteInput(){logicalLoop?.ReleaseInput();inputProvider?.QueueSnapshot();ResetTouchInput();}
        private async UniTaskVoid OpenOutsideExplorationAsync()
        {
            if(gameSystem==null||(!OutsideHubEligible&&!CanRestoreOutsideRecovery)||(!CanSelectDungeon&&!CanRestoreOutsideRecovery&&outsideExploration?.HasLostView!=true)||styleSelectionOpen||exchangeOpen||gameSystem.Dialogs.ActiveCount!=0)return;
            outsideDepartureError=null;outsideExplorationOpening=true;ResetOutsideRouteInput();
            var openingOwner=gameSystemSession;var openingEpoch=outsideMapTravelEpoch;Olca.Application.Management.OutsideExplorationPresentationBinding openingBinding=null;bool presentationFailed=false;
            bool SameOpening()=>ReferenceEquals(openingOwner,gameSystemSession)&&openingEpoch==outsideMapTravelEpoch&&(openingBinding==null||ReferenceEquals(openingBinding,outsideExploration));
            try{
                try{gameSystem.OutsideExploration.RestoreForPresentation(clearReturnSession.Snapshot.OutsidePlayerSave,clearReturnSession.Snapshot.OutsideRuntimeSave,clearReturnSession.Snapshot.OutsideRecoveryPointId,memoryCheckpoints?.Definitions,outsideLandingRoute&&gameSystem.OutsideExploration.Core.Frame==0?Olca.Core.Logic.Integration.OutsideTrialRoute.ResolveTraversal(clearReturnSession.Snapshot.OutsideRuntimeSave):null,clearReturnSession.Snapshot.OutsideItemState);}catch(System.Exception e)when(e is System.ArgumentException||e is System.InvalidOperationException||e is System.OverflowException){clearReturnError=e.Message;ShowClearReturn();return;}
                if(outsideExploration==null){var services=gameSystem;var font=panelFactory.GameplayFont;
                    // 製品の特殊アイテム解放ではない、通常導線から触れる明示試走。進行済みSessionは付け替えない。
                    if(services.OutsideExploration.Player==null){try{Olca.Core.Logic.Integration.OutsideTrialRoute.ResolveRecovery(services.OutsideExploration.Core,clearReturnSession.Snapshot.OutsideRecoveryPointId);}catch(System.ArgumentException e){clearReturnError=e.Message;ShowDungeonSelection();return;}}
                    if(services.OutsideExploration.TryInitializePlayer(()=>CreateCoreFactory().CreatePlayer(ReturnSettings(),clearReturnSession.Snapshot.Level,battleStaggerFrames,playerPoiseRecoveryFrames)))services.OutsideExploration.RecoverOutside(clearReturnSession.Snapshot.OutsideRecoveryPointId);
                    if(outsideLandingRoute&&services.OutsideExploration.Core.Frame==0&&!services.OutsideExploration.IsPresented)services.OutsideExploration.TryConfigureTraversal(Olca.Core.Logic.Integration.OutsideTrialRoute.ResolveTraversal(clearReturnSession.Snapshot.OutsideRuntimeSave));
                    outsideExploration=new Olca.Application.Management.OutsideExplorationPresentationBinding(services.Views,services.OutsideExploration,
                        ct=>{ct.ThrowIfCancellationRequested();var panel=CreateOutsideWorldView504(services,font);panel.GetComponent<Olca.Presentation.Exploration.OutsideExplorationView>().ConfigureItemInventory(()=>clearReturnSession.OutsideInventorySnapshot,()=>clearReturnSession.InventoryRevision,outsideItemDefinitions);return System.Threading.Tasks.Task.FromResult(panel);},
                        ()=>CustomizationUiLive&&OutsideHubEligible&&clearReturnVisible,
                        ()=>{if(!CustomizationUiLive||!OutsideHubEligible)return;outsideClosedFrame=Time.frameCount;ResetOutsideRouteInput();outsideDungeonSelection=outsideEntranceRequest;ShowDungeonSelection();if(outsideDungeonSelection){clearReturnView.FocusMenuControl("ConfirmDungeonSelection");clearReturnView.FocusMenuControl("DungeonChoice_"+selectedDungeon);}else clearReturnView.FocusMenuControl("OutsideExplorationEntry");},services.OutsideRuntime,inputProvider,RequestOutsidePause,card=>customScreenView!=null?customScreenView.GetCardIconForCard(card):null,EnterOutsideDungeon,()=>OutsideEntranceReady,()=>outsideLandingRoute&&services.OutsideExploration.Core.TrialMapId==null,()=>outsideMapTravelBusy||inputProvider?.HasPendingOutsidePcOpen==true||outsideRecoveryPending||outsideRecoveryAppliedFrame==Time.frameCount,()=>CanRestoreOutsideRecovery,UseOutsideItemShortcut);
                }
                try{ApplySavedOutsideEquipment();PrepareSelectedExplorationDeck();}catch(System.Exception e)when(e is System.ArgumentException||e is System.InvalidOperationException||e is System.OverflowException){outsideDepartureError=e.Message;outsideExplorationOpening=false;ShowDungeonSelection();return;}
                openingBinding=outsideExploration;var result=await openingBinding.OpenAsync();
                if(!SameOpening())return;
                if(result.Succeeded&&CustomizationUiLive&&outsideExploration.View!=null)BindOutsidePresentation();
                if(!result.Succeeded&&!result.Cancelled&&CustomizationUiLive){presentationFailed=true;logger?.LogWarning(result.Error);}
            }finally{if(SameOpening()){outsideExplorationOpening=false;if(CustomizationUiLive){ResetOutsideRouteInput();if(presentationFailed)ShowDungeonSelectionWithNotice("探索画面を表示できませんでした。外界探索から再試行してください。");}}}
        }
        private bool CanManageExplorationDeck=>gameSystem!=null&&OutsideHubEligible&&Olca.Core.Logic.Integration.OutsideTrialRoute.CanEditDeck(gameSystem.OutsideExploration.Core);
        private void PrepareSelectedExplorationDeck()
        {
            using(var decks=new ExplorationDeckSession(gameSystemSession.Storage.ExplorationDecks(clearReturnSession.Snapshot.CheckpointGeneration))){
                if(!decks.Ready)throw new System.ArgumentException(decks.Error??"探索デッキ保存を確認できません");
                var profile=decks.Snapshot;var selected=profile.Decks.SingleOrDefault(d=>d.Id==profile.SelectedDeckId);var owned=clearReturnSession.Snapshot;Card[] cards=null;string key=null;
                if(profile.SelectedDeckId!=null){if(selected==null)throw new System.ArgumentException("使用中デッキがありません");if(!ExplorationDeckRules.TryValidate(owned,selected,out var error))throw new System.ArgumentException(error);cards=selected.Cards.Select(slot=>{var row=OwnedDefinition.Resolve(owned,slot);if(row==null||!ResolveOwnedDefinition(row,out var card))throw new System.ArgumentException("使用中デッキのカード定義が未解決です");return card;}).ToArray();key=selected.Id;}
                if(!gameSystem.OutsideExploration.QueueSelectedDeck(key,cards,owned==null?null:OwnedDefinition.AggregateCounts(owned),new Olca.Core.Logic.Battle.SeededBattleRandom(unchecked((uint)System.Guid.NewGuid().GetHashCode())),out var failure))throw new System.ArgumentException(failure);
            }
        }
        private Olca.Application.Management.ExplorationDeckLibrary explorationDeckLibrary;
        private void OpenExplorationDeckLibrary()
        {
            if(!CanManageExplorationDeck||!CanSelectDungeon||styleSelectionOpen||exchangeOpen||gameSystem.Dialogs.ActiveCount!=0)return;
            if(explorationDeckLibrary==null)explorationDeckLibrary=new Olca.Application.Management.ExplorationDeckLibrary(hostPanels,gameSystem.Views,gameSystem.Dialogs,panelFactory,
                ()=>gameSystemSession.Storage.ExplorationDecks(clearReturnSession.Snapshot.CheckpointGeneration),()=>clearReturnSession.Snapshot,
                row=>ResolveOwnedDefinition(row,out var card)?card:null,card=>customScreenView!=null?customScreenView.GetCardIconForCard(card):null,
                ()=>CustomizationUiLive&&CanManageExplorationDeck&&clearReturnVisible&&!IsUserPaused&&(initialHub||clearReturnSession.Snapshot.Flow?.Stage==ClearReturnStage.Returned),()=>{outsideDepartureError=null;outsideClosedFrame=Time.frameCount;ResetOutsideRouteInput();ShowDungeonSelection();clearReturnView.FocusMenuControl("ExplorationDeckEntry");});
            ResetOutsideRouteInput();explorationDeckLibrary.Open();
        }
        private bool CanSelectDungeon => !departureQuoteOpen && explorationDeckLibrary?.IsOpen!=true && !OutsideRouteBusy && !CustomizationAcquisitionOpen && !CustomizationEditorOpen && !CustomizationUnlockOpen && !progressDialogOpen && clearReturnVisible && !collectionOpen && !ownedDepartureEditing && !savedDeckMenuOpen &&
            !departureWriting && !progressStartupBlocked && clearReturnSession.Ready && !clearReturnSession.HasPendingSave &&
            (initialHub || clearReturnSession.Snapshot.Flow?.Stage == ClearReturnStage.Returned) &&
            clearReturnSession.Snapshot.NextDeparture?.ParentRunId != (clearReturnSession.Snapshot.Flow?.RunId ?? NextDepartureData.InitialParent);
        private void OpenDungeonSelection()
        {
            if (exchangeOpen || !CanSelectDungeon || styleSelectionOpen || !dungeonSelectionEnabled) return;
            outsideDepartureError=null;selectionBeforeOpen = selectedDungeon; dungeonSelectionOpen = true; ShowDungeonSelection();
        }
        // 出撃処理と同じ優先順を読み取るだけ。選択・検証結果・保存は変更しない。
        private string OutsideDepartureDeckDisplay(Deck draft=null)
        {
            var profile=clearReturnSession.Snapshot;var plan=profile.NextDeparture;
            if(plan?.ParentRunId==(profile.Flow?.RunId??NextDepartureData.InitialParent))return ClearReturnView.FormatDepartureDeckDisplay("カクテイズみの シュツゲキデッキ",plan.Start.DeckOrder.Length);
            if(draft!=null)return ClearReturnView.FormatDepartureDeckDisplay("コンカイのヘンセイ",draft.GetAllCards().Count);
            if(profile.EquippedDeckId!=null){var saved=SavedDecks.SingleOrDefault(d=>d.Id==profile.EquippedDeckId);bool valid=TryResolveSavedDeck(saved,out var deck,out var error);return ClearReturnView.FormatDepartureDeckDisplay(saved?.Name??"ソウビデッキがありません",valid?deck.GetAllCards().Count:saved?.Cards?.Length??0,valid?null:error);}
            return ClearReturnView.FormatDepartureDeckDisplay("キテイデッキ",CreateInitialDeck().GetAllCards().Count);
        }
        // 通常探索から帰還済みHubへ戻った場合も、選んだ行き先の費用確認へ連続させる。
        private bool SelectionStartsDeparture => initialHub || outsideDungeonSelection || (outsideLandingRoute && OutsideHubEligible);
        private void ShowDungeonSelection()=>ShowDungeonSelectionWithNotice(null);
        private void ShowDungeonSelectionWithNotice(string presentationNotice)
        {
            gameplayAudio?.PlayBgm(PlaceholderBgm.Exploration(dungeonBgm));
            clearReturnVisible = true; dungeonSelectionOpen = true;
            EnsureReturnView();
            clearReturnView.RenderDungeonSelection(dungeonChoices.Select(c => c.Label).ToArray(),
                Enumerable.Range(0, dungeonChoices.Count).Select(DungeonUnlocked).ToArray(), selectedDungeon,
                i => { if (!exchangeOpen && !styleSelectionOpen && dungeonSelectionOpen && CanSelectDungeon && DungeonUnlocked(i)) { selectedDungeon = i; outsideDepartureError=null; ShowDungeonSelection(); } },
                () => { if (exchangeOpen || styleSelectionOpen || !dungeonSelectionOpen || !CanSelectDungeon || !DungeonUnlocked(selectedDungeon)) return; bool depart=SelectionStartsDeparture;if(depart)StartNextDeparture();else{dungeonSelectionOpen=false;outsideDungeonSelection=false;ShowClearReturn();} },
                () => { if (exchangeOpen || styleSelectionOpen || !dungeonSelectionOpen || !CanSelectDungeon) return; selectedDungeon = selectionBeforeOpen; dungeonSelectionOpen = false;
                    if(outsideDungeonSelection){outsideDungeonSelection=false;OpenOutsideExplorationAsync().Forget();return;}
                    if (initialHub) { dungeonSelectionOpen = true; ShowDungeonSelection(); } else ShowClearReturn(); },
                !CanSelectDungeon, outsideDepartureError??clearReturnError ?? clearReturnSession.Error, RetryClearReturn,
                OpenStyleSelection, SelectedStyleDisplayName, OpenTokenExchange,
                dungeonChoices.Select(c => clearReturnSession.Snapshot.ClearedDungeons.Contains(c.Id)).ToArray(),
                Enumerable.Range(0,dungeonChoices.Count).Select(i => i==0 ? "最初から解放" : "一つ前のダンジョンをクリア").ToArray(),
                dungeonChoices.Select((c,i) => !DungeonUnlocked(i) ? null : ClearReturnView.FormatDungeonInformation(new DungeonDeparturePreview(
                    c.Floors==null ? new[]{c.Map()} : Enumerable.Range(0,c.Floors.FloorCount).Select(f=>c.Floors.CreateInitialMap(f))))).ToArray(), SelectionStartsDeparture, gameSystem!=null&&OutsideHubEligible?(System.Action)(()=>OpenOutsideExplorationAsync().Forget()):null,CanManageExplorationDeck?(System.Action)OpenExplorationDeckLibrary:null,outsideDungeonSelection?OutsideDepartureDeckDisplay():null,outsideDungeonSelection?(System.Action)OpenOutsideDepartureDeckMenu:null,CanEditOwnedDeparture,retrySaveAvailable:!CanSelectDungeon||outsideDepartureError==null||clearReturnError!=null||clearReturnSession.Error!=null||clearReturnSession.HasPendingSave,presentationNotice:presentationNotice);
        }

        /// <summary>外部で確定した階層列だけを使用する。既定シーンは従来の単階層経路。</summary>
        public void ConfigureFloorSequence(FloorSequenceDefinitions definitions)
        {
            if (manager != null) throw new System.InvalidOperationException("起動後は階層列を変更できません");
            floorDefinitions = definitions ?? throw new System.ArgumentNullException(nameof(definitions));
        }


        /// <summary>新規出撃前の編成入力。失敗時は既存設定・保存ファイル・所持枚数を変更しない。</summary>
        public bool TryConfigureDepartureDeck(IReadOnlyList<Card> cards,
            IReadOnlyDictionary<(string Id, ExceedLevel Level), int> ownedCounts, out string error)
        {
            if (manager != null) { error = "攻略開始後はデッキを切り替えられません"; return false; }
            if (!DepartureDeckRules.TryCreate(cards, ownedCounts, out var candidate, out error)) return false;
            configuredDepartureDeck = candidate;
            return true;
        }

        private GamepadVibrationAdapter gamepadVibration;
        private bool gamepadVibrationEnabled;
        private GamepadVibrationSettingsStore vibrationSettings;
        private string vibrationSettingsError;
        public bool GamepadVibrationEnabled=>gamepadVibrationEnabled;
        public bool TrySetGamepadVibrationEnabled(bool enabled,out string error)
        {
            if(!enabled)StopGamepadVibration();
            if(vibrationSettings==null){error="シンドウセッテイがミショキカです";return false;}
            if(!vibrationSettings.TrySave(enabled,out error)){vibrationSettingsError=error;return false;}
            vibrationSettingsError=null;gamepadVibrationEnabled=enabled;if(gamepadVibration!=null)gamepadVibration.Enabled=enabled;return true;
        }
        public bool TryPlayGamepadVibration(GamepadVibrationRequest request)=>isActiveAndEnabled&&(gamepadVibration?.TryPlay(request)??false);
        public void StopGamepadVibration()=>gamepadVibration?.Stop();
        private Olca.Presentation.Dungeon.CustomizationLoadoutView customizationEditorView;
        private Olca.Core.Logic.Customization.CustomizationEditDraft customizationDraft;
        private Button customizationEditorButton, customizationUnlockButton;
        private Olca.Presentation.Dungeon.CustomizationUnlockView customizationUnlockView;
        private bool customizationUnlockSavePending, customizationUnlockWasOpen;
        private bool customizationSavePending, customizationEditorInterrupted;
        private void OnDisable()
        {
            AbortOutsideShop();AbortOutsideFastTravel();AbortOutsideObjectives();AbortOutsideWheel();
            if(outsideEquipmentDraft!=null&&outsideEquipmentView!=null&&outsideEquipmentView.gameObject.activeSelf){outsideEquipmentInterrupted=true;outsideEquipmentView.Close();}
            gameplayAudio?.SetPaused(true);
            combatFeedbackAudio?.Bind(null);
            CancelExplorationResume();
            if(progressActionDialog!=null)progressActionDialog.Suspend();
            if(retreatDialog!=null)retreatDialog.Abort();
            checkpointViews?.CloseCurrent();

            if(pauseViewRegistered)pauseViews.CloseCurrent();else if (pauseOverlay != null) SetPausePanelVisible(IsUserPaused);
            StopGamepadVibration();
            if(!CustomizationAcquisitionOpen&&!CustomizationEditorOpen&&!CustomizationUnlockOpen)return;
            customizationAcquisitionView?.Close();
            customizationUnlockWasOpen=false;customizationUnlockView?.Close();
            customizationEditorView?.Close(); customizationDraft=null; customizationEditorInterrupted=true;
        }
        private void OnEnable()
        {
            gameplayAudio?.SetPaused(IsUserPaused||outsideWheelPaused);
            if(outsideMapTravelNeedsBind&&CustomizationUiLive&&OutsideHubEligible){outsideMapTravelNeedsBind=false;if(outsideExploration?.IsOpen==true)BindOutsidePresentation();else OpenOutsideExplorationAsync().Forget();}
            if(pauseViewRegistered&&IsUserPaused&&outsideEquipmentDraft==null)SetPausePanelVisible(true);
            if(outsideEquipmentInterrupted&&OutsideEquipmentOwnerLive){outsideEquipmentInterrupted=false;ShowOutsideEquipmentAsync().Forget();}
            if(hostPanels?.IsAlive==true)ShowCheckpointStatus(checkpointStatusOverride);
            if(progressActionDialog!=null)progressActionDialog.Resume(gameSystem?.Dialogs,ProgressOwner,progressActionDialog.IsNewGame?NewGameLifetime():ProgressLifetime());
            if(manager!=null&&!manager.IsSuspended)BindBattleFeedback(manager.CurrentBattle);
            if(!customizationEditorInterrupted||clearReturnSession?.Ready!=true)return;
            customizationEditorInterrupted=false;
            if(initialHub||outsideDungeonSelection)ShowDungeonSelection();else ShowClearReturn();
        }
        private bool CustomizationEditorOpen => customizationEditorView != null && customizationEditorView.gameObject.activeSelf;
        private bool CustomizationUnlockOpen => customizationUnlockView != null && customizationUnlockView.gameObject.activeSelf;
        private void OpenCustomizationUnlocks()
        {
            if(!CustomizationUiLive||clearReturnView?.ManagementContext?.DialogBlocksInput==true||!IsProgressHub||clearReturnSession.HasPendingSave||customizationCatalog==null)return;
            if(!TryGetCustomizationLayout(out _,out _)){clearReturnError="保存と定義が一致しません";if(initialHub||outsideDungeonSelection)ShowDungeonSelection();else ShowClearReturn();return;}
            customizationUnlockWasOpen=true;customizationUnlockSavePending=false;
            hostPanels.Show("equipment-unlock");customizationUnlockView.PrepareManagedOpen();clearReturnView.Hide();customizationUnlockView.Open(customizationCatalog,clearReturnSession.CustomizationSnapshot);RefreshProgressActions();
        }
        private void CloseCustomizationUnlocks()
        {
            if(!CustomizationUiLive||!CustomizationUnlockOpen||!customizationUnlockView.CanInteract||customizationUnlockSavePending)return;
            customizationUnlockWasOpen=false;customizationUnlockView.Close();if(initialHub||outsideDungeonSelection)ShowDungeonSelection();else ShowClearReturn();
        }
        private void ApplyCustomizationUnlockFromUi(string id)
        {
            if(!CustomizationUiLive||!CustomizationUnlockOpen||!customizationUnlockView.CanInteract||customizationUnlockSavePending)return;
            if(!TryApplyCustomizationUnlock(id,out _)){customizationUnlockSavePending=clearReturnSession.HasPendingSave;customizationUnlockView.SaveFailed(customizationUnlockSavePending);return;}
            customizationUnlockView.Applied(clearReturnSession.CustomizationSnapshot);
        }
        private void RetryCustomizationUnlockSave()
        {
            if(!CustomizationUiLive||!CustomizationUnlockOpen||!customizationUnlockView.CanInteract||!customizationUnlockSavePending)return;
            if(!clearReturnSession.Retry()){customizationUnlockView.SaveFailed(true);return;}
            customizationUnlockSavePending=false;customizationUnlockView.Applied(clearReturnSession.CustomizationSnapshot);
        }
        public bool TryGetCustomizationSources(out Olca.Core.Logic.Customization.CustomizationLoadoutSources sources,out string error)
        {
            sources=null;error=null;
            if(clearReturnSession?.Ready!=true||customizationCatalog==null){error="装備定義が未登録です";return false;}
            try{sources=new Olca.Core.Logic.Customization.CustomizationLoadoutSources(customizationCatalog,clearReturnSession.CustomizationSnapshot);return true;}
            catch(System.ArgumentException){error="保存と定義が一致しません";return false;}
        }
        private void OpenCustomizationEditor()
        {
            if (!CustomizationUiLive || clearReturnView?.ManagementContext?.DialogBlocksInput==true || !IsProgressHub || clearReturnSession.HasPendingSave || customizationCatalog == null) return;
            try {
                customizationDraft = new Olca.Core.Logic.Customization.CustomizationEditDraft(customizationCatalog, clearReturnSession.CustomizationSnapshot, clearReturnSession.Snapshot.Revision);
            } catch (System.ArgumentException) { clearReturnError="保存と定義が一致しません";if(initialHub||outsideDungeonSelection)ShowDungeonSelection();else ShowClearReturn();return; }
            customizationSavePending = false;
            hostPanels.Show("equipment-loadout");customizationEditorView.PrepareManagedOpen();clearReturnView.Hide();customizationEditorView.Open(customizationDraft); RefreshProgressActions();
        }
        private void CloseCustomizationEditor()
        {
            if (!CustomizationUiLive || !CustomizationEditorOpen || !customizationEditorView.CanInteract || customizationSavePending) return;
            customizationEditorView?.Close(); customizationDraft = null;
            if (initialHub||outsideDungeonSelection) ShowDungeonSelection(); else ShowClearReturn();
        }
        private void SaveCustomizationEditor()
        {
            if (!CustomizationUiLive || !CustomizationEditorOpen || !customizationEditorView.CanInteract || customizationDraft == null || customizationSavePending) return;
            if (clearReturnSession.Snapshot.Revision != customizationDraft.Revision) { customizationEditorView.SaveFailed(false); return; }
            if (!clearReturnSession.TrySetCustomizationLoadout(customizationCatalog, customizationDraft.Accessories, customizationDraft.Placements)) {
                customizationSavePending = clearReturnSession.HasPendingSave; customizationEditorView.SaveFailed(customizationSavePending); return;
            }
            CloseCustomizationEditor();
        }
        private void RetryCustomizationEditorSave()
        {
            if (!CustomizationUiLive || !CustomizationEditorOpen || !customizationEditorView.CanInteract || !customizationSavePending) return;
            if (!clearReturnSession.Retry()) { customizationEditorView.SaveFailed(true); return; }
            customizationSavePending = false; CloseCustomizationEditor();
        }

        private Olca.Core.Logic.Customization.ICustomizationAcquisitionProvider customizationAcquisitionProvider;
        private Olca.Presentation.Dungeon.CustomizationAcquisitionView customizationAcquisitionView;
        private Button customizationAcquisitionButton;
        private string customizationAcquisitionContext;
        private bool customizationAcquisitionPending;
        private bool CustomizationAcquisitionOpen=>customizationAcquisitionView!=null&&customizationAcquisitionView.gameObject.activeSelf;
        public void ConfigureCustomizationAcquisitions(Olca.Core.Logic.Customization.ICustomizationAcquisitionProvider provider)
        {
            if(manager!=null)throw new System.InvalidOperationException("取得候補は起動前に登録してください");
            customizationAcquisitionProvider=provider??throw new System.ArgumentNullException(nameof(provider));
        }
        private void OpenCustomizationAcquisitions()
        {
            if(!CustomizationUiLive||clearReturnView?.ManagementContext?.DialogBlocksInput==true||!IsProgressHub||clearReturnSession.HasPendingSave||customizationCatalog==null||customizationAcquisitionProvider==null)return;
            try{
                var flow=clearReturnSession.Snapshot.Flow;string run=flow?.Outcome==RunReturnOutcome.Cleared?flow.RunId:null;
                // クリア報酬は攻略IDを入手元IDに固定する。拠点イベントIDは入手元の明示入力。
                string fixedId=run==null?null:"clear:"+run;
                var saved=fixedId==null?null:clearReturnSession.FindCustomizationAcquisition(fixedId);
                var definition=saved==null?customizationAcquisitionProvider.Resolve(new Olca.Core.Logic.Customization.CustomizationAcquisitionContext(run,flow?.DungeonKey)):null;
                var requested=definition?.Snapshot;
                if(saved==null&&(requested==null||fixedId!=null&&requested.ContextId!=fixedId||requested.Candidates.Any(v=>v.ClearRunId!=run)))throw new System.ArgumentException("入手元と候補が一致しません");
                customizationAcquisitionContext=saved?.ContextId??requested.ContextId;
                bool prepared=saved!=null||clearReturnSession.TryPrepareCustomizationAcquisition(customizationCatalog,definition);
                customizationAcquisitionPending=clearReturnSession.HasPendingSave;
                if(!prepared&&!customizationAcquisitionPending)throw new System.ArgumentException(clearReturnSession.Error);
                hostPanels.Show("equipment-acquisition");customizationAcquisitionView.PrepareManagedOpen();clearReturnView.Hide();customizationAcquisitionView.Open(clearReturnSession.FindCustomizationAcquisition(customizationAcquisitionContext),clearReturnSession.CustomizationSnapshot,customizationAcquisitionPending,customizationCatalog);RefreshProgressActions();
            }catch(System.ArgumentException){clearReturnError="装備の候補を確認できません。保存を保持しています";if(initialHub||outsideDungeonSelection)ShowDungeonSelection();else ShowClearReturn();}
        }
        private void ClaimCustomizationAcquisition(string requestId)
        {
            if(!CustomizationUiLive||!CustomizationAcquisitionOpen||!customizationAcquisitionView.CanInteract||customizationAcquisitionPending)return;
            if(!clearReturnSession.TryClaimCustomizationAcquisition(customizationCatalog,customizationAcquisitionContext,requestId)){
                customizationAcquisitionPending=clearReturnSession.HasPendingSave;customizationAcquisitionView.Failed(customizationAcquisitionPending);return;
            }
            customizationAcquisitionView.Saved(clearReturnSession.FindCustomizationAcquisition(customizationAcquisitionContext),clearReturnSession.CustomizationSnapshot);
        }
        private void RetryCustomizationAcquisition()
        {
            if(!CustomizationUiLive||!CustomizationAcquisitionOpen||!customizationAcquisitionView.CanInteract||!customizationAcquisitionPending)return;
            if(!clearReturnSession.Retry()){customizationAcquisitionView.Failed(true);return;}
            customizationAcquisitionPending=false;customizationAcquisitionView.Saved(clearReturnSession.FindCustomizationAcquisition(customizationAcquisitionContext),clearReturnSession.CustomizationSnapshot);
        }
        private void CloseCustomizationAcquisitions()
        {
            if(!CustomizationUiLive||!CustomizationAcquisitionOpen||!customizationAcquisitionView.CanInteract||customizationAcquisitionPending)return;
            customizationAcquisitionView.Close();if(initialHub||outsideDungeonSelection)ShowDungeonSelection();else ShowClearReturn();
        }
        private IEvaluationRewardProvider evaluationRewardProvider;
        public void ConfigureEvaluationRewards(IEvaluationRewardProvider provider)
        {
            if(manager!=null)throw new System.InvalidOperationException("評価報酬定義は起動前に登録してください");
            evaluationRewardProvider=provider??throw new System.ArgumentNullException(nameof(provider));
        }
        private Olca.Core.Logic.Customization.CustomizationAbilityCatalog customizationAbilityCatalog;
        public void ConfigureCustomizationAbilities(Olca.Core.Logic.Customization.CustomizationAbilityCatalog definitions)
        {
            if(manager!=null||clearReturnSession!=null)throw new System.InvalidOperationException("Controllerキドウマエにノウリョクをトウロクしてください");
            customizationAbilityCatalog=definitions??throw new System.ArgumentNullException(nameof(definitions));
        }
        private void ApplyDepartureCustomization(PlayerCharacter player)
        {
            if(customizationAbilityCatalog==null)return;
            var state=clearReturnSession.CustomizationSnapshot;
            // 任意の試用セットを未装備なら、従来の能力未設定checkpointを変えない。
            if(useTrialCustomizationDefaults&&customizationAbilityCatalog.DefinitionId==Olca.Application.Management.TrialCustomizationDefinitions.AbilityId&&state.EquippedAccessoryIds.Length==0&&state.Placements.Length==0)return;
            if(!TryGetCustomizationSources(out var sources,out var error))throw new System.ArgumentException(error);
            player.SetDepartureAbilities(customizationAbilityCatalog.Resolve(sources));
        }
        private bool useTrialCustomizationDefaults,trialCustomizationRegistered;
        public void ConfigureTrialCustomizationDefaults()
        {
            if(manager!=null||clearReturnSession!=null)throw new System.InvalidOperationException("試用データは起動前に指定してください");
            useTrialCustomizationDefaults=true;
        }
        private void RegisterTrialCustomizationDefaults()
        {
            if(!useTrialCustomizationDefaults||clearReturnSession?.Ready!=true||customizationCatalog!=null||customizationAbilityCatalog!=null||customizationAcquisitionProvider!=null||
                !Olca.Application.Management.TrialCustomizationDefinitions.CanRegister(clearReturnSession.CustomizationSnapshot))return;
            customizationCatalog=Olca.Application.Management.TrialCustomizationDefinitions.CatalogFor(clearReturnSession.CustomizationSnapshot);
            customizationAbilityCatalog=Olca.Application.Management.TrialCustomizationDefinitions.AbilitiesFor(clearReturnSession.CustomizationSnapshot);
            customizationAcquisitionProvider=Olca.Application.Management.TrialCustomizationDefinitions.ProviderFor(clearReturnSession.CustomizationSnapshot);trialCustomizationRegistered=true;
        }
        // 新規開始の保存成功後だけ、自動登録した試用定義を新しい盤面へ切り替える。
        private void RefreshTrialCustomizationAfterNewGame(){
            if(!trialCustomizationRegistered||!Olca.Application.Management.TrialCustomizationDefinitions.CanRegister(clearReturnSession.CustomizationSnapshot))return;
            var next=Olca.Application.Management.TrialCustomizationDefinitions.CatalogFor(clearReturnSession.CustomizationSnapshot);if(customizationCatalog?.BoardId==next.BoardId)return;
            customizationViews?.CloseCurrent();customizationAcquisitionView?.Close();customizationAcquisitionPending=false;customizationAcquisitionContext=null;
            customizationUnlockView?.Close();customizationUnlockWasOpen=false;customizationEditorView?.Close();customizationDraft=null;customizationSavePending=false;
            outsideEquipmentEpoch++;outsideEquipmentView?.Close();outsideEquipmentDraft=null;outsideEquipmentCandidate=null;outsideEquipmentHost=null;outsideEquipmentActor=null;outsideEquipmentPending=outsideEquipmentInterrupted=false;
            customizationCatalog=next;customizationAbilityCatalog=Olca.Application.Management.TrialCustomizationDefinitions.AbilitiesFor(clearReturnSession.CustomizationSnapshot);customizationAcquisitionProvider=Olca.Application.Management.TrialCustomizationDefinitions.ProviderFor(clearReturnSession.CustomizationSnapshot);
        }
        private Olca.Core.Logic.Customization.CustomizationCatalog customizationCatalog;
        public void ConfigureCustomizationCatalog(Olca.Core.Logic.Customization.CustomizationCatalog catalog)
        {
            if (manager != null || clearReturnSession != null) throw new System.InvalidOperationException("起動後は装備定義を変更できません");
            customizationCatalog = catalog ?? throw new System.ArgumentNullException(nameof(catalog));
        }
        public Olca.Core.Logic.Customization.CustomizationProgress CustomizationState => clearReturnSession?.Ready == true ? clearReturnSession.CustomizationSnapshot : null;
        public bool TryGrantCustomization(Olca.Core.Logic.Customization.CustomizationGrant grant, out string error)
        {
            error = null;
            if (clearReturnSession == null || customizationCatalog == null) { error = "装備定義と進行保存の初期化が必要です"; return false; }
            bool result = clearReturnSession.TryGrantCustomization(customizationCatalog, grant); if (!result) error = clearReturnSession.Error; return result;
        }
        public bool TryApplyCustomizationUnlock(string itemId, out string error)
        {
            error = null;
            if (clearReturnSession == null || customizationCatalog == null) { error = "装備定義と進行保存の初期化が必要です"; return false; }
            bool result = clearReturnSession.TryApplyCustomizationUnlock(customizationCatalog, itemId); if (!result) error = clearReturnSession.Error; return result;
        }
        public bool TryGetCustomizationLayout(out Olca.Core.Logic.Customization.PartsLayout layout, out string error)
        {
            layout = null; error = null;
            if (clearReturnSession == null || customizationCatalog == null) { error = "装備定義と進行保存の初期化が必要です"; return false; }
            return clearReturnSession.TryGetCustomizationLayout(customizationCatalog, out layout, out error);
        }
        public bool TrySetCustomizationLoadout(IEnumerable<string> accessories, IEnumerable<Olca.Core.Logic.Customization.PartPlacement> placements, out string error)
        {
            error = null;
            if (clearReturnSession == null || customizationCatalog == null) { error = "装備定義と進行保存の初期化が必要です"; return false; }
            bool result = clearReturnSession.TrySetCustomizationLoadout(customizationCatalog, accessories, placements); if (!result) error = clearReturnSession.Error; return result;
        }

        private IEnemyAIProvider enemyAIProvider;
        /// <summary>起動前に登録し、通常出撃/再戦/階層/保存復帰の全Managerへ同じ定義元を渡す。</summary>
        public void ConfigureEnemyAIProvider(IEnemyAIProvider provider)
        {
            if(manager!=null)throw new System.InvalidOperationException("起動後は敵定義元を変更できません");
            enemyAIProvider=provider;
        }
        // 標準Rootだけへ試用近接を登録する。明示AI/マップ/編成/floorは外部の設定を維持する。
        private void ConfigureDefaultTrialEnemyAI()
        {
            if(enemyAIProvider==null&&dungeonChoices==null&&configuredDungeon==null&&floorDefinitions==null&&configuredDepartureDeck==null)
                enemyAIProvider=new Olca.Application.Management.TrialTelegraphFallbackEnemyAI(Olca.Application.Management.DungeonCoreFactory.CreateTrialCardEnemyAI());
        }

        private int? simulationSeed;
        public void ConfigureSimulationSeed(int seed)
        {
            if (manager != null) throw new System.InvalidOperationException("起動後はseedを変更できません");
            simulationSeed = seed;
        }
        public void ConfigureDungeon(DungeonConfig config)
        {
            if (manager != null) throw new System.InvalidOperationException("起動後はマップを変更できません");
            configuredDungeon = config ?? throw new System.ArgumentNullException(nameof(config));
        }
        private GameObject checkpointOverlay;
        private Olca.Presentation.Management.ViewManager checkpointViews;
        private Olca.Presentation.Management.CheckpointPromptView managedCheckpointView;
        private const string ManagedCheckpointScreen="checkpoint-prompt";
        private void RegisterCheckpointView()
        {
            checkpointViews=gameSystem?.Views.GetLayer("checkpoint");
            hostPanels.Register(ManagedCheckpointScreen,"checkpoint",()=>{
                checkpointOverlay=panelFactory.Checkpoint(out checkpointMessage,out continueCheckpointButton,out retryCheckpointButton);var binding=hostPanels;
                continueCheckpointButton.onClick.AddListener(()=>{if(this!=null&&binding.IsAlive)ContinueCheckpointFromUi();});
                retryCheckpointButton.onClick.AddListener(()=>{if(this==null||!binding.IsAlive)return;RetryMemoryCheckpoint();ShowCheckpointStatus();});
                if(gameSystem!=null){managedCheckpointView=checkpointOverlay.AddComponent<Olca.Presentation.Management.CheckpointPromptView>();managedCheckpointView.Initialize(()=>!progressDialogOpen&&isActiveAndEnabled);}return checkpointOverlay;
            },(panel,context)=>{if(!isActiveAndEnabled)throw new System.OperationCanceledException();managedCheckpointView.Show(context);},panel=>{if(panel!=null)panel.GetComponent<Olca.Presentation.Management.CheckpointPromptView>().Hide();});
        }
        private void SetCheckpointPanelVisible(bool visible)
        {
            if(!visible){if(checkpointViews!=null)checkpointViews.CloseCurrent();else if(checkpointOverlay!=null)checkpointOverlay.SetActive(false);return;}
            if(!isActiveAndEnabled||managedCheckpointView?.Context?.IsCurrent==true)return;
            if(checkpointViews==null){hostPanels.Show(ManagedCheckpointScreen).SetActive(true);return;}
            ShowManagedCheckpointAsync().Forget();
        }
        private async UniTaskVoid ShowManagedCheckpointAsync()
        {
            var result=await checkpointViews.ShowAsync(ManagedCheckpointScreen);
            if(!result.Succeeded&&!result.Cancelled)logger?.LogWarning(result.Error);
        }
        private string checkpointStatusOverride;
        private Text checkpointMessage;
        private Button continueCheckpointButton, retryCheckpointButton;
        public string CheckpointDirectory => string.IsNullOrEmpty(checkpointDirectoryOverride)
            ? System.IO.Path.Combine(UnityEngine.Application.persistentDataPath, "Olca", "checkpoints") : checkpointDirectoryOverride;

        // 起動前に独立した検証先を注入できる。稼働中の保存先変更は禁止。
        public void ConfigureCheckpointDirectory(string directory)
        {
            if (manager != null) throw new System.InvalidOperationException("起動後は保存先を変更できません");
            checkpointDirectoryOverride = System.IO.Path.GetFullPath(directory);
        }
        private void ShowCheckpointStatus(string message = null)
        {
            checkpointStatusOverride=message;
            bool blocked = manager != null && manager.Dungeon.IsCheckpointBlocked;
            SetCheckpointPanelVisible(blocked || awaitingCheckpointChoice);
            // 非表示hostでは必要時生成を保留し、OnEnableで内容ごと反映する。
            if((!blocked&&!awaitingCheckpointChoice)||checkpointOverlay==null)return;
            retryCheckpointButton.gameObject.SetActive(blocked);
            continueCheckpointButton.gameObject.SetActive(!blocked);
            checkpointMessage.text = message ?? (blocked
                ? "保存できないため進行を停止しています。\n保存済みデータは保持しています。\n原因を解消して同じ内容の保存を再試行してください。\n" + manager.Dungeon.CheckpointError
                : "保存されたチェックポイントがあります。\n続きから再開します。\n対応外の形式・データは上書きせず停止します。");
        }
        private void ContinueCheckpointFromUi()
        {
            if (!TryRestoreMemoryCheckpoint(out var error))
            {
                awaitingCheckpointChoice = true;
                ShowCheckpointStatus("再開できないため進行を停止しています。\n保存データと現在の状態は保持しています。\n" + error);
            }
        }

        private Olca.Presentation.Management.ViewManager dialogueViews;
        private DialogueSession dialogue;private DialogueView dialogueView;private System.Action<DialogueEndReason> dialogueFinished;private bool finishingDialogue;
        private readonly UnityLogicalLoop dialogueLoop=new UnityLogicalLoop(observeEditor:true);
        private DialogueTextSettingsStore dialogueSettings;private DialogueTextSpeed dialogueSpeed=DialogueTextSpeed.Normal;private string dialogueSettingsError;
        public DialogueSession CurrentDialogue=>dialogue;private bool DialogueOpen=>dialogue!=null;
        public bool TryStartDialogue(DialogueScript script,System.Action<DialogueEndReason> finished=null)
        {
            if(script==null||DialogueOpen||finishingDialogue||manager==null||IsUserPaused||clearReturnVisible||awaitingCheckpointChoice||manager.IsSuspended||manager.Dungeon.IsCheckpointBlocked||manager.Dungeon.ActiveVisit!=null||
                (manager.CurrentPhase!=GamePhase.Dungeon&&manager.CurrentPhase!=GamePhase.Battle)||manager.CurrentPhase==GamePhase.Battle&&!battleFieldReady)return false;
            logicalLoop.Observe(false);logicalLoop.ReleaseInput();ResetTouchInput();dialogue=new DialogueSession(script,dialogueSpeed);dialogueFinished=finished;dialogueLoop.StartNewTimeline();GameplayPause.SetPaused(true);inputProvider.QueueSnapshot();
            if(dialogueViews==null){hostPanels.Show("dialogue");dialogueView.Bind(dialogue);}
            else {var opened=dialogueViews.ShowAsync("dialogue");if(opened.IsCompleted&&!opened.Result.Succeeded){dialogueFinished=null;FinishDialogue(interrupt:true);return false;}}
            return true;
        }
        private void FinishDialogue(bool interrupt=false)
        {
            if(dialogue==null)return;var current=dialogue;if(interrupt)current.Interrupt();if(current.IsOpen)return;
            dialogue=null;if(dialogueViews!=null)dialogueViews.CloseCurrent();else if(dialogueView!=null)dialogueView.Bind(null);var callback=dialogueFinished;dialogueFinished=null;logicalLoop.Observe(false);ResetTouchInput();GameplayPause.SetPaused(IsUserPaused||outsideWheelPaused);inputProvider?.QueueSnapshot();
            finishingDialogue=true;try{callback?.Invoke(current.EndReason);}finally{finishingDialogue=false;}
        }
        private void UpdateDialogue()
        {
            if(DialogueOpen&&dialogueViews!=null&&dialogueViews.CurrentKey!="dialogue"){FinishDialogue(interrupt:true);return;}
            bool active=DialogueOpen&&!IsUserPaused&&!dialogue.BacklogOpen&&!dialogue.SkipConfirmationOpen;
            dialogueLoop.PumpTimestamped(active,null,(frame,ms,input)=>dialogue?.AdvanceFrame(),()=>DialogueOpen&&dialogue.IsOpen&&!IsUserPaused&&!dialogue.BacklogOpen&&!dialogue.SkipConfirmationOpen);
            if(!DialogueOpen)return;if(!dialogue.IsOpen){FinishDialogue();return;}
            if(dialogueView!=null){if(dialogueViews!=null)dialogueView.SetPresentationPaused(IsUserPaused);else dialogueView.gameObject.SetActive(!IsUserPaused);if(!IsUserPaused){dialogueView.Refresh();dialogueView.transform.SetAsLastSibling();}}
        }
        public bool IsUserPaused => manager != null && manager.IsUserPaused;
        [SerializeField, HideInInspector] private bool validationStorageRequired;
        public void RequireValidationStorageGuard()
        {
            if (inputProvider != null) throw new System.InvalidOperationException("起動後は検証ガードを変更できません");
            if (ValidationStorageGuard.FromEditorProject() == null) throw new System.IO.IOException("検証専用の保存先設定が必須です");
            validationStorageRequired = true;
        }
        private string gameplaySettingsDirectoryOverride;
        private KeyboardBindingFileStore keyboardSettings;
        private GamepadBindingFileStore gamepadSettings;
        public Olca.Core.Domain.InputBindingProfile GameplayGamepadProfile=>inputProvider?.GamepadProfile;
        public string GameplayGamepadSettingsError {get;private set;}
        public bool TryApplyGameplayGamepadProfile(Olca.Core.Domain.InputBindingProfile profile,out string error)
        {
            error=null;if(!IsUserPaused||inputProvider==null){error="ユーザーポーズ中のみ適用できます";return false;}
            if(!UnityInputProvider.ValidateGamepadProfile(profile,out error))return false;
            if(gamepadSettings==null||!gamepadSettings.TrySave(profile,out error)){GameplayGamepadSettingsError=error;return false;}
            if(!inputProvider.TryApplyGamepadProfile(profile,out error))return false;
            GameplayGamepadSettingsError=null;ResetTouchInput();return true;
        }
        private TransformationPresentationFileStore transformationSettings;
        private bool shortTransformationPresentation;
        private string transformationSettingsError;
        private AudioVolumeFileStore audioSettingsStore;
        private AudioVolumeSettings audioVolumes=new AudioVolumeSettings();
        private GameplayAudioRouter gameplayAudio;
        private CombatFeedbackAudio combatFeedbackAudio;
        private GameplayAudioSettingsView audioSettingsView;
        public AudioVolumeSettings GameplayAudioVolumes=>audioVolumes;
        public GameplayAudioRouter GameplayAudio=>gameplayAudio;
        public string GameplayAudioSettingsError { get; private set; }
        [SerializeField] private AudioClip dungeonBgm,battleBgm,uiEffect;
        private bool AudioSettingsOpen=>audioSettingsView!=null&&audioSettingsView.gameObject.activeSelf;
        public bool TryApplyGameplayAudioVolumes(AudioVolumeSettings value,out string error)
        {
            error=null;if(!IsUserPaused){error="ポーズ中のみ音量設定を適用できます";return false;}
            if(audioSettingsStore==null||!audioSettingsStore.TrySave(value,out error)){GameplayAudioSettingsError=error;return false;}
            audioVolumes=value;gameplayAudio.Apply(value);GameplayAudioSettingsError=null;return true;
        }
        private void OpenAudioSettings(){if(!IsUserPaused||progressDialogOpen)return;if(gameSystem!=null){OpenManagedSettingsAsync(ManagedAudioScreen).Forget();return;}hostPanels.Show(ManagedAudioScreen);keyboardSettingsView?.DiscardAndClose();gamepadSettingsView?.DiscardAndClose();SetPausePanelVisible(false);audioSettingsView.Open(audioVolumes,GameplayAudioSettingsError);}
        private void CloseAudioSettings(){audioSettingsView.DiscardAndClose();SetPausePanelVisible(IsUserPaused);if(IsUserPaused)pauseOverlay.transform.SetAsLastSibling();}

        public string GameplayKeyboardSettingsError { get; private set; }
        public void ConfigureGameplaySettingsDirectory(string directory)
        {
            if (inputProvider != null) throw new System.InvalidOperationException("起動後は設定保存先を変更できません");
            gameplaySettingsDirectoryOverride = System.IO.Path.GetFullPath(directory);
        }
        public Olca.Core.Domain.InputBindingProfile GameplayKeyboardProfile => inputProvider?.KeyboardProfile;
        public bool TryApplyGameplayKeyboardProfile(Olca.Core.Domain.InputBindingProfile profile, out string error)
        {
            error = null;
            if (!IsUserPaused || inputProvider == null) { error = "ユーザーポーズ中のみ適用できます"; return false; }
            if (!UnityInputProvider.ValidateKeyboardProfile(profile, out error)) return false;
            if (keyboardSettings == null || !keyboardSettings.TrySave(profile, out error)) { GameplayKeyboardSettingsError = error; return false; }
            if (!inputProvider.TryApplyKeyboardProfile(profile, out error)) return false;
            GameplayKeyboardSettingsError = null;
            gameFieldView?.RefreshGameplayInstructions(inputProvider.KeyboardProfile, manager.CurrentPhase);
            // 論理時計は継続し、旧割当の入力だけを捨てる。再開時は既存の全キー解放待ちを通る。
            ResetTouchInput();
            return true;
        }

        /// <summary>Editor／Development Build専用。MCP等の開発入口から呼び、通常設定へ保存しない。</summary>
        public bool TryExecuteDebugGameSpeedCommand(string command, out string error)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            int percent;
            switch(command) {
                case "game-speed 0.5": percent=50;break;
                case "game-speed 1": case "game-speed reset":percent=100;break;
                case "game-speed 2":percent=200;break;
                default:error="game-speed 0.5 | 1 | 2 | reset のみ使用できます";return false;
            }
            // 変更要求時点までを旧速度で確定。停止中の壁時計時間を回収しない。
            logicalLoop.Observe(manager!=null && !DialogueOpen && manager.Dungeon.ActiveVisit==null && !clearReturnVisible &&
                !IsUserPaused && !awaitingCheckpointChoice && !manager.Dungeon.IsCheckpointBlocked && Time.timeScale>0);
            logicalLoop.Clock.TrySetDebugSpeedPercent(percent);
            error=null;return true;
#else
            error="開発ビルド専用コマンドです";return false;
#endif
        }
        public int DebugGameSpeedPercent => logicalLoop.Clock.DebugSpeedPercent;

        private DungeonBattleManager automaticPauseOwner;
        private void OnGamepadDisconnected()
        {
            CancelOutsideDirectionResume();
#if UNITY_STANDALONE || UNITY_EDITOR
            RequestAutomaticPause();
#endif
        }
        private void RequestAutomaticPause()
        {
            if(this==null)return;
            if(pairSession445!=null||pairOpening445){pairPaused445=true;pairBinding445?.ResetInputForFocus(applicationFocused&&!applicationInactive);return;}
            if (manager == null) return;
            // 勝敗演出中はメニューを開かず、同じ攻略の演出完了後へ要求を引き継ぐ。
            if (manager.IsBattleEndPresentationPending) { automaticPauseOwner = manager; return; }
            SetUserPaused(true);
        }

        private readonly ExplorationResumeCountdown explorationResume = new ExplorationResumeCountdown();
        private readonly UnityLogicalLoop explorationResumeLoop = new UnityLogicalLoop(observeEditor: true);
        private DungeonBattleManager explorationResumeOwner;
        private Text explorationResumeLabel;
        public bool IsExplorationResumeCounting => explorationResume.IsRunning;
        public int ExplorationResumeRemainingFrames => explorationResume.RemainingFrames;
        private bool CanCountExplorationResume => manager != null && ReferenceEquals(manager, explorationResumeOwner) &&
            manager.CurrentPhase == GamePhase.Dungeon && manager.IsUserPaused && !manager.IsSuspended &&
            !DialogueOpen && manager.Dungeon.ActiveVisit == null && !clearReturnVisible && !awaitingCheckpointChoice &&
            !manager.Dungeon.IsCheckpointBlocked && !applicationInactive;
        private void CancelExplorationResume()
        {
            explorationResume.Cancel(); explorationResumeOwner = null; explorationResumeLoop.Observe(false);
            if (explorationResumeLabel != null) explorationResumeLabel.gameObject.SetActive(false);
        }
        private void UpdateExplorationResume()
        {
            if (!explorationResume.IsRunning) { explorationResumeLoop.Observe(false); return; }
            if (!CanCountExplorationResume)
            {
                CancelExplorationResume();
                if (pauseOverlay != null) SetPausePanelVisible(IsUserPaused);
                return;
            }
            explorationResumeLoop.PumpTimestamped(true, null, (frame, ms, input) => AdvanceExplorationResumeFrame(),
                () => explorationResume.IsRunning && CanCountExplorationResume);
            if (explorationResumeLabel != null && explorationResume.IsRunning)
                explorationResumeLabel.text = explorationResume.DisplayCount.ToString();
        }
        private void AdvanceExplorationResumeFrame()
        {
            if (!CanCountExplorationResume) { CancelExplorationResume(); return; }
            if (explorationResume.AdvanceFrame()) { CancelExplorationResume(); ApplyUserPauseImmediate(false); }
        }

        private bool outsideManualPause;
        private void RequestOutsidePause(){if(IsUserPaused)return;SetUserPaused(true);outsideManualPause=IsUserPaused&&outsideExploration?.IsOpen==true;}
        private void ResumeFromPauseUi(){bool direction=outsideManualPause&&outsideExploration?.IsOpen==true&&!DialogueOpen&&!outsideWheelPaused;outsideManualPause=false;SetUserPaused(false);if(direction&&!IsUserPaused)outsideExploration?.ResumeDirectionAfterExplicitPause();}
        private void CancelOutsideDirectionResume(){outsideManualPause=false;outsideExploration?.CancelDirectionResume();}
        public void SetUserPaused(bool paused)
        {
            if(paused)CancelOutsideDirectionResume();
            if(paused)AbortOutsideWheel();
            bool cancelledCountdown = paused && explorationResume.IsRunning;
            if (paused) CancelExplorationResume();
            else if (explorationResume.IsRunning) return;
            if (!paused && manager != null && manager.IsUserPaused && manager.CurrentPhase == GamePhase.Dungeon &&
                !DialogueOpen && manager.Dungeon.ActiveVisit == null && !clearReturnVisible && !manager.IsSuspended &&
                !awaitingCheckpointChoice && !manager.Dungeon.IsCheckpointBlocked)
            {
                explorationResumeOwner = manager;
                if (CanCountExplorationResume)
                {
                    if(explorationResumeLabel==null)explorationResumeLabel=panelFactory.Countdown();
                    explorationResume.Begin(); explorationResumeLoop.StartNewTimeline();
                    if (keyboardSettingsView != null) keyboardSettingsView.DiscardAndClose();
                    if (audioSettingsView != null) audioSettingsView.DiscardAndClose();
                    if (gamepadSettingsView != null) gamepadSettingsView.DiscardAndClose();
                    logicalLoop.Observe(false); logicalLoop.ReleaseInput(); ResetTouchInput(preserveCharge: true);
                    systemMenu?.Suspend(); systemMenuRoot = null;
                    if (pauseOverlay != null) SetPausePanelVisible(false);
                    if (explorationResumeLabel != null) { explorationResumeLabel.text = "3"; explorationResumeLabel.gameObject.SetActive(true); }
                }
                else explorationResumeOwner = null;
                return;
            }
            ApplyUserPauseImmediate(paused);
            if (cancelledCountdown && IsUserPaused && pauseOverlay != null) SetPausePanelVisible(true);
        }

        private void ApplyUserPauseImmediate(bool paused)
        {
            if(!paused&&outsideShopActive)AbortOutsideShop();
            if(!paused){AbortOutsideFastTravel();AbortOutsideObjectives();}
            if(paused)StopGamepadVibration();
            if (manager == null || manager.IsUserPaused == paused || (paused&&manager.IsBattleEndPresentationPending)) return;
            systemMenu?.Suspend();systemMenuRoot=null;if(paused)pauseFocus="ResumeButton";
            logicalLoop.Observe(!DialogueOpen && !manager.IsUserPaused && !awaitingCheckpointChoice && !manager.Dungeon.IsCheckpointBlocked && Time.timeScale > 0);
            ResetTouchInput(preserveCharge: true);
            manager.SetUserPaused(paused);
            if(paused&&customScreenView!=null)customScreenView.CloseDetailsForSystemPause();
            if(dialogue!=null)dialogue.IsPaused=paused;
            if(dialogueViews!=null&&dialogueView!=null&&DialogueOpen)dialogueView.SetPresentationPaused(paused);
            dialogueLoop.Observe(false);
            gameplayAudio?.SetPaused(paused||outsideWheelPaused||!isActiveAndEnabled);
            GameplayPause.SetPaused(paused||DialogueOpen||outsideWheelPaused);
            if (paused) { timeScaleBeforePause = Time.timeScale; Time.timeScale = 0f; }
            else { Time.timeScale = timeScaleBeforePause;outsideItemRegistrationView?.Hide(); if (keyboardSettingsView != null) keyboardSettingsView.DiscardAndClose();if(audioSettingsView!=null)audioSettingsView.DiscardAndClose();if(gamepadSettingsView!=null)gamepadSettingsView.DiscardAndClose(); }
            // Unityでは破棄済み参照もCLR上は非nullになるため、生存判定を通す。
            SetPausePanelVisible(paused); if (paused&&pauseOverlay!=null) pauseOverlay.transform.SetAsLastSibling();
            inputProvider?.QueueSnapshot();
        }

        private const string ManagedOutsideEquipment="outside-equipment";
        private CustomizationLoadoutView outsideEquipmentView;
        private Olca.Core.Logic.Customization.CustomizationEditDraft outsideEquipmentDraft;
        private Olca.Core.Logic.Customization.ResolvedCustomizationAbilities outsideEquipmentCandidate;
        private Olca.Application.Management.GameSystem.Session outsideEquipmentHost;
        private PlayerCharacter outsideEquipmentActor;
        private bool outsideEquipmentPending,outsideEquipmentInterrupted;
        private long outsideEquipmentEpoch;
        private bool OutsideEquipmentTargetCurrent=>this!=null&&gameSystem!=null&&ReferenceEquals(gameSystemSession,outsideEquipmentHost)&&
            ReferenceEquals(gameSystem.OutsideExploration.Player,outsideEquipmentActor)&&gameSystem.OutsideExploration.CanReplaceEquipment;
        // 保存失敗でHub可否が変わっても、同じ編集画面の再試行は生存させる。
        private bool OutsideEquipmentOwnerLive=>OutsideEquipmentTargetCurrent&&CustomizationUiLive&&IsUserPaused&&outsideExploration?.IsOpen==true;
        private bool OutsideEquipmentUiLive=>OutsideEquipmentOwnerLive&&outsideEquipmentDraft!=null&&outsideEquipmentView?.CanInteract==true;
        private void ApplySavedOutsideEquipment()
        {
            if(customizationCatalog==null||customizationAbilityCatalog==null||gameSystem?.OutsideExploration.Player==null)return;
            var state=clearReturnSession.CustomizationSnapshot;
            if(state.EquippedAccessoryIds.Length==0&&state.Placements.Length==0&&gameSystem.OutsideExploration.Player.DepartureAbilities==null)return;
            var value=customizationAbilityCatalog.Resolve(new Olca.Core.Logic.Customization.CustomizationLoadoutSources(customizationCatalog,state));
            if(!gameSystem.OutsideExploration.TryApplyEquipment(value))throw new System.ArgumentException("外界の装備能力を反映できません");
        }
        private void OpenOutsideEquipment()
        {
            if(!CustomizationUiLive||!IsUserPaused||!OutsideHubEligible||outsideExploration?.IsOpen!=true||gameSystem==null||gameSystem.Views.CurrentKey!=null||gameSystem.Dialogs.ActiveCount!=0||
                customizationCatalog==null||customizationAbilityCatalog==null||!gameSystem.OutsideExploration.CanReplaceEquipment)return;
            try{outsideEquipmentDraft=new Olca.Core.Logic.Customization.CustomizationEditDraft(customizationCatalog,clearReturnSession.CustomizationSnapshot,clearReturnSession.Snapshot.Revision);}
            catch(System.ArgumentException){return;}
            outsideEquipmentEpoch++;outsideEquipmentHost=gameSystemSession;outsideEquipmentActor=gameSystem.OutsideExploration.Player;outsideEquipmentPending=false;outsideEquipmentCandidate=null;outsideEquipmentInterrupted=false;
            ShowOutsideEquipmentAsync().Forget();
        }
        private async UniTaskVoid ShowOutsideEquipmentAsync()
        {
            var host=gameSystemSession;var draft=outsideEquipmentDraft;var result=await gameSystem.Views.ShowAsync(ManagedOutsideEquipment);
            if(this!=null&&ReferenceEquals(host,gameSystemSession)&&ReferenceEquals(draft,outsideEquipmentDraft)&&!result.Succeeded&&!result.Cancelled){logger?.LogWarning(result.Error);outsideEquipmentDraft=null;SetPausePanelVisible(IsUserPaused);}
        }
        private void SaveOutsideEquipment()
        {
            if(!OutsideEquipmentUiLive||outsideEquipmentPending)return;
            if(clearReturnSession.Snapshot.Revision!=outsideEquipmentDraft.Revision){outsideEquipmentView.SaveFailed(false);return;}
            try{
                var state=clearReturnSession.CustomizationSnapshot;state.EquippedAccessoryIds=outsideEquipmentDraft.Accessories.ToArray();state.Placements=outsideEquipmentDraft.Placements.Select(v=>new Olca.Core.Logic.Customization.SavedPartPlacement{InstanceId=v.InstanceId,PartId=v.PartId,X=v.Anchor.X,Y=v.Anchor.Y,Rotation=v.Rotation}).ToArray();
                outsideEquipmentCandidate=customizationAbilityCatalog.Resolve(new Olca.Core.Logic.Customization.CustomizationLoadoutSources(customizationCatalog,state));
            }catch(System.ArgumentException){outsideEquipmentView.SaveFailed(false);return;}
            long epoch=outsideEquipmentEpoch;
            if(!clearReturnSession.TrySetCustomizationLoadout(customizationCatalog,outsideEquipmentDraft.Accessories,outsideEquipmentDraft.Placements)){
                if(epoch==outsideEquipmentEpoch&&OutsideEquipmentUiLive){outsideEquipmentPending=clearReturnSession.HasPendingSave;outsideEquipmentView.SaveFailed(outsideEquipmentPending);}return;
            }
            if(epoch==outsideEquipmentEpoch)FinishOutsideEquipmentSave();
        }
        private void RetryOutsideEquipment()
        {
            if(!OutsideEquipmentUiLive||!outsideEquipmentPending)return;
            long epoch=outsideEquipmentEpoch;
            if(!clearReturnSession.Retry()){if(epoch==outsideEquipmentEpoch&&OutsideEquipmentUiLive)outsideEquipmentView.SaveFailed(true);return;}
            if(epoch==outsideEquipmentEpoch){outsideEquipmentPending=false;FinishOutsideEquipmentSave();}
        }
        private void FinishOutsideEquipmentSave()
        {
            if(OutsideEquipmentTargetCurrent)gameSystem.OutsideExploration.TryApplyEquipment(outsideEquipmentCandidate);
            if(OutsideEquipmentUiLive)CloseOutsideEquipment();
            else{outsideEquipmentEpoch++;outsideEquipmentDraft=null;outsideEquipmentCandidate=null;outsideEquipmentHost=null;outsideEquipmentActor=null;outsideEquipmentInterrupted=false;}
        }
        private void CloseOutsideEquipment()
        {
            if(!OutsideEquipmentUiLive||outsideEquipmentPending)return;
            outsideEquipmentEpoch++;outsideEquipmentDraft=null;outsideEquipmentCandidate=null;outsideEquipmentHost=null;outsideEquipmentActor=null;outsideEquipmentInterrupted=false;
            gameSystem.Views.CloseCurrent();pauseFocus="OutsideEquipmentButton";systemMenu?.Suspend();systemMenuRoot=null;
            SetPausePanelVisible(IsUserPaused);
        }
        private void RegisterOutsideEquipment()
        {
            if(gameSystem==null)return;
            gameSystem.Views.Register(this,ManagedOutsideEquipment,
                ct=>{ct.ThrowIfCancellationRequested();return System.Threading.Tasks.Task.FromResult(panelFactory.Component<CustomizationLoadoutView>("OutsideCustomizationLoadoutView",view=>{
                    outsideEquipmentView=view;view.Initialize(panelFactory.Font,SaveOutsideEquipment,CloseOutsideEquipment,RetryOutsideEquipment);
                    view.ConfigureManagement(()=>ShowOutsideEquipmentAsync().Forget(),()=>gameSystem.Views.CloseCurrent());
                }).gameObject);},
                (panel,context)=>{
                    if(!OutsideEquipmentOwnerLive||outsideEquipmentDraft==null)throw new System.OperationCanceledException();
                    SetPausePanelVisible(false);var view=panel.GetComponent<CustomizationLoadoutView>();view.ShowManaged(context);
                    view.OpenForContext(outsideEquipmentDraft,"探索 / 保存後に反映 / 火耐性 "+outsideEquipmentActor.Resistances.Fire+"%・毒時間耐性 "+outsideEquipmentActor.StatusResistances.Poison+"% / フロート "+(outsideEquipmentActor.TerrainState.IsFloating?"ON":"OFF"));
                    if(outsideEquipmentPending)view.SaveFailed(true);
                },panel=>{if(panel!=null)panel.GetComponent<CustomizationLoadoutView>().HideManaged();});
        }

        private const string ManagedOutsideFastTravel="outside-fast-travel";
        private Olca.Presentation.Management.OutsideFastTravelView outsideFastTravelView;
        private bool outsideFastTravelActive,outsideFastTravelOpening;private long outsideFastTravelEpoch;private System.Threading.CancellationTokenSource outsideFastTravelCancellation;
        private bool OutsideFastTravelReady=>IsUserPaused&&CustomizationUiLive&&OutsideHubEligible&&!outsideMapTravelBusy&&!outsideRecoveryPending&&outsideExploration?.IsOpen==true&&gameSystem.Dialogs.ActiveCount==0;
        private bool OutsideFastTravelOwnerLive=>outsideFastTravelActive&&CustomizationUiLive&&IsUserPaused&&outsideExploration?.IsOpen==true;
        private void OpenOutsideFastTravel(){if(!OutsideFastTravelReady||outsideFastTravelActive)return;outsideFastTravelActive=outsideFastTravelOpening=true;var cancellation=new System.Threading.CancellationTokenSource();outsideFastTravelCancellation=cancellation;ShowOutsideFastTravelAsync(++outsideFastTravelEpoch,cancellation).Forget();}
        private async UniTaskVoid ShowOutsideFastTravelAsync(long epoch,System.Threading.CancellationTokenSource cancellation)
        {
            var owner=gameSystemSession;try{var result=await gameSystem.Views.ShowAsync(ManagedOutsideFastTravel,cancellation.Token);if(!CustomizationUiLive||epoch!=outsideFastTravelEpoch||!ReferenceEquals(owner,gameSystemSession))return;outsideFastTravelOpening=false;if(!result.Succeeded){outsideFastTravelActive=false;if(!result.Cancelled)logger?.LogWarning(result.Error);SetPausePanelVisible(IsUserPaused);}}
            finally{if(ReferenceEquals(cancellation,outsideFastTravelCancellation)){outsideFastTravelCancellation=null;cancellation.Dispose();}}
        }
        private void AbortOutsideFastTravel(){outsideFastTravelEpoch++;outsideFastTravelActive=outsideFastTravelOpening=false;var pending=outsideFastTravelCancellation;outsideFastTravelCancellation=null;pending?.Cancel();pending?.Dispose();if(gameSystem?.Views.CurrentKey==ManagedOutsideFastTravel)gameSystem.Views.CloseCurrent();}
        private void AcquireOutsideTrialMapItem(string mapId)
        {
            if(!OutsideFastTravelOwnerLive||!OutsideFastTravelReady||outsideFastTravelView==null||gameSystem?.Views.CurrentKey!=ManagedOutsideFastTravel)return;
            outsideFastTravelView.SetBusy(true,null);bool saved=clearReturnSession.TryAcquireTrialOutsideMapItem(mapId,out var error);
            outsideFastTravelView.RefreshMapSnapshot(saved?"マップを ウケトリ・ホゾン / タイオウマップを ゼンイキ カイジ\nイドウサキの カイホウは ジッサイの ホウモンが ヒツヨウ":error??"マップの ホゾンに シッパイ / オシテ サイシコウ");
        }
        private void CloseOutsideFastTravel(){if(!OutsideFastTravelOwnerLive||outsideMapTravelBusy||gameSystem?.Views.CurrentKey!=ManagedOutsideFastTravel)return;AbortOutsideFastTravel();pauseFocus="OutsideFastTravelButton";SetPausePanelVisible(IsUserPaused);}
        private const string ManagedOutsideObjectives="outside-objectives";
        private Olca.Presentation.Management.OutsideObjectivesView outsideObjectivesView;
        private readonly Olca.Core.Logic.Integration.OutsideTrialNavigation outsideNavigation=new Olca.Core.Logic.Integration.OutsideTrialNavigation();
        private object outsideNavigationOwner;private string outsideNavigationGeneration;
        // 永続化の仕様は未決。進行文書に追加せず、このSession・新規開始世代だけで保持する。
        private Olca.Core.Logic.Integration.OutsideTrialNavigation OutsideNavigation {
            get{string generation=clearReturnSession.ProgressGeneration;if(!ReferenceEquals(outsideNavigationOwner,clearReturnSession)||outsideNavigationGeneration!=generation){outsideNavigation.Reset();outsideNavigationOwner=clearReturnSession;outsideNavigationGeneration=generation;}return outsideNavigation;}
        }
        private bool outsideObjectivesActive,outsideObjectivesOpening;private long outsideObjectivesEpoch;private System.Threading.CancellationTokenSource outsideObjectivesCancellation;
        private bool OutsideObjectivesReady=>IsUserPaused&&CustomizationUiLive&&OutsideHubEligible&&!outsideMapTravelBusy&&!outsideRecoveryPending&&outsideExploration?.IsOpen==true&&gameSystem.Dialogs.ActiveCount==0;
        private bool OutsideObjectivesOwnerLive=>outsideObjectivesActive&&CustomizationUiLive&&IsUserPaused&&outsideExploration?.IsOpen==true;
        private System.Collections.Generic.IReadOnlyList<Olca.Core.Logic.Integration.OutsideTrialGoalOverview> BuildOutsideTrialGoals()=>Olca.Core.Logic.Integration.OutsideTrialGoalOverview.Build(clearReturnSession.Snapshot,dungeonChoices?.FirstOrDefault(c=>c.Id=="trial-two-floor-v1")?.Id);
        private void OpenOutsideObjectives(){if(!OutsideObjectivesReady||outsideObjectivesActive)return;outsideObjectivesActive=outsideObjectivesOpening=true;var cancellation=new System.Threading.CancellationTokenSource();outsideObjectivesCancellation=cancellation;ShowOutsideObjectivesAsync(++outsideObjectivesEpoch,cancellation).Forget();}
        private async UniTask ShowOutsideObjectivesAsync(long epoch,System.Threading.CancellationTokenSource cancellation)
        {
            var owner=gameSystemSession;var binding=outsideExploration;try{
                var result=await gameSystem.Views.ShowAsync(ManagedOutsideObjectives,cancellation.Token);
                if(!CustomizationUiLive||epoch!=outsideObjectivesEpoch||!ReferenceEquals(owner,gameSystemSession)||!ReferenceEquals(binding,outsideExploration)||!OutsideObjectivesOwnerLive)return;
                outsideObjectivesOpening=false;if(!result.Succeeded){outsideObjectivesActive=false;if(!result.Cancelled&&(string.IsNullOrEmpty(gameSystem.Views.CurrentKey)||gameSystem.Views.CurrentKey==ManagedOutsideObjectives)){logger?.LogWarning(result.Error);SetPausePanelVisible(true);}}
            }finally{if(ReferenceEquals(cancellation,outsideObjectivesCancellation)){outsideObjectivesCancellation=null;cancellation.Dispose();}}
        }
        private void AbortOutsideObjectives(){outsideObjectivesEpoch++;outsideObjectivesActive=outsideObjectivesOpening=false;var pending=outsideObjectivesCancellation;outsideObjectivesCancellation=null;pending?.Cancel();pending?.Dispose();if(gameSystem?.Views.CurrentKey==ManagedOutsideObjectives)gameSystem.Views.CloseCurrent();}
        private void CloseOutsideObjectives(){if(!OutsideObjectivesOwnerLive||gameSystem?.Views.CurrentKey!=ManagedOutsideObjectives)return;AbortOutsideObjectives();pauseFocus="OutsideObjectivesButton";SetPausePanelVisible(true);}
        private const string ManagedOutsideItems="outside-item-registration";
        private Olca.Presentation.Management.OutsideItemRegistrationView outsideItemRegistrationView;
        private static readonly OutsideItemDisplayDefinition[] outsideItemDefinitions={OutsideItemDisplayDefinition.RecoverySample,OutsideItemDisplayDefinition.PoisonSample,OutsideItemDisplayDefinition.CombinedSample,OutsideItemDisplayDefinition.PercentSample};
        private static readonly OutsideRecoveryItemDefinition[] outsideUseDefinitions={OutsideRecoveryItemDefinition.Provisional,OutsideRecoveryItemDefinition.PoisonProvisional,OutsideRecoveryItemDefinition.CombinedProvisional,OutsideRecoveryItemDefinition.PercentProvisional};
        private static OutsideRecoveryItemDefinition OutsideUseDefinition(string id)=>outsideUseDefinitions.FirstOrDefault(value=>value.Id==id);
        private string ApplyOutsideRecoveryItem(string id){var definition=OutsideUseDefinition(id);if(definition==null)return "使用定義が未登録です";return gameSystem.OutsideExploration.TryUseRecoveryItem(clearReturnSession,definition,memoryCheckpoints?.Definitions,out var error)?definition.Effect==OutsideRecoveryEffect.Poison?"ドクをカイジョしました":definition.Effect==OutsideRecoveryEffect.HpAndPoison?"HP・ドクの カイフクをしました":"HPをカイフクしました":error;}
        private string OutsideItemKeyLabel(int slot)
        {
            string action=Olca.Unity.UnityInputProvider.OutsideItemAction(slot);bool pad=Olca.Unity.InputGuideActivity.Current==Olca.Unity.InputGuideDevice.Gamepad;var profile=pad?inputProvider.GamepadProfile:inputProvider.KeyboardProfile;
            if(!profile.Bindings.TryGetValue((pad?"gamepad":"keyboard","outside",action),out var key)||key==null)return "ミワリアテ";
            return pad?Olca.Unity.UnityInputProvider.GamepadBindingLabel(key):key.StartsWith("Digit",System.StringComparison.Ordinal)?key.Substring(5):key;
        }
        private void UseOutsideItemShortcut(int slot)
        {
            if(slot<0||slot>=4||IsUserPaused||DialogueOpen||outsideExploration?.IsOpen!=true||!isActiveAndEnabled)return;
            var id=clearReturnSession.OutsideInventorySnapshot.Shortcuts[slot];outsideExploration.View?.ShowItemFeedback(ApplyOutsideRecoveryItem(id));
        }
        private string UseOutsideRecoveryItem(string id)
        {
            if(!IsUserPaused||outsideExploration?.IsOpen!=true||gameSystem==null||!isActiveAndEnabled)return "今は使用できません";
            return ApplyOutsideRecoveryItem(id);
        }

        private void OpenOutsideItems(){if(!IsUserPaused||outsideExploration?.IsOpen!=true||gameSystem==null||gameSystem.Dialogs.ActiveCount!=0)return;ShowOutsideItemsAsync().Forget();}
        private async UniTaskVoid ShowOutsideItemsAsync(){var owner=gameSystemSession;var result=await gameSystem.Views.ShowAsync(ManagedOutsideItems);if(this!=null&&ReferenceEquals(owner,gameSystemSession)&&!result.Succeeded&&!result.Cancelled){logger?.LogWarning(result.Error);SetPausePanelVisible(IsUserPaused);}}
        private void CloseOutsideItems(){outsideItemRegistrationView?.Hide();SetPausePanelVisible(IsUserPaused);if(IsUserPaused&&pauseOverlay!=null)pauseOverlay.transform.SetAsLastSibling();}
        private Olca.Presentation.Management.GameplayPanelFactory panelFactory;
        private Olca.Application.Management.HostPanelBindings hostPanels;
        private void CreatePauseControls()
        {
            managedUiContent=gameSystem?.UI!=null;
            if(managedUiContent)pauseCanvas=gameSystem.UI.AcquireContent(this);
            else pauseCanvas=Olca.Presentation.Management.GameplayPanelFactory.LegacyCanvas();
            var font=customScreenView?.GetComponentInChildren<Text>(true)?.font??Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            hostPanels=new Olca.Application.Management.HostPanelBindings(this,pauseCanvas.transform,gameSystem?.Resources,gameSystem?.Views);
            var soundOwner=hostPanels;var router=gameplayAudio;var effect=uiEffect;
            panelFactory=new Olca.Presentation.Management.GameplayPanelFactory(pauseCanvas.transform,font,name=>{if(soundOwner.IsAlive)router?.PlayEffect(UiFeedbackSounds.ForButton(name,effect));});
            dungeonHudView?.ConfigureMissingStatusFont(font);
            dungeonHudView?.ConfigureNaturalLabels(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"));
            cardSelectionView?.ConfigurePresentation(font,card=>customScreenView!=null?customScreenView.GetCardIllustrationForCard(card):null,true);
            gameplayChrome=panelFactory.Chrome();var chrome=gameplayChrome;var bindings=hostPanels;
            void Bind(Button button,System.Action action)=>button.onClick.AddListener(()=>{if(this!=null&&bindings.IsAlive&&!OutsideRouteBusy&&Time.frameCount!=outsideClosedFrame)action();});
            currencyBalanceText=chrome.Currency;manualSaveButton=chrome.Save;newGameButton=chrome.NewGame;cardCollectionButton=chrome.Collection;
            customizationEditorButton=chrome.Loadout;customizationUnlockButton=chrome.Unlock;customizationAcquisitionButton=chrome.Acquisition;
            Bind(chrome.Pause,()=>SetUserPaused(true));Bind(manualSaveButton,SaveProgressFromUi);Bind(newGameButton,RequestNewGame);
            Bind(cardCollectionButton,()=>{if(CardCollectionUiAvailable)OpenCardCollection();});
            Bind(customizationEditorButton,OpenCustomizationEditor);Bind(customizationUnlockButton,OpenCustomizationUnlocks);Bind(customizationAcquisitionButton,OpenCustomizationAcquisitions);
            // 既存PrefabはRectTransformだけの共通shell。内容・保存処理は各Viewへ注入する。
            GameObject CreateSettingsPanel(string name,System.Action<GameObject> initialize)=>panelFactory.Template(gameSystem==null?null:gameSystem.Resources.GetShared<GameObject>("OlcaSystem/KeyboardSettings"),name,initialize);
            GameObject Keyboard(bool pad)=>CreateSettingsPanel(pad?"GamepadSettingsPanel":"KeyboardSettingsPanel",panel=>{
                var view=panel.AddComponent<GameplayKeyboardSettingsView>();
                if(pad){gamepadSettingsView=view;view.Initialize(panelFactory.Font,candidate=>TryApplyGameplayGamepadProfile(candidate,out var error)?null:error,true);}
                else{keyboardSettingsView=view;view.Initialize(panelFactory.Font,candidate=>TryApplyGameplayKeyboardProfile(candidate,out var error)?null:error);}
            });
            GameObject Audio()=>CreateSettingsPanel("AudioSettingsPanel",panel=>{
                audioSettingsView=panel.AddComponent<GameplayAudioSettingsView>();
                audioSettingsView.Initialize(panelFactory.Font,candidate=>TryApplyGameplayAudioVolumes(candidate,out var error)?null:error,CloseAudioSettings);
            });
            if(gameSystem==null){
                hostPanels.Register(ManagedKeyboardScreen,"",()=>Keyboard(false),(p,c)=>{},p=>{});
                hostPanels.Register(ManagedGamepadScreen,"",()=>Keyboard(true),(p,c)=>{},p=>{});
                hostPanels.Register(ManagedAudioScreen,"",Audio,(p,c)=>{},p=>{});
            }
            else {
                void RegisterBindings(string key,bool pad)=>gameSystem.Views.Register(this,key,
                    ct=>{ct.ThrowIfCancellationRequested();return System.Threading.Tasks.Task.FromResult(Keyboard(pad));},
                    (panel,context)=>{if(!IsUserPaused)throw new System.OperationCanceledException();var view=panel.GetComponent<GameplayKeyboardSettingsView>();view.ConfigureManagement(context);SetPausePanelVisible(true);view.Open(pad?GameplayGamepadProfile:GameplayKeyboardProfile);},
                    panel=>{if(panel!=null)panel.GetComponent<GameplayKeyboardSettingsView>().DiscardAndClose();});
                RegisterBindings(ManagedKeyboardScreen,false);RegisterBindings(ManagedGamepadScreen,true);
                gameSystem.Views.Register(this,ManagedAudioScreen,
                    ct=>{ct.ThrowIfCancellationRequested();return System.Threading.Tasks.Task.FromResult(Audio());},
                    (panel,context)=>{if(!IsUserPaused)throw new System.OperationCanceledException();var view=panel.GetComponent<GameplayAudioSettingsView>();view.ConfigureManagement(context);SetPausePanelVisible(false);view.Open(audioVolumes,GameplayAudioSettingsError);},
                    panel=>{if(panel!=null)panel.GetComponent<GameplayAudioSettingsView>().DiscardAndClose();});
            }

            if(gameSystem!=null)gameSystem.Views.Register(this,ManagedOutsideItems,
                ct=>{ct.ThrowIfCancellationRequested();return System.Threading.Tasks.Task.FromResult(panelFactory.Component<Olca.Presentation.Management.OutsideItemRegistrationView>("OutsideItemRegistrationView",view=>{outsideItemRegistrationView=view;view.Initialize(panelFactory.Font,clearReturnSession,outsideItemDefinitions,CloseOutsideItems);view.ConfigureUse(UseOutsideRecoveryItem,id=>gameSystem?.OutsideExploration?.ItemCooldownRemaining(id)??0);}).gameObject);},
                (panel,context)=>{if(!IsUserPaused||outsideExploration?.IsOpen!=true)throw new System.OperationCanceledException();SetPausePanelVisible(false);panel.GetComponent<Olca.Presentation.Management.OutsideItemRegistrationView>().Open(context);},
                panel=>{if(panel!=null)panel.GetComponent<Olca.Presentation.Management.OutsideItemRegistrationView>().Hide();});
            if(gameSystem!=null)gameSystem.Views.Register(this,ManagedOutsideObjectives,
                ct=>{ct.ThrowIfCancellationRequested();return System.Threading.Tasks.Task.FromResult(panelFactory.Component<Olca.Presentation.Management.OutsideObjectivesView>("OutsideObjectivesView",view=>{outsideObjectivesView=view;view.Initialize(panelFactory.Font,BuildOutsideTrialGoals,CloseOutsideObjectives,()=>OutsideObjectivesOwnerLive);view.ConfigureNavigation(()=>OutsideNavigation);}).gameObject);},
                (panel,context)=>{if(!OutsideObjectivesReady||!outsideObjectivesActive)throw new System.OperationCanceledException();SetPausePanelVisible(false);panel.GetComponent<Olca.Presentation.Management.OutsideObjectivesView>().Open(context);},
                panel=>{if(panel!=null)panel.GetComponent<Olca.Presentation.Management.OutsideObjectivesView>().Hide();});
            if(gameSystem!=null)gameSystem.Views.Register(this,ManagedOutsideFastTravel,
                ct=>{ct.ThrowIfCancellationRequested();return System.Threading.Tasks.Task.FromResult(panelFactory.Component<Olca.Presentation.Management.OutsideFastTravelView>("OutsideFastTravelView",view=>{outsideFastTravelView=view;view.Initialize(panelFactory.Font,()=>clearReturnSession.IsOutsideRecoveryPointDiscovered(Olca.Core.Logic.Integration.OutsideTrialRoute.RecoveryPointId),()=>TravelOutsideMapCore(true).Forget(),CloseOutsideFastTravel,()=>OutsideFastTravelOwnerLive,()=>Olca.Core.Logic.Integration.OutsideTrialMapOverview.Build(clearReturnSession.Snapshot,gameSystem.OutsideExploration.Core,OutsideNavigation.Resolve(gameSystem.OutsideExploration.Core.TrialMapId??Olca.Core.Logic.Integration.OutsideMapRevealTrial.HomeMapId)?.MapId),AcquireOutsideTrialMapItem);view.ConfigureNavigation(()=>OutsideNavigation);}).gameObject);},
                (panel,context)=>{if(!OutsideFastTravelReady||!outsideFastTravelActive)throw new System.OperationCanceledException();SetPausePanelVisible(false);panel.GetComponent<Olca.Presentation.Management.OutsideFastTravelView>().Open(context);},
                panel=>{if(panel!=null)panel.GetComponent<Olca.Presentation.Management.OutsideFastTravelView>().Hide();});
            RegisterOutsideShop();RegisterOutsideEquipment();RegisterPauseView();RegisterCheckpointView();RegisterReturnViews();RegisterCustomizationViews();RegisterResourceRewardViews();
            hostPanels.Register("dialogue","dialogue",()=>{
                dialogueView=panelFactory.Component<DialogueView>("DialoguePanel",view=>view.Initialize(font,()=>SetUserPaused(true)));return dialogueView.gameObject;
            },(panel,context)=>{if(dialogue==null||!dialogue.IsOpen)throw new System.OperationCanceledException();panel.GetComponent<DialogueView>().BindManaged(dialogue,context,gameSystem.Dialogs);},panel=>{if(panel!=null)panel.GetComponent<DialogueView>().HideManaged();});
            if(gameSystem!=null)dialogueViews=gameSystem.Views.GetLayer("dialogue");
            hostPanels.Register("basic-attack-hud","basic-attack-hud",()=>{
                basicAttackHud=panelFactory.Component<BasicAttackHud>("BasicAttackHud",view=>{view.Initialize(font,()=>{if(bindings.IsAlive)QueueBasicAttackFromUi();},held=>{if(bindings.IsAlive)QueueBasicAttackHoldFromUi(held);},()=>{if(bindings.IsAlive)CancelBasicAttackFromUi();});view.InitializeExploration(font,()=>{if(bindings.IsAlive)QueueExplorationFromUi(true);},()=>{if(bindings.IsAlive)QueueExplorationFromUi(false);},()=>{if(bindings.IsAlive)QueueTouchCard();});});return basicAttackHud.gameObject;
            },(panel,context)=>panel.SetActive(true),panel=>{if(panel!=null)panel.SetActive(false);});
            ShowCheckpointStatus();
        }
        private static bool OutsidePauseControlAllowed(string name)=>name=="OutsideObjectivesButton"||name=="OutsideFastTravelButton"||name=="OutsideKamuiButton"||name=="OutsideEquipmentButton"||name=="OutsideItemsButton"||name=="ResumeButton"||name=="KeyboardSettingsButton"||name=="GamepadSettingsButton"||name=="AudioSettingsButton"||name=="VibrationSetting"||name=="TransformationAnimationSetting"||name=="DialogueTextSpeedButton";
        private GameObject BuildPausePanel()
        {
            pauseOverlay=panelFactory.Pause();var bindings=hostPanels;
            Button Button(string name)=>pauseOverlay.transform.Find(name).GetComponent<Button>();
            void Bind(string name,System.Action action)=>Button(name).onClick.AddListener(()=>{if(this!=null&&bindings.IsAlive&&(!OutsideRouteBusy||OutsidePauseControlAllowed(name))&&Time.frameCount!=outsideClosedFrame)action();});
            Bind("OutsideItemsButton",OpenOutsideItems);
            Bind("OutsideFastTravelButton",OpenOutsideFastTravel);Bind("OutsideObjectivesButton",OpenOutsideObjectives);
            Bind("OutsideKamuiButton",OpenOutsideWheelFromPause);
            Bind("OutsideEquipmentButton",OpenOutsideEquipment);
            Bind("ResumeButton",ResumeFromPauseUi);Bind("LoadCheckpointButton",ContinueCheckpointFromUi);
            Bind("KeyboardSettingsButton",OpenKeyboardSettings);Bind("GamepadSettingsButton",OpenGamepadSettings);Bind("AudioSettingsButton",OpenAudioSettings);
            Bind("OwnedCardsButton",OpenOwnedCards);Bind("RetreatButton",RequestRetreat);
            void Vibration()=>Button("VibrationSetting").GetComponentInChildren<Text>().text=vibrationSettingsError!=null?"振動：保存失敗（再試行）":"振動："+(GamepadVibrationEnabled?"ON":"OFF");
            Bind("VibrationSetting",()=>{TrySetGamepadVibrationEnabled(!GamepadVibrationEnabled,out _);Vibration();});Vibration();
            void Animation()=>Button("TransformationAnimationSetting").GetComponentInChildren<Text>().text=transformationSettingsError!=null?"演出設定 保存失敗（再試行）":"変身演出：\n"+(shortTransformationPresentation?"短縮":"通常");
            Bind("TransformationAnimationSetting",()=>{if(transformationSettings.TrySave(!shortTransformationPresentation,out transformationSettingsError)){shortTransformationPresentation=!shortTransformationPresentation;if(manager?.CurrentBattle!=null)manager.CurrentBattle.Transformations.ShortPresentation=shortTransformationPresentation;}Animation();});Animation();
            void TextSpeed()=>Button("DialogueTextSpeedButton").GetComponentInChildren<Text>().text=dialogueSettingsError??"文字表示：\n"+new[]{"ゆっくり","標準","速い","即時"}[(int)dialogueSpeed];
            Bind("DialogueTextSpeedButton",()=>{var candidate=(DialogueTextSpeed)(((int)dialogueSpeed+1)%4);if(dialogueSettings.TrySave(candidate,out dialogueSettingsError)){dialogueSpeed=candidate;dialogue?.SetSpeed(candidate);}TextSpeed();});TextSpeed();
            if(gameSystem!=null){managedPauseView=pauseOverlay.AddComponent<Olca.Presentation.Management.GameplayPauseView>();managedPauseView.Initialize(()=>IsUserPaused&&gameSystem?.Views.CurrentKey==null);}
            return pauseOverlay;
        }
        private void EnsureRetreatPanel()
        {
            if(retreatDialog!=null)return;
            hostPanels.Popup("retreat",()=>{
                var panel=panelFactory.Panel("RetreatConfirmation",true);retreatDialog=panel.AddComponent<Olca.Presentation.Management.RetreatConfirmationDialog>();retreatDialog.Initialize(panelFactory);
                retreatDialog.Confirmed+=()=>{if(this!=null&&!runtimeReleased&&!runtimeReleasing&&IsUserPaused&&!clearReturnVisible)EndRunWithoutRewards(RunReturnOutcome.Retreated);};return panel;
            });
        }
        private void EnsureProgressPanel()
        {
            if(progressActionDialog!=null)return;
            hostPanels.Popup("progress",()=>{
                var panel=panelFactory.Panel("ProgressActionOverlay",true);progressActionDialog=panel.AddComponent<Olca.Presentation.Management.ProgressActionDialog>();progressActionDialog.Initialize(panelFactory);progressActionDialog.ConfigureProgressPresentation(panelFactory);
                progressActionDialog.VisibilityChanged+=()=>{if(this!=null&&isActiveAndEnabled&&!runtimeReleased&&!runtimeReleasing)RefreshProgressActions();};
                progressActionDialog.Completed+=OnProgressActionCompleted;return panel;
            });
        }
        private void EnsureReturnView(bool collection=false)=>hostPanels.Show(collection?"card-collection":"return-hub");
        private void OpenKeyboardSettings()
        {
            if(gameSystem==null){hostPanels.Show(ManagedKeyboardScreen);gamepadSettingsView?.DiscardAndClose();keyboardSettingsView.Open(GameplayKeyboardProfile);return;}
            OpenManagedSettingsAsync(ManagedKeyboardScreen).Forget();
        }
        private void OpenGamepadSettings()
        {
            if(gameSystem==null){hostPanels.Show(ManagedGamepadScreen);keyboardSettingsView?.DiscardAndClose();gamepadSettingsView.Open(GameplayGamepadProfile);return;}
            OpenManagedSettingsAsync(ManagedGamepadScreen).Forget();
        }
        private async UniTask OpenManagedSettingsAsync(string key)
        {
            if(!IsUserPaused)return;
            var owner=gameSystemSession;
            var result=await gameSystem.Views.ShowAsync(key);
            if(this!=null&&ReferenceEquals(owner,gameSystemSession)&&!result.Succeeded&&!result.Cancelled){
                if(key==ManagedAudioScreen)GameplayAudioSettingsError=result.Error;
                else if(key==ManagedGamepadScreen)GameplayGamepadSettingsError=result.Error;
                else GameplayKeyboardSettingsError=result.Error;
                logger?.LogWarning(result.Error);
            }
        }

        private Button manualSaveButton,newGameButton;
        private Olca.Presentation.Management.ProgressActionDialog progressActionDialog;
        private Olca.Application.Management.ProgressActionOperations progressOperations;
        // 旧Scene検証の読取投影。表示/入力状態の所有は各Dialogに一意に置く。
        private bool progressDialogOpen=>progressActionDialog!=null&&progressActionDialog.IsOpen;
        private GameObject progressActionOverlay=>progressActionDialog!=null?progressActionDialog.gameObject:null;
        private Text progressActionMessage=>progressActionDialog!=null?progressActionDialog.Message:null;
        private Button progressConfirmButton=>progressActionDialog!=null?progressActionDialog.ConfirmButton:null;
        private Button progressCancelButton=>progressActionDialog!=null?progressActionDialog.CancelButton:null;
        private Olca.Presentation.Management.IDialogOwner managedProgressOwner=>progressActionDialog!=null?progressActionDialog.Owner:null;
        private string checkpointReturnFocus;
        private Olca.Presentation.Management.IDialogOwner ProgressOwner=>managedCheckpointView?.Context?.IsCurrent==true?managedCheckpointView.Context:clearReturnView?.ManagementContext?.IsCurrent==true?clearReturnView.ManagementContext:null;
        private System.Func<bool> ProgressLifetime()
        {
            var binding=hostPanels;var parent=clearReturnView!=null?clearReturnView.gameObject:null;var checkpoint=checkpointOverlay;bool hasContext=ProgressOwner!=null,legacy=gameSystem==null;
            return ()=>this!=null&&isActiveAndEnabled&&!runtimeReleased&&!runtimeReleasing&&(binding==null||binding.IsAlive)&&(hasContext||parent!=null&&parent.activeInHierarchy||legacy&&checkpoint!=null&&checkpoint.activeInHierarchy);
        }
        private void CloseProgressAction(bool cancelOwnedDialog=true){if(progressActionDialog!=null)progressActionDialog.Abort();}
        private void OnProgressActionCompleted(Olca.Presentation.Management.ProgressActionResult result)
        {
            if(this==null||!isActiveAndEnabled||runtimeReleased||runtimeReleasing)return;
            if(checkpointViews?.CurrentKey==ManagedCheckpointScreen&&result.FocusName!=null)checkpointReturnFocus=result.FocusName;
            if(result.Outcome==Olca.Presentation.Management.ProgressActionOutcome.NewGameStarted)ApplyNewGameResult();
        }
        private bool IsProgressHub => explorationDeckLibrary?.IsOpen!=true && !OutsideRouteBusy && !CustomizationAcquisitionOpen && !CustomizationEditorOpen && !CustomizationUnlockOpen && !DialogueOpen && !AudioSettingsOpen && clearReturnVisible && !collectionOpen && !ownedDepartureEditing && !savedDeckMenuOpen &&
            !exchangeOpen && !styleSelectionOpen && !cardCollectionOpen && !departureWriting && !progressStartupBlocked &&
            clearReturnSession!=null&&clearReturnSession.Ready&&(initialHub||clearReturnSession.Snapshot.Flow?.Stage==ClearReturnStage.Returned)&&
            clearReturnSession.Snapshot.NextDeparture?.ParentRunId!=(clearReturnSession.Snapshot.Flow?.RunId??NextDepartureData.InitialParent);
        // checkpoint選択待ちの旗は帰還中も残る。保存前の表示候補も含め、新規開始は正規境界だけに限定する。
        private bool HasSafeNewGameFlow
        {
            get { var display=clearReturnSession?.DisplayFlow;return !HasIncompleteReturn&&(display==null||display.Stage==ClearReturnStage.Returned); }
        }
        private bool IsNewGameBoundary => HasSafeNewGameFlow&&(IsProgressHub||awaitingCheckpointChoice);
        private System.Func<bool> NewGameLifetime()
        {
            // 保存成功直後はFlowが空になる。完了通知までは開始地点の消失で寿命を切らない。
            var live=ProgressLifetime();return ()=>live()&&HasSafeNewGameFlow;
        }
        private bool CanStartNewGame => !exchangeOpen&&!styleSelectionOpen&&!progressStartupBlocked&&clearReturnSession!=null&&clearReturnSession.Ready&&
            IsNewGameBoundary&&!clearReturnSession.HasPendingSave;
        private void RefreshProgressActions()
        {
            if(progressActionDialog!=null)progressActionDialog.RefreshLifetime();
            if(retreatDialog!=null)retreatDialog.RefreshLifetime();
            if(manualSaveButton==null)return;
            bool allowProgressActions=!exchangeOpen&&!styleSelectionOpen&&!OutsideRouteBusy&&!CustomizationAcquisitionOpen&&!CustomizationEditorOpen&&!CustomizationUnlockOpen&&!progressDialogOpen&&!cardCollectionOpen&&!(clearReturnView?.HasMenuModal??false);
            manualSaveButton.gameObject.SetActive(allowProgressActions&&IsProgressHub);
            manualSaveButton.interactable=IsProgressHub&&(!clearReturnSession.HasPendingSave||CanResumeProgressAction);
            newGameButton.gameObject.SetActive(explorationDeckLibrary?.IsOpen!=true&&!outsideDepartureDeckMenuOpen&&allowProgressActions&&IsNewGameBoundary);newGameButton.interactable=CanStartNewGame||CanResumeNewGame;
            manualSaveButton.transform.SetAsLastSibling();newGameButton.transform.SetAsLastSibling();
            if(customizationEditorButton!=null){
                customizationEditorButton.gameObject.SetActive(allowProgressActions&&IsProgressHub);
                customizationEditorButton.interactable=customizationCatalog!=null&&!clearReturnSession.HasPendingSave;
                var label=customizationEditorButton.GetComponentInChildren<Text>();
                label.text=customizationCatalog==null?"装備・パーツ\n（未登録）":Olca.Application.Management.TrialCustomizationDefinitions.IsTrialBoard(customizationCatalog.BoardId)?"装備・パーツ（仮）":"装備・パーツ";
                // 未登録注記の2行だけ、既存の外形と上下の装飾内に余白を確保する。
                label.resizeTextMaxSize=customizationCatalog==null?24:30;
            }
            if(customizationUnlockButton!=null){customizationUnlockButton.gameObject.SetActive(allowProgressActions&&IsProgressHub);customizationUnlockButton.interactable=customizationCatalog!=null&&!clearReturnSession.HasPendingSave;}
            if(customizationAcquisitionButton!=null){customizationAcquisitionButton.gameObject.SetActive(allowProgressActions&&IsProgressHub&&customizationAcquisitionProvider!=null);customizationAcquisitionButton.interactable=customizationCatalog!=null&&!clearReturnSession.HasPendingSave;}
            // 必要時生成の帰還面より後ろへ既存の補助操作が隠れないようにする。
            if(clearReturnView!=null&&clearReturnView.gameObject.activeInHierarchy)
                foreach(var button in new[]{customizationEditorButton,customizationUnlockButton,customizationAcquisitionButton})
                    if(button!=null&&button.gameObject.activeSelf&&button.transform.GetSiblingIndex()<clearReturnView.transform.GetSiblingIndex())button.transform.SetAsLastSibling();

        }
        private void ShowProgressAction(string message,bool confirm,bool canClose=true)
        {
            EnsureProgressPanel();progressActionDialog.OpenNotice(message,confirm,canClose,gameSystem?.Dialogs,ProgressOwner,ProgressLifetime());
        }
        private bool CanResumeProgressAction=>!exchangeOpen&&!styleSelectionOpen&&progressOperations!=null&&progressOperations.PendingAction!=Olca.Presentation.Management.ProgressPendingAction.None&&(IsProgressHub||awaitingCheckpointChoice);
        private bool CanResumeNewGame=>IsNewGameBoundary&&CanResumeProgressAction&&progressOperations.PendingAction==Olca.Presentation.Management.ProgressPendingAction.NewGame;
        private Olca.Application.Management.ProgressActionOperations ProgressOperations()
        {
            if(progressOperations!=null)return progressOperations;
            var binding=hostPanels;var session=clearReturnSession;
            Olca.Application.Management.ProgressActionOperations operations=null;
            // 新規保存の古い再試行は表示入口を通らないため、捕捉した操作自身の寿命でも帰還境界を検証する。
            operations=new Olca.Application.Management.ProgressActionOperations(session,()=>CanStartNewGame,()=>CreateCardFactory().CreateStarterDeck().GetAllCards(),()=>this!=null&&isActiveAndEnabled&&!runtimeReleased&&!runtimeReleasing&&binding.IsAlive&&ReferenceEquals(clearReturnSession,session)&&(operations.PendingAction!=Olca.Presentation.Management.ProgressPendingAction.NewGame||IsNewGameBoundary),clearReturnStore is ClearReturnFileStore progressFile?(System.Func<long,bool>)(revision=>session.StartNewGameWithLoadout(revision,CreateNewGameLoadout(),new InitialExplorationDeckWriter(progressFile.DirectoryPath))):null);
            return progressOperations=operations;
        }
        private void SaveProgressFromUi()
        {
            if(this==null||!isActiveAndEnabled||runtimeReleased||runtimeReleasing)return;
            if(progressDialogOpen||gameSystem?.Dialogs.ActiveCount>0||clearReturnView?.ManagementContext?.DialogBlocksInput==true||!IsProgressHub||clearReturnSession.HasPendingSave&&!CanResumeProgressAction)return;
            EnsureProgressPanel();progressActionDialog.OpenManualSave(ProgressOperations(),gameSystem?.Dialogs,ProgressOwner,ProgressLifetime());
        }
        private void RequestNewGame()
        {
            if(this==null||!isActiveAndEnabled||runtimeReleased||runtimeReleasing)return;
            if(progressDialogOpen||gameSystem?.Dialogs.ActiveCount>0||clearReturnView?.ManagementContext?.DialogBlocksInput==true||!(CanStartNewGame||CanResumeNewGame))return;
            EnsureProgressPanel();progressActionDialog.OpenNewGame(ProgressOperations(),gameSystem?.Dialogs,ProgressOwner,NewGameLifetime());
        }
        private void ConfirmNewGame(){if(progressActionDialog!=null)progressActionDialog.ConfirmFromCompatibilityApi();}
        private void ApplyNewGameResult()
        {
            // 保存成功の同じ通知を再受信しても、現世代の表示や入力を再度破棄しない。
            var generation=clearReturnSession.Snapshot.CheckpointGeneration;
            if(gameSystem!=null&&gameSystem.OutsideProgressGeneration!=generation){
                ReleasePair445();ResetOutsideMapTravel();AbortOutsideShop();AbortOutsideFastTravel();AbortOutsideObjectives();AbortOutsideWheel(release:true);outsideExploration?.Dispose();outsideExploration=null;
                gameSystem.ResetOutsideForNewProgress(generation);
                outsideClosedFrame=Time.frameCount;ResetOutsideRouteInput();
            }
            RefreshTrialCustomizationAfterNewGame();
            manager.SuspendForCheckpoint();combatFeedbackAudio?.Bind(null);battleSession?.Detach();transitionCts?.Cancel();battleView?.gameObject.SetActive(false);gameFieldView?.OnBattleEnded();
            awaitingCheckpointChoice=false;SetCheckpointPanelVisible(false);SetPausePanelVisible(false);initialHub=true;clearReturnVisible=true;
            dungeonSelectionOpen=false;selectedDungeon=selectionBeforeOpen=0;floorSwapPending=false;clearReturnError=null;nonClearReturnRequest=null;
            logicalLoop.StartNewTimeline();ResetTouchInput();ShowDungeonSelection();if(outsideLandingRoute)OpenOutsideExplorationAsync().Forget();
        }
        private ClearReturnView cardCollectionView;
        private UnityEngine.UI.Button cardCollectionButton;
        private bool cardCollectionOpen, collectionWasPaused;
        // UIの表示と受付をそろえる。融合履歴の保存失敗から開く内部経路は別に保つ。
        private bool CardCollectionUiAvailable => !exchangeOpen&&!styleSelectionOpen&&explorationDeckLibrary?.IsOpen!=true && !OutsideRouteBusy && manager != null && clearReturnSession?.Ready == true &&
            !CustomizationAcquisitionOpen && !CustomizationEditorOpen && !CustomizationUnlockOpen &&
            !DialogueOpen && !AudioSettingsOpen && !(keyboardSettingsView != null && keyboardSettingsView.gameObject.activeInHierarchy) &&
            !(gamepadSettingsView != null && gamepadSettingsView.gameObject.activeInHierarchy) &&
            !(retreatConfirmation != null && retreatConfirmation.activeInHierarchy) && !progressDialogOpen && !cardCollectionOpen &&
            !(clearReturnView?.HasMenuModal ?? false) && (IsUserPaused || clearReturnVisible);
        private void OpenCardCollection()
        {
            if(progressDialogOpen||cardCollectionOpen||manager==null||clearReturnSession?.Ready!=true)return;
            cardCollectionOpen=true;collectionWasPaused=IsUserPaused;SetUserPaused(true);SetPausePanelVisible(false);
            clearReturnSession.ConfigureCollectionDefinitions(CurrentCollectionDefinitions());
            clearReturnSession.EnsureCollection();ShowCardCollection();
        }
        private IReadOnlyList<Card> CurrentCollectionDefinitions() => CreateCardFactory().CollectionCards
            .Concat(memoryCheckpoints?.Definitions.CollectionDefinitions??System.Array.Empty<Card>())
            .Concat(configuredDepartureDeck?.GetAllCards()??System.Array.Empty<Card>()).GroupBy(CollectionDisplay.DefinitionHash).Select(g=>g.First()).ToArray();
        private void ShowCardCollection()
        {
            var p=clearReturnSession.Snapshot;var cards=CurrentCollectionDefinitions();
            var rows=CollectionDisplay.CardRows(p,cards);
            var catalog=cards.Where(c=>c.ExceedLevel!=ExceedLevel.Lv3).GroupBy(CollectionDisplay.DefinitionHash).Select(g=>g.First()).ToArray();
            var details=catalog.Select(c=>CollectionDisplay.IsKnown(p,c,catalog)?c:null).Concat(Enumerable.Repeat<Card>(null,rows.Length-catalog.Length)).ToArray();
            EnsureReturnView(true);
            cardCollectionView.RenderCollection(rows,CollectionDisplay.RecipeRows(p,new SimpleFusionRecipeProvider(CreateCardFactory()).CollectionRecipes,cards),
                clearReturnSession.HasPendingSave,clearReturnSession.Error,CloseCardCollection,()=>{clearReturnSession.Retry();ShowCardCollection();},
                card=>customScreenView!=null?customScreenView.GetCardIconForCard(card):null,cardDetails:details);
            cardCollectionView.transform.SetAsLastSibling();
        }
        private void CloseCardCollection()
        {
            if(clearReturnSession.HasPendingSave)return;
            cardCollectionView.Hide();cardCollectionOpen=false;SetUserPaused(collectionWasPaused);
            SetPausePanelVisible(collectionWasPaused);
        }
        private void RecordFusionDiscovery(IReadOnlyList<Card> materials,Card output)
        {
            var recipe=new SimpleFusionRecipeProvider(CreateCardFactory()).CollectionRecipes.FirstOrDefault(r=>r.Matches(materials,output));
            clearReturnSession.ConfigureCollectionDefinitions(CurrentCollectionDefinitions());
            if(recipe!=null&&!clearReturnSession.RecordFusion(recipe.Id))OpenCardCollection();
        }
        private ClearReturnFileStore clearReturnStore;
        private ClearReturnSession clearReturnSession;
        private ClearReturnView clearReturnView;
        private bool clearReturnVisible, progressStartupBlocked, collectionOpen, departureWriting;
        private CheckpointFileIo nextDepartureIo;
        private CheckpointDefinitions nextDepartureDefinitions;
        private string ProgressCheckpointRoot => clearReturnSession?.Snapshot?.CheckpointGeneration==null?CheckpointDirectory:
            System.IO.Path.Combine(CheckpointDirectory,"profiles",clearReturnSession.Snapshot.CheckpointGeneration);
        public string ActiveCheckpointDirectory => clearReturnSession?.Snapshot?.NextDeparture == null ? ProgressCheckpointRoot :
            System.IO.Path.Combine(ProgressCheckpointRoot, "runs", clearReturnSession.Snapshot.NextDeparture.Start.RunId);
        private void OpenOwnedCards()
        {
            if (!IsUserPaused || HasIncompleteReturn) return;
            collectionOpen = true; SetPausePanelVisible(false); EnsureReturnView(); clearReturnView.Render(clearReturnSession.Snapshot, clearReturnSession.Snapshot?.Flow, false, null, true);
        }
        private void CloseOwnedCards() { collectionOpen = false; clearReturnView.Hide(); SetPausePanelVisible(IsUserPaused); }

        private bool ownedDepartureEditing;
        private bool savedDeckMenuOpen, savedDeckDirty,outsideDepartureDeckMenuOpen;
        private string editingSavedDeckId, editingSavedDeckName;
        private SavedDepartureDeck[] SavedDecks => clearReturnSession.Snapshot.SavedDecks??new SavedDepartureDeck[0];
        // 入口から既存の帰還後編成へ接続する。初回攻略前の編集可否は既存ルールを維持。
        private void OpenOutsideDepartureDeckMenu()
        {
            if(!outsideDungeonSelection||!CanSelectDungeon||!CanEditOwnedDeparture)return;
            outsideDepartureDeckMenuOpen=true;OpenSavedDeckMenu();
        }
        private void CloseSavedDeckMenu()
        {
            savedDeckMenuOpen=false;
            if(outsideDepartureDeckMenuOpen){outsideDepartureDeckMenuOpen=false;ShowDungeonSelection();clearReturnView.FocusMenuControl("PrepareDungeonDeck");}
            else ShowClearReturn();
        }
        private void OpenSavedDeckMenu(){if(!CanEditOwnedDeparture)return;clearReturnSession.ConfigureCollectionDefinitions(CurrentCollectionDefinitions());savedDeckMenuOpen=true;ShowSavedDeckMenu();}
        private void ShowSavedDeckMenu(string deleting=null)
        {
            ownedDepartureEditing=false;
            EnsureReturnView();
            clearReturnView.RenderSavedDeckMenu(clearReturnSession.Snapshot, clearReturnSession.Error??ownedDepartureError,
                !clearReturnSession.Ready||clearReturnSession.HasPendingSave,()=>EditSavedDeck(null),EditSavedDeck,CloneSavedDeck,EquipSavedDeck,
                id=>ShowSavedDeckMenu(id),CloseSavedDeckMenu,RetryClearReturn,
                deleting,()=>{clearReturnSession.DeleteDeck(deleting);ShowSavedDeckMenu();},ReloadSavedDeckMenu,outsideDepartureDeckMenuOpen?"出撃先へ戻る":null);
        }
        private void ReloadSavedDeckMenu()
        {
            if(!CanEditOwnedDeparture)return;
            ownedDepartureError=null;clearReturnSession.Reload();ShowSavedDeckMenu();
        }
        private void EditSavedDeck(string id)
        {
            if(!CanEditOwnedDeparture)return;
            OpenOwnedDeparture();savedDeckMenuOpen=true;
            var saved=SavedDecks.SingleOrDefault(d=>d.Id==id);
            editingSavedDeckId=saved?.Id??System.Guid.NewGuid().ToString("N");editingSavedDeckName=saved?.Name??("デッキ "+(SavedDecks.Length+1));
            ownedDepartureDraft.Clear();
            ownedDepartureKeys.Clear();
            if(saved!=null)foreach(var slot in saved.Cards){
                var owned=OwnedDefinition.Resolve(clearReturnSession.Snapshot,slot);Card card=null;
                if(owned!=null)ResolveOwnedDefinition(owned,out card);
                var restored=card?.Clone()??new Card(slot.Id,"未解決: "+slot.Id,0,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.None,0,"",exceedLevel:slot.Level);
                ownedDepartureDraft.Add(restored);ownedDepartureKeys[restored]=owned!=null?OwnedDefinition.Key(owned):slot.DefinitionKey;
            }
            savedDeckDirty=false;ownedDepartureError=null;ShowOwnedDeparture();
        }
        private void SaveEditingDeck()
        {
            if(!CanEditOwnedDeparture||editingSavedDeckId==null)return;
            var original=SavedDecks.SingleOrDefault(d=>d.Id==editingSavedDeckId)?.Name;
            if(!string.Equals(original,editingSavedDeckName,System.StringComparison.Ordinal)&&!clearReturnView.CanUseDeckName(editingSavedDeckName)){
                ownedDepartureError="デッキ名は16文字までで画面に収まる名前にしてください";ShowOwnedDeparture();return;
            }
            if(clearReturnSession.SaveDeck(editingSavedDeckId,editingSavedDeckName,ownedDepartureDraft.Select(c=>new SavedDeckCard{Id=c.Id,Level=c.ExceedLevel,DefinitionKey=DraftDefinitionKey(c)}).ToArray())){
                var saved=SavedDecks.Single(d=>d.Id==editingSavedDeckId);
                for(int n=0;n<ownedDepartureDraft.Count;n++)ownedDepartureKeys[ownedDepartureDraft[n]]=saved.Cards[n].DefinitionKey;
                savedDeckDirty=false;ownedDepartureError=null;
            }else ownedDepartureError=clearReturnSession.Error;
            ShowOwnedDeparture();
        }
        private bool TryResolveSavedDeck(SavedDepartureDeck saved,out Deck deck,out string error)
        {
            deck=null;var profile=clearReturnSession.Snapshot;
            if(!SavedDepartureDeck.TryValidateEquipped(profile,saved,out error))return false;
            // 一回の解決では同じ所持と定義元を使う。別操作へは保持しない。
            var definitions=CurrentCollectionDefinitions();var cards=new List<Card>();
            foreach(var slot in saved.Cards){var owned=OwnedDefinition.Resolve(profile,slot);
                if(!TryResolveOwnedFromDefinitions(owned,definitions,out var card)){error="保存デッキの定義が未特定です。別定義へ置換せず保存を保持しています";return false;}cards.Add(card);}
            return OwnedDefinition.TryCreate(profile,cards,saved.Cards,out deck,out error);
        }

        private void EquipSavedDeck(string id)
        {
            if(!CanEditOwnedDeparture)return;
            if(TryResolveSavedDeck(SavedDecks.SingleOrDefault(d=>d.Id==id),out _,out ownedDepartureError))clearReturnSession.EquipDeck(id);
            ShowSavedDeckMenu();
        }
        private void CloneSavedDeck(string id)
        {
            if(!CanEditOwnedDeparture)return;var saved=SavedDecks.SingleOrDefault(d=>d.Id==id);if(saved==null)return;
            string suffix=" の複製",name=saved.Name+suffix;
            if(!clearReturnView.CanUseDeckName(name)){
                var starts=System.Globalization.StringInfo.ParseCombiningCharacters(saved.Name);
                for(int n=System.Math.Min(starts.Length,SavedDeckNameRules.MaximumTextElements);n>=0;n--){
                    name=saved.Name.Substring(0,n==starts.Length?saved.Name.Length:starts[n]).TrimEnd()+suffix;
                    if(clearReturnView.CanUseDeckName(name))break;
                }
            }
            clearReturnSession.SaveDeck(System.Guid.NewGuid().ToString("N"),name,saved.Cards);ShowSavedDeckMenu();
        }
        private readonly List<Card> ownedDepartureDraft = new List<Card>();
        private readonly Dictionary<Card,string> ownedDepartureKeys = new Dictionary<Card,string>();
        private string DraftDefinitionKey(Card card) => ownedDepartureKeys.TryGetValue(card,out var key)?key:CollectionDisplay.DefinitionHash(card);
        private bool ResolveOwnedDefinition(OwnedCardCount owned,out Card card)
        {
            card=null;if(owned==null)return false;
            return TryResolveOwnedFromDefinitions(owned,CurrentCollectionDefinitions(),out card);
        }
        private static bool TryResolveOwnedFromDefinitions(OwnedCardCount owned,IReadOnlyList<Card> definitions,out Card card)
        {
            card=null;if(owned==null)return false;
            var matches=definitions.Where(c=>OwnedDefinition.CardMatches(owned,c)).GroupBy(CollectionDisplay.DefinitionHash).Select(g=>g.First()).ToArray();
            if(matches.Length!=1)return false;card=matches[0].Clone();return true;
        }
        private Card[] ownedDepartureOptions;
        private string ownedDepartureError;
        private bool CanEditOwnedDeparture => explorationDeckLibrary?.IsOpen!=true && !exchangeOpen && !styleSelectionOpen && clearReturnVisible && !collectionOpen && !departureWriting && !progressStartupBlocked &&
            clearReturnSession.Ready && !clearReturnSession.HasPendingSave && clearReturnSession.Snapshot.Flow?.Stage == ClearReturnStage.Returned &&
            clearReturnSession.Snapshot.NextDeparture?.ParentRunId != clearReturnSession.Snapshot.Flow.RunId;
        private void OpenOwnedDeparture()
        {
            if (!CanEditOwnedDeparture) return;
            clearReturnSession.ConfigureCollectionDefinitions(CurrentCollectionDefinitions());
            editingSavedDeckId=null;savedDeckDirty=false;
            ownedDepartureOptions = clearReturnSession.Snapshot.Owned.Select(o=>ResolveOwnedDefinition(o,out var card)?card:null).ToArray();
            ownedDepartureDraft.Clear();ownedDepartureKeys.Clear();ownedDepartureEditing = true; ownedDepartureError = null; ShowOwnedDeparture();
        }
        private bool TryOwnedDepartureDeck(out Deck deck, out string error)
        {
            deck=null;
            if(ownedDepartureDraft.Any(c=>!ownedDepartureOptions.Any(o=>o!=null&&CollectionDisplay.DefinitionHash(o)==CollectionDisplay.DefinitionHash(c)))){error="カード定義が未解決です";return false;}
            return OwnedDefinition.TryCreate(clearReturnSession.Snapshot,ownedDepartureDraft,ownedDepartureDraft.Select(c=>new SavedDeckCard{Id=c.Id,Level=c.ExceedLevel,DefinitionKey=DraftDefinitionKey(c)}).ToArray(),out deck,out error);
        }

        private void ShowOwnedDeparture(bool confirmDiscard = false)
        {
            TryOwnedDepartureDeck(out _, out var validation);
            EnsureReturnView();
            clearReturnView.RenderOwnedDeparture(clearReturnSession.Snapshot, ownedDepartureOptions, ownedDepartureDraft,
                ownedDepartureError ?? validation, validation == null, ChangeOwnedDeparture, ConfirmOwnedDeparture,
                CloseOwnedDeparture, () => ShowOwnedDeparture(), confirmDiscard, editingSavedDeckId==null?null:SaveEditingDeck,
                editingSavedDeckName, name=>{editingSavedDeckName=name;savedDeckDirty=true;}, clearReturnSession.HasPendingSave, RetryClearReturn,ownedDepartureDraft.Select(DraftDefinitionKey).ToArray(),SavedDecks.SingleOrDefault(d=>d.Id==editingSavedDeckId)?.Name);
        }
        private void ChangeOwnedDeparture(int index, int delta)
        {
            if (!ownedDepartureEditing || !CanEditOwnedDeparture || index < 0 || index >= ownedDepartureOptions.Length) return;
            var card = ownedDepartureOptions[index]; if (delta>0&&card == null) return;
            if (delta > 0) {
                int count = ownedDepartureDraft.Count(c => DraftDefinitionKey(c)==OwnedDefinition.Key(clearReturnSession.Snapshot.Owned[index]));
                if (editingSavedDeckId==null && (count >= clearReturnSession.Snapshot.Owned[index].Count || ownedDepartureDraft.Count >= 20)) return;
                var copy=card.Clone();ownedDepartureDraft.Add(copy);ownedDepartureKeys[copy]=OwnedDefinition.Key(clearReturnSession.Snapshot.Owned[index]);
            } else {
                int found = ownedDepartureDraft.FindLastIndex(c => DraftDefinitionKey(c)==OwnedDefinition.Key(clearReturnSession.Snapshot.Owned[index]));
                if (found >= 0) {ownedDepartureKeys.Remove(ownedDepartureDraft[found]);ownedDepartureDraft.RemoveAt(found);}
            }
            savedDeckDirty=true;ownedDepartureError = null; ShowOwnedDeparture();
        }
        private void CloseOwnedDeparture(bool discard)
        {
            if (!ownedDepartureEditing || !CanEditOwnedDeparture) return;
            if (!discard && (editingSavedDeckId!=null?savedDeckDirty:ownedDepartureDraft.Count>0)) { ShowOwnedDeparture(true); return; }
            ownedDepartureDraft.Clear(); ownedDepartureEditing = false; editingSavedDeckId=null;
            if(savedDeckMenuOpen)ShowSavedDeckMenu();else ShowClearReturn();
        }
        private void ConfirmOwnedDeparture()
        {
            if (!ownedDepartureEditing || !CanEditOwnedDeparture || editingSavedDeckId!=null) return;
            if (!TryOwnedDepartureDeck(out var deck, out ownedDepartureError)) { ShowOwnedDeparture(); return; }
            StartNextDepartureWithDeck(deck);
        }

        private bool endingRun;
        private RunReturnOutcome? nonClearReturnRequest;
        private GameObject retreatConfirmation=>retreatDialog!=null?retreatDialog.gameObject:null;
        private bool TryReadCurrentSavedRun(out RestoredCheckpoint source, out string key, out string error)
        {
            source = null; key = null; error = null;
            if (floorDefinitions != null) {
                var data = floorStore.Read(); if (data == null) { error = floorStore.ReadError; return false; }
                if (!floorDefinitions.TryRestore(data, out var restored, out error)) return false;
                source = restored.State; key = floorDefinitions.RouteId; return true;
            }
            var dto = memoryCheckpoints?.Store.Read();
            if (dto == null) { error = "攻略保存を読み込めません"; return false; }
            key = dto.DungeonId; return CheckpointCodec.TryRestore(dto, memoryCheckpoints.Definitions, out source, out error);
        }
        private Olca.Presentation.Management.RetreatDialogState CaptureRetreatState()=>new Olca.Presentation.Management.RetreatDialogState(IsUserPaused,clearReturnVisible,endingRun,manager==null||manager.IsSuspended,manager==null||manager.Dungeon.IsCheckpointBlocked,manager==null||manager.CurrentPhase==GamePhase.GameOver||manager.CurrentPhase==GamePhase.DungeonCleared);
        private void RequestRetreat()
        {
            if(manager==null||!Olca.Presentation.Management.RetreatConfirmationDialog.CanRequest(CaptureRetreatState(),gameSystem?.Dialogs,managedPauseView))return;
            EnsureRetreatPanel();var binding=hostPanels;var runtime=manager;bool managed=gameSystem!=null;
            retreatDialog.Open(CaptureRetreatState,gameSystem?.Dialogs,managedPauseView,pauseOverlay,()=>this!=null&&binding.IsAlive&&!runtimeReleased&&!runtimeReleasing&&ReferenceEquals(manager,runtime)&&(!managed||isActiveAndEnabled));
        }
        private void ConfirmRetreat(){if(retreatDialog!=null)retreatDialog.ConfirmFromCompatibilityApi();}
        private void EndRunWithoutRewards(RunReturnOutcome outcome)
        {
            StopGamepadVibration();
            if (endingRun || clearReturnSession == null || !clearReturnSession.Ready) return;
            endingRun = true; nonClearReturnRequest = outcome;bool returnSaved=false;
            try {
                if (!TryReadCurrentSavedRun(out var source, out var key, out var error)) { clearReturnError = error; ShowClearReturn(); return; }
                if (outcome == RunReturnOutcome.Retreated && !manager.IsSuspended && !manager.SuspendForCheckpoint()) return;
                if (IsUserPaused) SetUserPaused(false);
                transitionCts?.Cancel(); combatFeedbackAudio?.Bind(null);battleSession?.Detach(); cardSelectionView?.Hide();
                battleView?.EndSessionPresentation();
                battleView?.gameObject.SetActive(false);
                gameFieldView?.OnBattleEnded(); battleFieldReady = false;
                manager.Dungeon.DiscardRunCurrency();
                currencyChoice?.TrySetCanceled();CloseResourceReward(currencyOverlay);
                itemRewardChoice?.TrySetCanceled();CloseResourceReward(itemRewardOverlay);
                pendingCardChoices = null; floorSwapPending = false; basicAttackInput.Reset(); queuedBasicAttackTap = false;
                clearReturnError = null;
                returnSaved=clearReturnSession.EndWithoutRewards(source, key, ReturnSettings(), outcome);if (!returnSaved && !clearReturnSession.HasPendingSave) clearReturnError = clearReturnSession.Error;
                ShowClearReturn();
            } finally { endingRun = false;if(returnSaved&&outsideLandingRoute&&OutsideHubEligible&&clearReturnError==null)OpenOutsideExplorationAsync().Forget(); }
        }

        private string clearReturnError, progressDirectoryOverride;
        public ClearReturnProfile PersistentProgress => clearReturnSession?.Snapshot;
        public PlayerCharacter ReturnedPlayer => clearReturnSession?.ReturnedPlayer;
        public string ProgressDirectory => progressDirectoryOverride ?? (string.IsNullOrEmpty(checkpointDirectoryOverride)
            ? System.IO.Path.Combine(UnityEngine.Application.persistentDataPath, "Olca", "progress") : System.IO.Path.Combine(CheckpointDirectory, "progress"));
        public void ConfigureProgressDirectory(string directory)
        {
            if (clearReturnSession != null) throw new System.InvalidOperationException("起動後は進行保存先を変更できません");
            progressDirectoryOverride = System.IO.Path.GetFullPath(directory);
        }
        private ClearReturnSettings ReturnSettings() => new ClearReturnSettings {
            FirstClearExperience = clearExperience, ExperiencePerLevel = experiencePerLevel, MaximumLevel = maximumPlayerLevel,
            BaseMaxHp = playerMaxHp, BaseAttack = playerAttackPower, HpPerLevel = hpGrowthPerLevel, AttackPerLevel = attackGrowthPerLevel,
            StandardTokens = standardOverflowTokens, LimitedTokens = limitedOverflowTokens, UltimateTokens = ultimateOverflowTokens };
        private bool HasIncompleteReturn => clearReturnSession?.Snapshot?.Flow != null && clearReturnSession.Snapshot.Flow.Stage != ClearReturnStage.Returned;
        private bool TryReadCompletedRun(out RestoredCheckpoint restored, out string dungeonKey, out string error)
        {
            restored = null; error = null; dungeonKey = null;
            if (floorDefinitions != null) {
                var data = floorStore.Read();
                if (data == null) { error = floorStore.ReadError; return false; }
                if (data.FloorIndex != floorDefinitions.FloorCount - 1 || data.State?.Boundary != CheckpointBoundary.Terminal || data.State.Player == null || data.State.Player.Hp <= 0) return false;
                if (!floorDefinitions.TryRestore(data, out var route, out error)) return false;
                restored = route.State; dungeonKey = floorDefinitions.RouteId; return true;
            }
            var dto = memoryCheckpoints?.Store.Read();
            if (dto?.Boundary != CheckpointBoundary.Terminal || dto.Player == null || dto.Player.Hp <= 0) return false;
            if (!CheckpointCodec.TryRestore(dto, memoryCheckpoints.Definitions, out restored, out error)) return false;
            dungeonKey = dto.DungeonId; return true;
        }
        private void ShowClearReturn()
        {
            gameplayAudio?.PlayBgm(PlaceholderBgm.Exploration(dungeonBgm));
            if (exchangeOpen) { ShowTokenExchange(); return; }
            if (styleSelectionOpen) { ShowStyleSelection(); return; }
            if (initialHub) { ShowDungeonSelection(); return; }
            clearReturnVisible = true; transitionCts?.Cancel(); if(retreatDialog!=null)retreatDialog.Abort();
            SetCheckpointPanelVisible(false); SetPausePanelVisible(false); keyboardSettingsView?.DiscardAndClose();
            EnsureReturnView();
            clearReturnView.Render(clearReturnSession.Snapshot, clearReturnSession.DisplayFlow,
                !clearReturnSession.Ready || clearReturnSession.HasPendingSave || progressStartupBlocked || clearReturnError != null,
                clearReturnError ?? clearReturnSession.Error, dungeonName: (dungeonSelectionEnabled ? dungeonChoices[selectedDungeon].Label : "") + " / " + (SelectedStyleDisplayName));
        }
        private void ResumeClearReturnIfNeeded()
        {
            if (!clearReturnSession.Ready) { ShowClearReturn(); return; }
            if (initialHub) { clearReturnVisible = true; ShowDungeonSelection(); return; }
            if(clearReturnSession.Snapshot.Flow?.Stage==ClearReturnStage.Returned&&(clearReturnSession.Snapshot.NextDeparture==null||outsideLandingRoute&&!HasPreparedOutsideDeparture)){ShowClearReturn();return;}
            if (clearReturnSession.Snapshot.NextDeparture != null && !awaitingCheckpointChoice && !HasIncompleteReturn) {
                if (!ActivateNextDeparture(out var startError)) { clearReturnError = startError; ShowClearReturn(); }
                return;
            }
            if (HasIncompleteReturn) { ShowClearReturn(); return; }
            if (awaitingCheckpointChoice && TryReadCurrentSavedRun(out var ended, out var endedKey, out var endedError)) {
                var flow = clearReturnSession.Snapshot.Flow;
                if (flow != null && flow.Outcome != RunReturnOutcome.Cleared && flow.RunId == ended.Snapshot.RunId) { ShowClearReturn(); return; }
                if (clearReturnSession.Snapshot.Receipts.Any(r => r.RunId == ended.Snapshot.RunId && r.Outcome != RunReturnOutcome.Cleared)) {
                    clearReturnError = "終了済みの攻略は再開できません。既存保存は保持しています。"; ShowClearReturn(); return;
                }
                if (ended.Snapshot.Boundary == CheckpointBoundary.Terminal && ended.Snapshot.Player.Hp == 0) {
                    clearReturnSession.EndWithoutRewards(ended, endedKey, ReturnSettings(), RunReturnOutcome.Defeated); ShowClearReturn(); return;
                }
            }
            if (awaitingCheckpointChoice && TryReadCompletedRun(out var source, out var key, out var error)) {
                clearReturnSession.Begin(source, key, ReturnSettings()); ShowClearReturn();
            }
        }
        private void BeginClearReturn()
        {
            if (!TryReadCompletedRun(out var source, out var key, out var error)) {
                clearReturnError = error ?? "クリア済みの保存を確認できません。既存データは変更していません。";
            } else {
                clearReturnError = null; clearReturnSession.Begin(source, key, ReturnSettings());
            }
            ShowClearReturn();
        }
        private void ToggleCarryCard(int index) { clearReturnSession.Toggle(index); ShowClearReturn(); }
        private void ConfirmCarryCards() { clearReturnSession.ConfirmSelection(); ShowClearReturn(); }
        private void ConfirmClearReturn() { clearReturnSession.ConfirmReturn(); ShowClearReturn();if(outsideLandingRoute&&OutsideHubEligible)OpenOutsideExplorationAsync().Forget(); }
        private void RetryClearReturn()
        {
            bool returning=HasIncompleteReturn||nonClearReturnRequest.HasValue;
            try{
            if(savedDeckMenuOpen){clearReturnSession.Retry();if(!clearReturnSession.HasPendingSave){savedDeckDirty=false;editingSavedDeckId=null;ownedDepartureError=null;}ShowSavedDeckMenu();return;}
            if (!clearReturnSession.Retry()) { if (initialHub) ShowDungeonSelection(); else ShowClearReturn(); return; }
            if (initialHub && clearReturnSession.Snapshot.NextDeparture != null) { if (!ActivateNextDeparture(out clearReturnError)) ShowDungeonSelection(); return; }
            if (initialHub) { ShowDungeonSelection(); return; }
            if (!progressStartupBlocked && clearReturnSession.Snapshot.NextDeparture?.ParentRunId == clearReturnSession.Snapshot.Flow?.RunId &&
                clearReturnSession.Snapshot.Flow?.Stage == ClearReturnStage.Returned) {
                if (!ActivateNextDeparture(out clearReturnError)) ShowClearReturn();
                return;
            }
            if (clearReturnSession.Snapshot.Flow?.Outcome != RunReturnOutcome.Cleared && clearReturnSession.Snapshot.Flow != null && !clearReturnSession.HasPendingSave) {
                clearReturnError = null; ShowClearReturn(); return;
            }
            if (nonClearReturnRequest.HasValue) { EndRunWithoutRewards(nonClearReturnRequest.Value); return; }
            if (progressStartupBlocked && clearReturnSession.Ready) clearReturnError = "進行データを読み込めました。ゲームを再起動して再開してください。";
            else if (clearReturnError != null && clearReturnSession.Ready && !clearReturnSession.HasPendingSave) { BeginClearReturn(); return; }
            ShowClearReturn();
            }finally{if(returning&&outsideLandingRoute&&OutsideHubEligible)OpenOutsideExplorationAsync().Forget();}
        }

        private string DepartureQualityError(DungeonChoice choice)
        {
            if(customizationAbilityCatalog==null)return null;
            if(!TryGetCustomizationSources(out var sources,out var error))return error;
            try{var quality=customizationAbilityCatalog.Resolve(sources).RewardQualityBonus;
                return quality>0&&choice.Rewards==null?"ホウシュウシツの5タイがミトウロクです。シヨウ カードホウシュウ（カリ）をエラぶか、シツソウビをハズしてください。":null;
            }catch(System.ArgumentException e){return e.Message;}
        }
        private void StartNextDeparture() => StartNextDepartureWithDeck(null);
        private void StartNextDepartureWithDeck(Deck ownedDeck)
        {
            if(departureQuoteOpen||departureWriting||!clearReturnVisible||clearReturnSession==null||!clearReturnSession.Ready||clearReturnSession.HasPendingSave||progressStartupBlocked)return;
            string parent=clearReturnSession.Snapshot.Flow?.RunId??NextDepartureData.InitialParent;
            if(clearReturnSession.Snapshot.NextDeparture?.ParentRunId==parent){CommitNextDepartureWithDeck(ownedDeck,null);return;}
            if(!DungeonUnlocked(selectedDungeon))return;var choice=dungeonChoices[selectedDungeon];
            var qualityError=DepartureQualityError(choice);if(qualityError!=null){outsideDepartureError=qualityError;ShowDungeonSelection();return;}
            var terms=new DepartureTermsData{DungeonId=choice.Id,DefinitionKey=choice.Key,Cost=DepartureCost(choice.Id),ReturnSettings=ReturnSettings().Copy()};
            // 非表示の互換呼出しは旧無料経路だけ。費用付き出撃を確認なしで通さない。
            if(!isActiveAndEnabled){if(terms.Cost.Currency==0&&terms.Cost.Items.Length==0)CommitNextDepartureWithDeck(ownedDeck,terms);return;}
            EnsureReturnView();var runtime=manager;int index=selectedDungeon;bool selection=dungeonSelectionOpen;var frozenDeck=ownedDeck==null?null:new Deck(ownedDeck.GetAllCards().Select(c=>c.Clone()).ToList());departureQuoteOpen=true;
            bool opened=clearReturnView.ConfirmDepartureCost(terms,choice.Label,()=>clearReturnSession.OutsideInventorySnapshot,approved=>{if(this==null||runtimeReleased||!ReferenceEquals(runtime,manager)||selectedDungeon!=index||dungeonChoices[index].Id!=approved.DungeonId||dungeonChoices[index].Key!=approved.DefinitionKey||(clearReturnSession.Snapshot.Flow?.RunId??NextDepartureData.InitialParent)!=parent)return;CommitNextDepartureWithDeck(frozenDeck,approved);},()=>{if(this!=null&&selection)dungeonSelectionOpen=true;},()=>{if(this!=null)departureQuoteOpen=false;},outsideDungeonSelection?OutsideDepartureDeckDisplay(frozenDeck):null);
            if(!opened)departureQuoteOpen=false;
        }
        private void CommitNextDepartureWithDeck(Deck ownedDeck,DepartureTermsData terms)
        {
            if (progressDialogOpen || exchangeOpen || styleSelectionOpen || departureQuoteOpen || departureWriting || collectionOpen || !clearReturnVisible || progressStartupBlocked || !clearReturnSession.Ready ||
                (!initialHub && clearReturnSession.Snapshot.Flow?.Stage != ClearReturnStage.Returned)) return;
            if(clearReturnSession.Snapshot.NextDeparture?.ParentRunId!=(clearReturnSession.Snapshot.Flow?.RunId??NextDepartureData.InitialParent)){var qualityError=DepartureQualityError(dungeonChoices[selectedDungeon]);if(qualityError!=null){outsideDepartureError=qualityError;ShowDungeonSelection();return;}}
            bool outsideEntryRejected=false;departureWriting = true;dungeonSelectionOpen=false;outsideDungeonSelection=false;ownedDepartureEditing=false;
            try {
                if (clearReturnSession.HasPendingSave) { ShowClearReturn(); return; }
                if (clearReturnSession.Snapshot.NextDeparture?.ParentRunId != (clearReturnSession.Snapshot.Flow?.RunId ?? NextDepartureData.InitialParent)) {
                    var choice = dungeonChoices[selectedDungeon];
                    if (dungeonSelectionEnabled && !DungeonUnlocked(selectedDungeon)) { clearReturnError = "未解放のダンジョンです"; ShowClearReturn(); return; }
                    var style = SelectedStyle;
                    if (style == null || !style.IsUnlocked(clearReturnSession.Snapshot)) { clearReturnError = "未登録または未解放のスタイルです。保存を保持しています。"; ShowClearReturn(); return; }
                    var map = choice.Map();
                    if (choice.Floors == null) map.ValidateFinalFloorForDeparture();
                    Deck deck=ownedDeck;
                    if(deck==null&&clearReturnSession.Snapshot.EquippedDeckId!=null&&!TryResolveSavedDeck(SavedDecks.SingleOrDefault(d=>d.Id==clearReturnSession.Snapshot.EquippedDeckId),out deck,out clearReturnError)){ShowClearReturn();return;}
                    deck=deck??CreateInitialDeck();
                    // 同じ固定カタログで捕捉し、編成枚数だけで定義hashを変更しない。
                    OutsideDepartureVitals outsideEntry=null;
                    if(outsideLandingRoute&&gameSystem?.OutsideExploration.Player!=null){try{outsideEntry=OutsideDepartureVitals.Capture(gameSystem.OutsideExploration.Player,clearReturnSession.Snapshot.ClearedDungeons.Contains(choice.Id));outsideEntry.Runtime=gameSystem.OutsideExploration.CaptureRuntime(memoryCheckpoints?.Definitions);}catch(System.ArgumentException e){outsideDepartureError=e.Message;outsideDungeonSelection=true;outsideEntryRejected=true;return;}}
                    outsideDepartureError=null;
                    var frozen = choice.Floors?.CreateDepartureSession() ?? new DungeonCheckpointSession(choice.Single, new MemoryCheckpointStore(choice.Single));
                    frozen.BindDepartureTerms(terms?.Key());
                    var factory = CreateCoreFactory(rewardChoice:choice);
                    var player = factory.CreatePlayer(ReturnSettings(),clearReturnSession.Snapshot.Level,battleStaggerFrames,playerPoiseRecoveryFrames);
                    player.SetDepartureStyle(style);
                    // 新しい明示試用だけに現行相性を設定し、旧神依/旧保存へ遡及しない。
                    if(style.Id==DepartureStyleDefinition.TrialFire.Id)player.SetElementResistances(ElementAffinity.CreatePlayerBase(ElementType.Fire));
                    ApplyDepartureCustomization(player);
                    outsideEntry?.ApplyToStart(player);
                    factory.CreatePreview(map,player,deck,frozen);
                    var start = frozen.Store.Read();
                    if (!ValidateDeparture(start, choice, out clearReturnError) || !clearReturnSession.PrepareNextDeparture(start, choice.Key,outsideEntry,choice.Id,terms)) {
                        ShowClearReturn(); return;
                    }
                }
                if (!ActivateNextDeparture(out clearReturnError)) ShowClearReturn();
            } catch (System.ArgumentException e) { clearReturnError = e.Message; ShowClearReturn(); }
              catch (System.OverflowException e) { clearReturnError = e.Message; ShowClearReturn(); }
            finally { departureWriting = false;if(outsideEntryRejected)ShowDungeonSelection(); }
        }
        private bool ValidateDeparture(CheckpointDto start, DungeonChoice choice, out string error)
        {
            if (choice.Floors != null) return choice.Floors.TryRestore(new FloorSequenceCheckpointDto {
                RouteId = choice.Floors.RouteId, Revision = choice.Floors.Revision, RouteHash = choice.Floors.RouteHash,
                FloorIndex = 0, State = start }, out _, out error);
            return CheckpointCodec.TryRestore(start, choice.Single, out _, out error);
        }
        private bool ActivateNextDeparture(out string error)
        {
            error = null; var plan = clearReturnSession.Snapshot.NextDeparture;
            var choice = plan == null ? null : dungeonChoices.Concat(knownLegacyDungeons).FirstOrDefault(c => c.Key == plan.DefinitionKey && ValidateDeparture(plan.Start,c,out _));
            if (choice == null || !ValidateDeparture(plan.Start, choice, out error)) {
                error = error ?? "次回出撃の定義が一致しません。既存保存は変更していません。"; return false;
            }
            DungeonBattleManager next; DungeonCheckpointSession session; FloorSequenceSession route = null; FloorSequenceFileStore routeStore = null;
            if (choice.Floors != null) {
                routeStore = new FloorSequenceFileStore(choice.Floors, ActiveCheckpointDirectory, nextDepartureIo);
                if (!routeStore.HasExistingData && !routeStore.TryWrite(new FloorSequenceCheckpointDto {
                    RouteId = choice.Floors.RouteId, Revision = choice.Floors.Revision, RouteHash = choice.Floors.RouteHash,
                    FloorIndex = 0, State = plan.Start }, out error)) return false;
                route = new FloorSequenceSession(choice.Floors, routeStore);
                if (!route.TryLoad(out error) || route.Current.State.Snapshot.RunId != plan.Start.RunId) { error = error ?? "攻略IDが一致しません"; return false; }
                if (route.Current.State.Snapshot.Boundary == CheckpointBoundary.Terminal) { error = "終了済み攻略を上書きしません"; return false; }
                next = CreateFloorManager(route, out session, choice.Floors,choice);
            } else {
                var defs = choice.Single;
                var store = new FileCheckpointStore(defs, ActiveCheckpointDirectory, nextDepartureIo);
                if (!store.HasExistingData && !store.TryWrite(plan.Start, out error)) return false;
                var saved = store.Read(); if (saved == null || saved.RunId != plan.Start.RunId) { error = store.ReadError ?? "攻略IDが一致しません"; return false; }
                session = new DungeonCheckpointSession(defs, store);
                if (!CreateCoreFactory(rewardChoice:choice).TryRestore(session,out next,out error)) return false;
            }
            // 新攻略の保存と復元が成功してから、旧帰還画面・モデルを交換する。
            if (manager.CurrentPhase != GamePhase.DungeonCleared && manager.CurrentPhase != GamePhase.GameOver) manager.SuspendForCheckpoint();
            floorDefinitions = choice.Floors; nextDepartureDefinitions = choice.Single; selectedDungeon = System.Math.Max(0,dungeonChoices.IndexOf(choice));
            initialHub = false; dungeonSelectionOpen = false; floorSession = route; floorStore = routeStore; CurrentFloorIndex = route?.Current.FloorIndex ?? 0; floorSwapPending = false;
            clearReturnVisible = false; clearReturnError = null; nonClearReturnRequest = null; if(clearReturnView!=null)clearReturnView.Hide(); SetCheckpointPanelVisible(false);
            ReplaceManager(next, session); return true;
        }

        private CancellationTokenSource transitionCts;
        [SerializeField, Min(0)] private int currencyPerEnemy = 10;
        private GameObject currencyOverlay;
        private GameObject itemRewardOverlay;
        private Text itemRewardText;
        private UniTaskCompletionSource<bool> itemRewardChoice;
        private Text currencyRewardText, currencyBalanceText;
        private Button receiveCurrencyButton;
        private MenuPadScope resourceRewardMenu;
        private MenuPadScope systemMenu;private Transform systemMenuRoot;private string pauseFocus="ResumeButton";
        private void RefreshSystemMenu()
        {
            if(gameSystem!=null&&progressDialogOpen){systemMenu?.Suspend();systemMenuRoot=null;return;}
            if(gameSystem!=null&&managedPauseView?.BlocksInput==true){if(systemMenuRoot==pauseOverlay?.transform&&systemMenu?.FocusName!=null)pauseFocus=systemMenu.FocusName;systemMenu?.Suspend();systemMenuRoot=null;return;}
            GameObject root=null;string preferred=null;System.Action cancel=null;
            if(checkpointOverlay!=null&&checkpointOverlay.activeInHierarchy){root=checkpointOverlay;preferred=checkpointReturnFocus??(manager.Dungeon.IsCheckpointBlocked?"RetryCheckpointButton":"ContinueCheckpointButton");checkpointReturnFocus=null;}
            else if(pauseOverlay!=null&&pauseOverlay.activeInHierarchy&&IsUserPaused){root=pauseOverlay;preferred=managedPauseView?.TakeRestoredFocus()??pauseFocus;pauseFocus=preferred;cancel=ResumeFromPauseUi;}
            var next=root!=null?root.transform:null;
            if(next!=systemMenuRoot){if(pauseOverlay!=null&&systemMenuRoot==pauseOverlay.transform&&systemMenu?.FocusName!=null)pauseFocus=systemMenu.FocusName;systemMenu?.Suspend();systemMenuRoot=next;if(next!=null){if(systemMenu==null)systemMenu=new MenuPadScope(()=>MenuPadScope.IsTopmost(systemMenuRoot),()=>systemMenuRoot==checkpointOverlay?.transform?new[]{newGameButton}:System.Array.Empty<Button>());systemMenu.NavigationResolver=next==pauseOverlay?.transform&&OutsideRouteBusy&&managedPauseView!=null?(System.Func<Selectable,Vector2,Selectable>)managedPauseView.FindNavigation:null;systemMenu.Bind(next,preferred,cancel);}}
            systemMenu?.Tick();
        }
        private Transform resourceRewardRoot;
        private Olca.Presentation.Management.ViewManager resourceRewardViews;
        private Olca.Presentation.Management.ManagedScreenContext resourceRewardContext;
        private readonly System.Collections.Generic.Dictionary<GameObject,Olca.Presentation.Management.ManagedScreenContext> resourceRewardContexts=new System.Collections.Generic.Dictionary<GameObject,Olca.Presentation.Management.ManagedScreenContext>();
        private UniTaskCompletionSource<bool> activeResourceRewardChoice;
        private void RegisterResourceRewardViews()
        {
            resourceRewardViews=gameSystem?.Views.GetLayer("resource-reward");
            RegisterResourceRewardView(true);RegisterResourceRewardView(false);
        }
        private void RegisterResourceRewardView(bool currency)
        {
            hostPanels.Register(currency?"currency":"item","resource-reward",()=>{
                var panel=panelFactory.Reward(currency,out var text,out var receive,true);
                if(currency){currencyOverlay=panel;currencyRewardText=text;receiveCurrencyButton=receive;}else{itemRewardOverlay=panel;itemRewardText=text;}return panel;
            },(go,context)=>{if(!CustomizationUiLive)throw new System.OperationCanceledException();resourceRewardContexts[go]=context;go.SetActive(true);go.transform.SetAsLastSibling();},HideResourceReward);
        }
        private void HideResourceReward(GameObject panel)
        {
            if(panel!=null&&resourceRewardContexts.TryGetValue(panel,out var hiddenContext)){resourceRewardContexts.Remove(panel);hiddenContext.NotifyHidden();}
            if(resourceRewardRoot==null||panel==null||resourceRewardRoot==panel.transform){
                resourceRewardContext=null;
                var closingChoice=activeResourceRewardChoice;activeResourceRewardChoice=null;
                resourceRewardMenu?.Suspend();resourceRewardRoot=null;closingChoice?.TrySetCanceled();
            }
            if(panel!=null){var selected=UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;if(selected!=null&&selected.transform.IsChildOf(panel.transform))UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);panel.SetActive(false);}
        }
        private void CloseResourceReward(GameObject panel,UniTaskCompletionSource<bool> choice=null)
        {
            if(choice!=null&&!ReferenceEquals(activeResourceRewardChoice,choice))return;
            if(resourceRewardViews!=null&&resourceRewardContext?.IsCurrent==true)resourceRewardViews.CloseCurrent();else HideResourceReward(panel);
        }
        private void BindResourceReward(GameObject root,string preferred,UniTaskCompletionSource<bool> choice,CancellationToken cancellation)
        {
            if(resourceRewardViews!=null){var request=resourceRewardViews.ShowAsync(root==currencyOverlay?"currency":"item",cancellation);if(!request.IsCompleted||!request.Result.Succeeded)throw new System.OperationCanceledException(cancellation);}
            else{root.SetActive(true);root.transform.SetAsLastSibling();}
            resourceRewardRoot=root.transform;activeResourceRewardChoice=choice;resourceRewardContexts.TryGetValue(root,out resourceRewardContext);var context=resourceRewardContext;
            bool Live()=>CustomizationUiLive&&!cancellation.IsCancellationRequested&&!GameplayPause.InputBlocked&&root!=null&&root.activeInHierarchy&&ReferenceEquals(activeResourceRewardChoice,choice)&&(resourceRewardViews==null||ReferenceEquals(resourceRewardContext,context)&&context?.IsCurrent==true&&!context.DialogBlocksInput);
            void Select(bool receive){if(Live())choice.TrySetResult(receive);}
            foreach(var button in root.GetComponentsInChildren<Button>(true)){
                // 過去に捕捉されたUnityEventも次の待機先を参照しない。音の既存経路を同じ操作に結ぶ。
                button.onClick=new Button.ButtonClickedEvent();var captured=button;
                button.onClick.AddListener(()=>{if(!Live()||captured==null||!captured.IsInteractable())return;gameplayAudio?.PlayEffect(UiFeedbackSounds.ForButton(captured.name,uiEffect));if(captured.name.StartsWith("Pause"))SetUserPaused(true);else Select(captured.name.StartsWith("Receive"));});
            }
            if(resourceRewardMenu==null)resourceRewardMenu=new MenuPadScope(()=>!GameplayPause.InputBlocked&&resourceRewardRoot!=null&&MenuPadScope.IsTopmost(resourceRewardRoot)&&(resourceRewardContext==null||resourceRewardContext.IsCurrent&&!resourceRewardContext.DialogBlocksInput));
            resourceRewardMenu.Bind(root.transform,preferred,()=>Select(false));
        }
        private UniTaskCompletionSource<bool> currencyChoice;
        private long? pendingBattleElapsedFrames;
        private Olca.Core.Logic.Battle.BattleEvaluationResult pendingBattleEvaluation;
        private IReadOnlyList<Card> pendingCardChoices; // カード報酬フロー用

        // 未設定だった旧既定マップも、同じ配置で検証してから再開する。
        private DungeonConfig CreateDefaultDungeon(bool legacy = false)
        {
            var map=CreateDefaultDungeonWithoutTerrain(legacy);
            if(legacy)return map;
            var first=map.MapCells.FirstOrDefault(c=>c.Type==CellType.Enemy);
            if(first==null)return map;
            int ice=first.Index+6;
            if(ice+1>=map.TotalCellCount-1||Enumerable.Range(ice,2).Any(i=>map.MapCells[i].Type!=CellType.Empty||map.Visits.Any(v=>v.Cell==i)))return map;
            // 回復イベントの後に、属性/被害の新定義が不要な既存氷だけを登録する。
            return new DungeonConfig(map.DungeonId,map.DungeonName,map.TotalCellCount,map.MapCells,map.InitialDeckSize,
                map.Visits,map.StrongEnemyCells,map.ItemRewards,map.ItemRewardChance,
                new[]{new ExplorationTerrainCell(ice,PanelType.Ice),new ExplorationTerrainCell(ice+1,PanelType.Ice)});
        }
        private DungeonConfig CreateDefaultDungeonWithoutTerrain(bool legacy = false)
        {
            var map = CreateDefaultDungeonWithoutItemRewards(legacy);
            if (legacy) return map;
            var first = map.MapCells.FirstOrDefault(c => c.Type == CellType.Enemy && c.Enemy.EnemyId != "boss");
            if (first == null) return map;
            // 既存敵を強敵枠へ登録する。HP/AIは変更せず、回復量は既存Healを共用する。
            var heal = CreateCardFactory().CreateById(SimpleCardFactory.Heal);
            return new DungeonConfig(map.DungeonId, map.DungeonName, map.TotalCellCount, map.MapCells,
                map.InitialDeckSize, map.Visits, new[] { first.Index },
                new[] { new ItemRewardEntry(new FieldItem(heal.Id, heal.Name, heal.Power), 1) }, 100);
        }
        private DungeonConfig CreateDefaultDungeonWithoutItemRewards(bool legacy = false)
        {
            var map=CreateDefaultDungeonVisits(legacy,false);if(legacy||map.Visits.Count==0)return map;
            var first=map.MapCells.FirstOrDefault(c=>c.Type==CellType.Enemy);if(first==null)return map;
            int cell=first.Index+1;if(cell>=map.TotalCellCount-1||map.MapCells[cell].Type!=CellType.Empty)return map;
            var heal=CreateCardFactory().CreateById(SimpleCardFactory.Heal);var cells=new List<MapCell>(map.MapCells);
            cells[cell]=new MapCell(cell,new FieldItem(heal.Id,heal.Name,heal.Power));
            return new DungeonConfig(map.DungeonId,map.DungeonName,map.TotalCellCount,cells,map.InitialDeckSize,map.Visits);
        }
        private DungeonConfig CreateDefaultDungeonVisits(bool legacy, bool withoutRemoval)
        {
            var map=CreateDefaultDungeonWithoutVisits(legacy);if(legacy)return map;
            var first=map.MapCells.FirstOrDefault(c=>c.Type==CellType.Enemy);if(first==null)return map;
            int shop=first.Index+2, recovery=first.Index+4;
            if(recovery>=map.TotalCellCount-1||map.MapCells[shop].Type!=CellType.Empty||map.MapCells[recovery].Type!=CellType.Empty)return map;
            var factory=CreateCardFactory();
            var products=new List<DungeonVisitOption>{
                new DungeonVisitOption("sword",10,factory.CreateById(SimpleCardFactory.Sword)),
                new DungeonVisitOption("bomb",10,factory.CreateById(SimpleCardFactory.Bomb)),
                new DungeonVisitOption("heal",10,factory.CreateById(SimpleCardFactory.Heal))};
            if(!withoutRemoval)products.Add(new DungeonVisitOption("remove-one",10,removeCount:1));
            var visits=new[]{new DungeonVisitDefinition(shop,true,products,withoutRemoval?2:3),
                new DungeonVisitDefinition(recovery,false,new[]{new DungeonVisitOption("recover",0,heal:factory.CreateById(SimpleCardFactory.Heal).Power)},1)};
            return new DungeonConfig(map.DungeonId,map.DungeonName,map.TotalCellCount,map.MapCells,map.InitialDeckSize,visits);
        }
        private DungeonConfig CreateDefaultDungeonWithoutVisits(bool legacy = false)
            => DungeonConfig.CreateTestDungeon(dungeonCellCount, enemySpacing, firstEnemyCell,
                enemyPoise: legacy ? null : new EnemyPoiseDefinition(normalEnemyPoise, battleStaggerFrames, enemyPoiseRecoveryFrames),
                bossPoise: legacy ? null : new EnemyPoiseDefinition(bossEnemyPoise, battleStaggerFrames, enemyPoiseRecoveryFrames));
        private CheckpointDefinitions CreateSingleDefinitions(DungeonConfig map,Deck deck)
        {
            var defs=DungeonCheckpointSession.CreateDefault(map,deck).Definitions;
            var hashes=new HashSet<string>(defs.CollectionDefinitions.Select(CollectionDisplay.DefinitionHash));
            // 新4品は新しい編成だけへ登録。旧ルート全体のcatalog hashを増分だけで変更しない。
            bool initialV1=deck.GetAllCards().Any(c=>TrialInitialCardDefinitions.IsId(c.Id))||clearReturnSession?.Snapshot?.Owned.Any(o=>TrialInitialCardDefinitions.IsId(o.Id)&&o.DefinitionHash==CollectionDisplay.DefinitionHash(TrialInitialCardDefinitions.Create(o.Id)))==true;
            foreach(var card in CreateCardFactory().CollectionCards.Where(c=>initialV1||!TrialInitialCardDefinitions.IsId(c.Id))){var hash=CollectionDisplay.DefinitionHash(card);if(hashes.Add(hash))defs.RegisterCard("product/catalog/v1/"+hash,card);}
            return defs;
        }
        private readonly List<DungeonChoice> knownLegacyDungeons=new List<DungeonChoice>();
        private void RegisterLegacyDeparture(Deck initialDeck)
        {
            var plan=clearReturnSession.Snapshot.NextDeparture;if(plan==null||configuredDungeon!=null||floorDefinitions!=null)return;
            foreach(var map in new[]{CreateDefaultDungeonWithoutTerrain(),CreateDefaultDungeonWithoutItemRewards(),CreateDefaultDungeonVisits(false,false),CreateDefaultDungeonVisits(false,true),CreateDefaultDungeonWithoutVisits(),CreateDefaultDungeonWithoutVisits(true)})
                foreach(var deck in new[]{initialDeck,CreateDepartureDeck(true)}) {
                    var defs=CreateSingleDefinitions(map,deck);
                    if(plan.DefinitionKey==defs.MapHash&&!knownLegacyDungeons.Any(c=>c.Key==defs.MapHash)&&CheckpointCodec.TryRestore(plan.Start,defs,out _,out _))
                        knownLegacyDungeons.Add(new DungeonChoice{Single=defs});
                }
        }

        private bool resumeCheckpointAtStartup;
        // Titleで明示した再開要求だけを渡す。互換Sceneの直接起動は選択画面を維持する。
        public void ConfigureStartupCheckpointResume()
        {
            if (runtimeStarting || runtimeStarted || manager != null) throw new System.InvalidOperationException("起動後は再開要求を変更できません");
            resumeCheckpointAtStartup = true;
        }
        private void ResumeRequestedStartupCheckpoint()
        {
            bool requested = resumeCheckpointAtStartup; resumeCheckpointAtStartup = false;
            // 帰還報酬や未完の保存は既存の専用導線を優先し、再開失敗も既存UIで止める。
            if (!requested || !awaitingCheckpointChoice || progressStartupBlocked || clearReturnVisible || HasIncompleteReturn || manager.Dungeon.IsCheckpointBlocked) return;
            ContinueCheckpointFromUi();
        }

        public void StartManagedHost(Olca.Application.Management.GameSystem services)
        {
            if(runtimeReleased)throw new System.InvalidOperationException("終了済みhostは再起動できません");
            if(!UnityEngine.Application.isPlaying||!isActiveAndEnabled)throw new System.InvalidOperationException("ホストを有効にしてから起動してください");
            if(!ReferenceEquals(configuredGameSystem,services))ConfigureGameSystem(services);
            Start();
        }
        private bool runtimeStarting, runtimeStarted;
        private void Start()
        {
            if (runtimeStarting || runtimeStarted) return;
            runtimeStarting = true;
            try { InitializeRuntime(); runtimeStarted = true; }
            catch { RollbackRuntimeInitialization(); throw; }
            finally { runtimeStarting = false; }
        }
        private void RollbackRuntimeInitialization()
        {
            transitionCts?.Cancel(); transitionCts?.Dispose(); transitionCts = null;
            battleSession?.Detach(); battleSession = null;
            if (manager != null) { UnbindManagerEvents(manager); manager.SuspendForCheckpoint(); }
            CancelExplorationResume(); CancelOutcomePresentation(); FinishDialogue(interrupt:true);
            if (IsUserPaused) ApplyUserPauseImmediate(false);
            systemMenu?.Dispose(); systemMenu = null; systemMenuRoot = null;
            resourceRewardMenu?.Dispose(); resourceRewardMenu = null; resourceRewardRoot = null;
            combatFeedbackAudio?.Dispose(); combatFeedbackAudio = null;
            if (gameSystemSession == null) gameplayAudio?.Dispose();
            ReleasePresentationBindings();
            runtimeSession?.ReturnLoopForInitializationRetry();runtimeSession=null;
            gameSystemSession?.Dispose(); gameSystemSession = null; gameSystem = null; gameplayAudio = null;
            if (inputProvider != null) inputProvider.OnGamepadDisconnected -= OnGamepadDisconnected;
            inputProvider?.Dispose(); inputProvider = null;
            gamepadVibration?.Dispose(); gamepadVibration = null;
            if (!managedUiContent && pauseCanvas != null) { pauseCanvas.SetActive(false); if (UnityEngine.Application.isPlaying) Destroy(pauseCanvas); else DestroyImmediate(pauseCanvas); }
            if(progressActionDialog!=null)progressActionDialog.Abort();if(retreatDialog!=null)retreatDialog.Abort();progressActionDialog=null;progressOperations=null;retreatDialog=null;checkpointViews=null;managedCheckpointView=null;
            pauseViewRegistered=false;pauseViews=null;managedPauseView=null;
            pauseCanvas = null; manager = null; memoryCheckpoints = null; floorSession = null; floorStore = null; clearReturnSession = null;
            pendingCardChoices = null; automaticPauseOwner = null; logicalLoop.StartNewTimeline();
        }
        private void InitializeRuntime()
        {
            // 検証時はPlay再読込で設定先が失われたら、保存処理を生成する前に停止する。
            ValidationStorageGuard.RequireEditorStartup(gameplaySettingsDirectoryOverride, CheckpointDirectory, ProgressDirectory, validationStorageRequired);
            if (commonHitInvincibilityMs <= 0 || (long)commonHitInvincibilityMs * 60 <= (long)battleStaggerFrames * 1000)
                throw new System.ArgumentOutOfRangeException(nameof(commonHitInvincibilityMs), "被弾無敵は共通のけぞり時間より長く設定してください");
            ReturnSettings().Validate();
            gameSystem = configuredGameSystem ?? (UnityEngine.Application.isPlaying ? Olca.Application.Management.GameSystemRoot.Ensure().Services : null);
            if (gameSystem != null) gameSystemSession = gameSystem.BeginSession(this,
                gameplaySettingsDirectoryOverride ?? System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"Olca","settings"), CheckpointDirectory, ProgressDirectory);
            runtimeSession = new Olca.Application.Management.GameplayRuntimeSession(this,logicalLoop);
            gameSystemSession?.AdoptRuntime(runtimeSession);
            if(gameSystem!=null)PrepareWorldPresentation(gameSystem);
            if(managedWorldPresentation!=null&&managedCameraBinding==null){
                var legacyCameras=gameObject.scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<Camera>(true)).ToArray();
                if(legacyCameras.Length!=1)throw new System.InvalidOperationException("互換カメラは1つ必要です");
                managedWorldPresentation.ConfigureCamera(legacyCameras[0]);
            }
            PrepareGameplayHud();
            PrepareBattlePresentation();
            PrepareCardRewardPresentation();
            clearReturnStore = clearReturnStore ?? gameSystemSession?.Storage.Progress ?? new ClearReturnFileStore(ProgressDirectory);
            clearReturnSession = new ClearReturnSession(clearReturnStore, new SimpleFusionRecipeProvider(CreateCardFactory()).CollectionRecipes, CreateCardFactory().CollectionCards, isCustomizationRunActive: () => manager != null && !clearReturnVisible);
            RegisterTrialCustomizationDefaults();
            progressStartupBlocked = !clearReturnSession.Ready;
            int persistentLevel = clearReturnSession.Snapshot?.Level ?? 1;
            runtimeSession.Initialize(simulationSeed);
            randomProvider = runtimeSession.Random; logger = runtimeSession.Logger; inputProvider = runtimeSession.Input;
            gamepadVibration=new GamepadVibrationAdapter();
            vibrationSettings=new GamepadVibrationSettingsStore(gameplaySettingsDirectoryOverride??System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"Olca","settings"));
            vibrationSettings.TryRead(out gamepadVibrationEnabled,out vibrationSettingsError);gamepadVibration.Enabled=gamepadVibrationEnabled;
            inputProvider.GamepadGameplayActive=()=>(pairBinding445?.IsOpen==true&&!pairPaused445&&applicationFocused)||(outsideExploration?.IsOpen==true&&CustomizationUiLive&&!IsUserPaused&&!GameplayPause.InputBlocked&&!DialogueOpen&&gameSystem.Dialogs.ActiveCount==0)||(manager!=null&&!clearReturnVisible&&!DialogueOpen&&!IsUserPaused&&!awaitingCheckpointChoice&&!manager.Dungeon.IsCheckpointBlocked&&manager.Dungeon.ActiveVisit==null&&
                (manager.CurrentPhase==GamePhase.Dungeon||manager.CurrentPhase==GamePhase.Battle&&battleFieldReady&&!manager.CurrentBattle.IsPaused));
            inputProvider.OutsidePcWheelInputOwned=()=>outsideWheelInputOwner==OutsideWheelInputOwner.Pc&&outsideWheel?.IsOpen==true&&outsideExploration?.IsOpen==true;
            inputProvider.OutsidePadWheelInputOwned=()=>outsideWheelInputOwner==OutsideWheelInputOwner.Pad&&outsideWheel?.IsOpen==true&&outsideExploration?.IsOpen==true;
            inputProvider.GamepadContext=()=>OutsideRouteBusy?"outside":manager?.CurrentPhase==GamePhase.Dungeon?"exploration":"battle";
            inputProvider.GamepadPauseAvailable=()=>(pairBinding445?.IsOpen==true)||manager!=null&&(!IsUserPaused||IsExplorationResumeCounting)&&((outsideExploration?.IsOpen==true&&gameSystem.Dialogs.ActiveCount==0)||(!clearReturnVisible&&!DialogueOpen&&!awaitingCheckpointChoice&&!manager.Dungeon.IsCheckpointBlocked&&manager.Dungeon.ActiveVisit==null&&(manager.CurrentPhase==GamePhase.Dungeon||manager.CurrentPhase==GamePhase.Battle&&!manager.CurrentBattle.CustomScreen.IsOpen)));
            gamepadSettings=gameSystemSession?.Storage.Gamepad ?? new GamepadBindingFileStore(gameplaySettingsDirectoryOverride??System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"Olca","settings"));
            inputProvider.TryRestoreGamepadProfile(UnityInputProvider.CreateDefaultGamepadProfile(),out _);
            if(gamepadSettings.TryRead(out var padProfile,out var padError))inputProvider.TryRestoreGamepadProfile(padProfile,out padError);GameplayGamepadSettingsError=padError;
            keyboardSettings = gameSystemSession?.Storage.Keyboard ?? new KeyboardBindingFileStore(gameplaySettingsDirectoryOverride ?? System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"Olca","settings"));
            transformationSettings=new TransformationPresentationFileStore(gameplaySettingsDirectoryOverride??System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"Olca","settings"));
            transformationSettings.TryRead(out shortTransformationPresentation,out transformationSettingsError);
            dialogueSettings=new DialogueTextSettingsStore(gameplaySettingsDirectoryOverride??System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"Olca","settings"));dialogueSettings.TryRead(out dialogueSpeed,out dialogueSettingsError);
            audioSettingsStore=gameSystemSession?.Storage.Audio ?? new AudioVolumeFileStore(gameplaySettingsDirectoryOverride??System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"Olca","settings"));
            audioSettingsStore.TryRead(out audioVolumes,out var audioError);GameplayAudioSettingsError=audioError;
            gameplayAudio=gameSystem != null ? gameSystem.Sounds.BeginSession(this,audioVolumes) : new GameplayAudioRouter(transform);combatFeedbackAudio=new CombatFeedbackAudio(transform,gameplayAudio);gameplayAudio.Apply(audioVolumes);gameplayAudio.SetPaused(IsUserPaused||!isActiveAndEnabled);gameplayAudio.PlayBgm(PlaceholderBgm.Exploration(dungeonBgm));
            if (keyboardSettings.TryRead(out var profile, out var settingsError)) inputProvider.TryRestoreKeyboardProfile(profile, out settingsError);
            GameplayKeyboardSettingsError = settingsError;
            if (settingsError != null) logger.LogWarning(settingsError);
            inputProvider.OnGamepadDisconnected += OnGamepadDisconnected;
            inputProvider.StartEventCapture();
            customScreenView?.ConfigureLogicalConfirmation(logicalLoop.QueueTimestampedCommand, () => inputProvider.PointerClickTimestamp);

            dungeonSelectionEnabled |= configuredDungeon == null && floorDefinitions == null;
            var savedPlan = clearReturnSession.Snapshot?.NextDeparture;
            if (dungeonChoices != null && savedPlan != null) {
                int found = dungeonChoices.FindIndex(c => c.Key == savedPlan.DefinitionKey);
                if (found >= 0) { selectedDungeon = found; floorDefinitions = dungeonChoices[found].Floors; }
            }
            var dungeonConfig = floorDefinitions?.CreateInitialMap(0) ?? configuredDungeon ?? CreateDefaultDungeon();
            ConfigureDefaultTrialEnemyAI();
            var coreFactory = CreateCoreFactory();
            var playerCharacter = coreFactory.CreatePlayer(ReturnSettings(),persistentLevel,battleStaggerFrames,playerPoiseRecoveryFrames);
            var processing = coreFactory.CreateProcessing();
            var cardFactory = processing.Cards;

            var initialDeck = CreateInitialDeck();
            CheckpointDefinitions preparedSingle=null;
            // 保存ストアを選ぶ前に全候補を登録する。旧Singleを階層列で包み直さない。
            if(dungeonChoices==null&&configuredDungeon==null&&floorDefinitions==null&&configuredDepartureDeck==null){
                preparedSingle=CreateSingleDefinitions(dungeonConfig,initialDeck);
                var trial=Olca.Application.Management.DungeonCoreFactory.CreateTrialRoute(preparedSingle,cardFactory,
                    new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames),
                    new EnemyPoiseDefinition(bossEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames));
                var cardTrial=Olca.Application.Management.DungeonCoreFactory.CreateTrialCardRoute(preparedSingle,cardFactory,
                    new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames),
                    new EnemyPoiseDefinition(bossEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames));
                var rewardTrial=Olca.Application.Management.DungeonCoreFactory.CreateTrialRewardRoute(preparedSingle,cardFactory,
                    new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames),
                    new EnemyPoiseDefinition(bossEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames));
                var shopTrial=Olca.Application.Management.DungeonCoreFactory.CreateTrialShopRoute(preparedSingle,cardFactory,
                    new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames),
                    new EnemyPoiseDefinition(bossEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames));
                dungeonChoices=new List<DungeonChoice>{new DungeonChoice{Single=preparedSingle},new DungeonChoice{Floors=trial,DisplayName="シヨウ 2カイソウ（カリ）"},new DungeonChoice{Floors=cardTrial,DisplayName="シヨウ テキカード（カリ）"},new DungeonChoice{Floors=rewardTrial,DisplayName="シヨウ カードホウシュウ（カリ）",Rewards=Olca.Application.Management.DungeonCoreFactory.CreateTrialRewardProvider(cardFactory)},new DungeonChoice{Floors=shopTrial,DisplayName="シヨウ ショップ（カリ）"},new DungeonChoice{Floors=Olca.Application.Management.DungeonCoreFactory.CreateTrialStatusRoute(preparedSingle,cardFactory,new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames),new EnemyPoiseDefinition(bossEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames)),DisplayName="シヨウ ジョウタイイジョウ（カリ）"},new DungeonChoice{Floors=Olca.Application.Management.DungeonCoreFactory.CreateTrialFloatRoute(preparedSingle,cardFactory,new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames),new EnemyPoiseDefinition(bossEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames)),DisplayName="シヨウ フロート・チケイ（カリ）"},new DungeonChoice{Floors=Olca.Application.Management.DungeonCoreFactory.CreateTrialCarryStatusRoute(preparedSingle,cardFactory,new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames),new EnemyPoiseDefinition(bossEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames)),DisplayName="シヨウ ジョウタイモチコシ（カリ）"}};
                dungeonChoices.Add(new DungeonChoice{Floors=Olca.Application.Management.DungeonCoreFactory.CreateTrialArcherRoute(preparedSingle,cardFactory,new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames),new EnemyPoiseDefinition(bossEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames)),DisplayName="シヨウ ユミテキ（カリ・ニンイ）"});
                dungeonChoices.Add(new DungeonChoice{Floors=Olca.Application.Management.DungeonCoreFactory.CreateTrialStepArcherRoute(preparedSingle,cardFactory,new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames),new EnemyPoiseDefinition(bossEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames)),DisplayName="シヨウ ユミ・マアイ（カリ・ニンイ）"});
                dungeonChoices.Add(new DungeonChoice{Floors=Olca.Application.Management.DungeonCoreFactory.CreateTrialPairRoute447(preparedSingle,cardFactory,new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames)),DisplayName="シヨウ ユミ・ソード（カリ・ニンイ）"});
                dungeonChoices.Add(new DungeonChoice{Floors=Olca.Application.Management.DungeonCoreFactory.CreateTrialFlying455(preparedSingle,cardFactory,new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames)),DisplayName="シヨウ ヒコウ・チャクチ（カリ・ニンイ）"});
                dungeonChoices.Add(new DungeonChoice{Floors=Olca.Application.Management.DungeonCoreFactory.CreateTrialSequence456(preparedSingle,cardFactory,new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames)),DisplayName="シヨウ レンセン・ヒコウ（カリ・ニンイ）"});
                dungeonChoices.Add(new DungeonChoice{Floors=Olca.Application.Management.DungeonCoreFactory.CreateTrialMixed462(preparedSingle,cardFactory,new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames)),DisplayName="シヨウ ヨミアイ・ニタイ（カリ・ニンイ）"});
                dungeonChoices.Add(new DungeonChoice{Floors=Olca.Application.Management.DungeonCoreFactory.CreateTrialMortar473(preparedSingle,cardFactory,new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames)),DisplayName="シヨウ ニレン・ホウダイ（カリ・ニンイ）"});
                dungeonChoices.Add(new DungeonChoice{Floors=Olca.Application.Management.DungeonCoreFactory.CreateTrialCrossfire477(preparedSingle,cardFactory,new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames)),DisplayName="シヨウ ニレン・ゼンエイ（カリ・ニンイ）"});
                dungeonChoices.Add(new DungeonChoice{Floors=Olca.Application.Management.DungeonCoreFactory.CreateTrialGuard488(preparedSingle,cardFactory,new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames)),DisplayName="シヨウ タテ・スキ（カリ・ニンイ）"});
                dungeonChoices.Add(new DungeonChoice{Floors=Olca.Application.Management.DungeonCoreFactory.CreateTrialSlimePulse503(preparedSingle,cardFactory,new EnemyPoiseDefinition(normalEnemyPoise,battleStaggerFrames,enemyPoiseRecoveryFrames)),DisplayName="シヨウ スライム・ハンイ（カリ・ニンイ）"});
                var selected=savedPlan==null?null:dungeonChoices.FirstOrDefault(c=>c.Key==savedPlan.DefinitionKey);
                if(selected?.Floors!=null){floorDefinitions=selected.Floors;dungeonConfig=floorDefinitions.CreateInitialMap(0);selectedDungeon=dungeonChoices.IndexOf(selected);}

            }
            RegisterLegacyDeparture(initialDeck);
            if(preparedSingle!=null){
                if(savedPlan!=null&&!dungeonChoices.Concat(knownLegacyDungeons).Any(c=>c.Key==savedPlan.DefinitionKey&&ValidateDeparture(savedPlan.Start,c,out _))){progressStartupBlocked=true;clearReturnError="シュツゲキケイカクのテイギがイッチしません。キゾンデータはヘンコウしていません。";}
                if(savedPlan==null){bool unclaimed;string routeError;if(!FloorSequenceFileStore.TryFindUnclaimedRunFloors(ProgressCheckpointRoot,clearReturnSession.Snapshot.Receipts.Select(v=>v.RunId),out unclaimed,out routeError)||unclaimed){progressStartupBlocked=true;clearReturnError=routeError??"カイソウのホゾンにタイオウするシュツゲキケイカクがありません。キゾンデータはヘンコウしていません。";}}
            }
            if (floorDefinitions != null)
            {
                floorStore = new FloorSequenceFileStore(floorDefinitions, ActiveCheckpointDirectory);
                floorSession = new FloorSequenceSession(floorDefinitions, floorStore);
                memoryCheckpoints = floorDefinitions.CreateCheckpointSession(0, floorSession);
                awaitingCheckpointChoice = floorStore.HasExistingData;
            }
            else
            {
                var definitions = preparedSingle ?? CreateSingleDefinitions(dungeonConfig, initialDeck);
                nextDepartureDefinitions = definitions; // 旧攻略の再開定義と、新規出撃の現在定義を分ける。
                var store = new FileCheckpointStore(definitions, ActiveCheckpointDirectory);
                if (store.HasExistingData && store.Read() == null)
                {
                    // マップ/カードそれぞれの既知の旧定義だけを完全検証する。保存は書き換えない。
                    var maps = configuredDungeon == null
                        ? new[] { dungeonConfig, CreateDefaultDungeonWithoutTerrain(), CreateDefaultDungeonWithoutItemRewards(), CreateDefaultDungeonVisits(false,false), CreateDefaultDungeonVisits(false,true), CreateDefaultDungeonWithoutVisits(), CreateDefaultDungeonWithoutVisits(true) } : new[] { dungeonConfig };
                    var decks = new[] { initialDeck, CreateDepartureDeck(legacyPoise: true) };
                    bool matched = false;
                    foreach (var map in maps)
                    {
                        foreach (var deck in decks)
                        {
                            var candidate = CreateSingleDefinitions(map, deck);
                            var candidateStore = new FileCheckpointStore(candidate, ActiveCheckpointDirectory);
                            if (candidateStore.Read() == null) continue;
                            dungeonConfig = map; initialDeck = deck; definitions = candidate; store = candidateStore;
                            matched = true; break;
                        }
                        if (matched) break;
                    }
                }
                memoryCheckpoints = new DungeonCheckpointSession(definitions, store);
                awaitingCheckpointChoice = store.HasExistingData;
                // 旧保存には新規出撃条件を遡及適用しない。
                if (!awaitingCheckpointChoice) dungeonConfig.ValidateFinalFloorForDeparture();
            }
            // 通常の新規開始だけに配布。空の旧進行/既存攻略/外部fixtureへ遡及しない。
            if (configuredDungeon == null && floorDefinitions == null && configuredDepartureDeck == null &&
                !awaitingCheckpointChoice && clearReturnSession.Ready && clearReturnStore is INewClearReturnStore fresh && fresh.IsNewProfile)
            {
                initialDeck = cardFactory.CreateStarterDeck();
                clearReturnSession.InitializeStarter(initialDeck.GetAllCards());
            }
            if (dungeonChoices == null) dungeonChoices = new List<DungeonChoice> { new DungeonChoice { Floors = floorDefinitions, Single = nextDepartureDefinitions } };
            initialHub = dungeonSelectionEnabled && clearReturnSession.Ready && clearReturnSession.Snapshot.Flow == null &&
                savedPlan == null && !awaitingCheckpointChoice;
            bool waitingReturn=clearReturnSession.Snapshot?.Flow?.Stage==ClearReturnStage.Returned&&(clearReturnSession.Snapshot.NextDeparture==null||outsideLandingRoute&&!HasPreparedOutsideDeparture);
            if(outsideLandingRoute&&clearReturnSession.Ready)gameSystem?.OutsideExploration.ClassifyStartupRestore(
                (initialHub||waitingReturn)&&!HasPreparedOutsideDeparture&&!HasIncompleteReturn&&!progressStartupBlocked&&!clearReturnSession.HasPendingSave&&clearReturnSession.Snapshot.OutsidePlayerSave!=null);
            // 既存攻略は保存済み能力を復元する。現在の製品登録を遡及適用しない。
            if(!awaitingCheckpointChoice&&savedPlan==null&&!waitingReturn&&!HasIncompleteReturn&&!progressStartupBlocked){
                try{ApplyDepartureCustomization(playerCharacter);}catch(System.ArgumentException e){progressStartupBlocked=true;clearReturnError=e.Message;}
            }
            var launchFactory = CreateCoreFactory(waitingReturn||initialHub||awaitingCheckpointChoice||progressStartupBlocked||HasIncompleteReturn||clearReturnSession.Snapshot.NextDeparture!=null,RewardChoiceFor(floorDefinitions?.RouteHash??memoryCheckpoints?.Definitions.MapHash));
            manager = runtimeSession.CreateDungeon(() => launchFactory.Create(new Olca.Application.Management.DungeonCoreFactory.Launch {
                Map=dungeonConfig,Player=playerCharacter,Deck=initialDeck,ProcessingSystems=processing,
                Checkpoints=waitingReturn || initialHub || awaitingCheckpointChoice || progressStartupBlocked || HasIncompleteReturn || clearReturnSession.Snapshot.NextDeparture != null
                    ? (dungeonConfig.Visits.Count==0 && dungeonConfig.ItemRewards.Count==0?null:DungeonCheckpointSession.CreateDefault(dungeonConfig,initialDeck)) : memoryCheckpoints,
                HasNextFloor=!waitingReturn && !awaitingCheckpointChoice && !progressStartupBlocked && !HasIncompleteReturn && clearReturnSession.Snapshot.NextDeparture == null && floorDefinitions != null && floorDefinitions.FloorCount > 1}));

            manager.RequireBattleEndPresentation();
            manager.Dungeon.ConfigureNormalMovementSpeed(explorationNormalSpeedMilliPerSecond);
            manager.Dungeon.ConfigureCurrencyReward(currencyPerEnemy);

            // イベント購読
            BindManagerEvents(manager);

            managedWorldPresentation?.Activate();
            // GameFieldView 初期化（フィールド・敵スプライトを世界空間に配置）
            gameFieldView?.Initialize(manager.Dungeon);

            // バトルCardUI は最初から非表示
            battleView?.gameObject.SetActive(false);

            // バトルセッション共通操作をBattleSessionControllerに委譲
            if (battleView != null && customScreenView != null)
                battleSession = new BattleSessionController(battleView, customScreenView, randomProvider, logger,
                    (frames, action) => logicalLoop.AfterFrames(frames, action), battleView.CloseDurationFrames, transformationPresentation:true);

            gameSystemSession?.Bind(manager, inputProvider);
            CreatePauseControls();
            ResumeClearReturnIfNeeded();
            ResumeRequestedStartupCheckpoint();
            if(outsideLandingRoute&&OutsideHubEligible)OpenOutsideExplorationAsync().Forget();
            logicalLoop.Observe(false);
            if (applicationInactive) RequestAutomaticPause();
            logger.LogInfo("[DungeonBattleController] 初期化完了");
        }

        // EventSystemとViewのUpdateで受けたクリックを、同じ描画フレームの論理処理へ渡す。
                private int? renderedVisitCell;
        private int selectedVisit = -1;
        private bool selectingVisitRemoval;
        private readonly HashSet<Card> visitRemovalTargets = new HashSet<Card>();
        private void ResetVisitSelection() { selectedVisit=-1;selectingVisitRemoval=false;visitRemovalTargets.Clear(); }
        private void RefreshDungeonVisit()
        {
            if(manager.Dungeon.ActiveVisit==null){if(renderedVisitCell.HasValue&&!clearReturnVisible&&clearReturnView!=null)clearReturnView.Hide();renderedVisitCell=null;ResetVisitSelection();return;}
            if(IsUserPaused){if(clearReturnView!=null)clearReturnView.Hide();return;}
            if(renderedVisitCell!=manager.Dungeon.ActiveVisit.Cell||clearReturnView==null||!clearReturnView.gameObject.activeSelf){ResetVisitSelection();logicalLoop.ReleaseInput();ShowDungeonVisit();}
        }
        private void ShowDungeonVisit()
        {
            var d=manager.Dungeon;var definition=d.ActiveVisit;var state=d.ActiveVisitState;if(definition==null)return;
            renderedVisitCell=definition.Cell;
            if(selectingVisitRemoval && selectedVisit>=0 && selectedVisit<state.Options.Length) {
                var option=definition.Options[state.Options[selectedVisit]];var cards=d.GetCurrentDeck().GetAllCards().ToArray();
                visitRemovalTargets.RemoveWhere(c=>!cards.Contains(c));int needed=d.VisitRemovalCount(selectedVisit);
                var labels=cards.Select((c,i)=>$"カード {i+1}: {c.Name}{new string('★',(int)c.ExceedLevel)} / コスト {c.GetFinalCost()} / 威力 {CollectionDisplay.PowerText(c)}"+(d.GetObtainedCards().Contains(c)?" ［攻略中取得・持帰り履歴は保持］":" ［持込・永続所持は保持］")).ToArray();
            EnsureReturnView();
                clearReturnView.RenderVisitRemoval("攻略中カード削除 / 所持 "+d.Currency+" 通貨",labels,cards.Select(c=>visitRemovalTargets.Contains(c)).ToArray(),needed,option.Price,d.IsCheckpointBlocked,
                    needed>0&&visitRemovalTargets.Count==needed&&d.CanChooseVisit(selectedVisit),
                    i=>{if(IsUserPaused||d.IsCheckpointBlocked||!ReferenceEquals(d,manager.Dungeon)||i<0||i>=cards.Length)return;var card=cards[i];if(!visitRemovalTargets.Remove(card)&&visitRemovalTargets.Count<needed)visitRemovalTargets.Add(card);ShowDungeonVisit();},
                    ()=>{if(IsUserPaused||!ReferenceEquals(d,manager.Dungeon))return;d.ChooseVisit(selectedVisit,cards.Where(c=>visitRemovalTargets.Contains(c)).ToArray());ResetVisitSelection();ShowDungeonVisit();},
                    ()=>{ResetVisitSelection();ShowDungeonVisit();},()=>SetUserPaused(true),cards,cards.Select(c=>d.GetObtainedCards().Contains(c)).ToArray(),card=>customScreenView!=null?customScreenView.GetCardIconForCard(card):null);return;
            }
            var enabled=state.Purchased.Select((p,i)=>!p&&(definition.IsShop||!state.Purchased.Any(x=>x))&&(definition.Options[state.Options[i]].RemoveCount==0||d.GetCurrentDeck().TotalCount>0)).ToArray();
            var names=state.Options.Select((n,i)=>(state.Purchased[i]?"［済］ ":"")+definition.Options[n].Label+" / "+definition.Options[n].Price+" 通貨").ToArray();
            bool can=selectedVisit>=0&&selectedVisit<enabled.Length&&enabled[selectedVisit]&&d.CanChooseVisit(selectedVisit);
            EnsureReturnView();
            clearReturnView.RenderDungeonVisit((definition.IsShop?"ダンジョンショップ":"イベント"),names,enabled,selectedVisit,d.IsCheckpointBlocked,can,
                i=>{if(IsUserPaused||d.IsCheckpointBlocked||!ReferenceEquals(d,manager.Dungeon))return;ResetVisitSelection();selectedVisit=i;ShowDungeonVisit();},
                ()=>{if(IsUserPaused||!ReferenceEquals(d,manager.Dungeon))return;
                    if(selectedVisit>=0&&selectedVisit<state.Options.Length&&definition.Options[state.Options[selectedVisit]].RemoveCount>0&&d.CanChooseVisit(selectedVisit))selectingVisitRemoval=true;
                    else{d.ChooseVisit(selectedVisit);ResetVisitSelection();}ShowDungeonVisit();},
                ()=>{ResetVisitSelection();ShowDungeonVisit();},
                ()=>{if(IsUserPaused||!ReferenceEquals(d,manager.Dungeon))return;d.ExitVisit();RefreshDungeonVisit();},()=>SetUserPaused(true),d.CanExitVisit,state.Options.Select(n=>definition.Options[n]).ToArray(),state.Purchased,d.Currency,card=>customScreenView!=null?customScreenView.GetCardIconForCard(card):null,shop:definition.IsShop);
        }

        private void LateUpdate()
        {
            gamepadVibration?.Tick();
            if (manager == null) return;
            // 外界は早期returnするため、前フレームのダンジョン操作面を残さない。
            if(OutsideRouteBusy&&basicAttackHud!=null)basicAttackHud.gameObject.SetActive(false);
            if(pairSession445!=null||pairOpening445){
                logicalLoop.Observe(false);gameplayChrome?.SetCovered(true);
                if(inputProvider.ConsumeGamepadPause())pairPaused445=!pairPaused445;
                if(!pairOpening445&&pairBinding445?.IsOpen!=true){ReturnPair445Async().Forget();return;}
                pairBinding445?.Pump(!pairPaused445&&applicationFocused&&!applicationInactive&&!pairSession445.Player.IsDead&&Time.timeScale>0);return;
            }
            UpdateOutsideWheel();
            if(outsideExploration?.HasLostView==true||CanRestoreOutsideRecovery&&outsideExploration?.IsOpen!=true)OpenOutsideExplorationAsync().Forget();
            gameplayChrome?.SetCovered(OutsideRouteBusy);
            if(OutsideRouteBusy){
                logicalLoop.Observe(false);
                if(inputProvider.ConsumeGamepadPause())RequestOutsidePause();
                outsideExploration?.SetCovered(IsUserPaused||outsideWheelPaused);
                bool inspect=inputProvider.OutsideInteractionPressed(outsideExploration?.Context);
                if(gameSystem.OutsideExploration.Player?.IsDead==true&&!outsideRecoveryPending&&!progressStartupBlocked&&!IsUserPaused&&!outsideWheelPaused&&Time.timeScale>0){outsideExploration.Pump(false);outsideRecoveryRelocate=true;try{bool saved=clearReturnSession.TrySaveOutsideDeathRecovery(gameSystem.OutsideExploration.Player);outsideRecoveryPending=clearReturnSession.HasPendingSave;outsideRecoveryError=saved?null:clearReturnSession.Error;if(saved){gameSystem.OutsideExploration.RecoverOutside(clearReturnSession.Snapshot.OutsideRecoveryPointId);gameSystem.OutsideExploration.AcknowledgeRecovery(clearReturnSession.Snapshot.OutsidePlayerSave);outsideRecoveryRelocate=false;}else if(!outsideRecoveryPending)progressStartupBlocked=true;}catch(System.ArgumentException e){outsideRecoveryError=e.Message;progressStartupBlocked=true;}outsideRecoveryAppliedFrame=Time.frameCount;ResetOutsideRouteInput();outsideExploration.View.Render();return;}
                if(OutsideMapDoorReady&&inspect){TravelOutsideMap().Forget();return;}
                if(OutsideTrialPoisonReady&&inspect){ApplyOutsideTrialPoison();return;}
                if(OutsideRecoveryReady&&inspect){UseOutsideRecovery();return;}
                if(OutsideShopReady&&inspect){OpenOutsideShop();return;}
                if(inspect)foreach(var supply in outsideSupplies)if(OutsideSupplyReady(supply)){ClaimOutsideSupply(supply);return;}
                if(OutsideCardSupplyReady&&inspect){ClaimOutsideCardSupply();return;}
                if(OutsideEntranceReady&&inspect){EnterOutsideDungeon();return;}
                outsideExploration?.Pump(!outsideMapTravelBusy&&!outsideMapTravelNeedsBind&&!IsUserPaused&&!outsideWheelPaused&&!outsideRecoveryPending&&!progressStartupBlocked&&Time.timeScale>0);
                ObserveOutsideRecoveryVisit();ObserveOutsideMapVisit();
                if(IsUserPaused)RefreshSystemMenu();else{systemMenu?.Suspend();systemMenuRoot=null;}
                return;
            }
            if(inputProvider.ConsumeGamepadPause())SetUserPaused(true);
            RefreshTouchContext();
            UpdateDialogue();
            UpdateExplorationResume();
            bool active = !DialogueOpen && manager.Dungeon.ActiveVisit==null && !clearReturnVisible && !IsUserPaused && !awaitingCheckpointChoice && !manager.Dungeon.IsCheckpointBlocked && Time.timeScale > 0;
            runtimeSession.Pump(this,active, TickLogicalFrame, () => !DialogueOpen && !clearReturnVisible && !IsUserPaused && !awaitingCheckpointChoice && !manager.Dungeon.IsCheckpointBlocked,
                () => manager.Dungeon.ActiveVisit==null && (manager.CurrentPhase == GamePhase.Dungeon || (manager.CurrentBattle != null && !manager.CurrentBattle.IsPaused)));
            ApplyPendingFloor();
            RefreshDungeonVisit();
            if (manager.Dungeon.IsCheckpointBlocked) ShowCheckpointStatus();
            UpdateViews();
            RefreshBasicAttackHud();
            RefreshProgressActions();
            if(AudioSettingsOpen)audioSettingsView.transform.SetAsLastSibling();
            if(DialogueOpen&&!IsUserPaused&&dialogueView!=null)dialogueView.transform.SetAsLastSibling();
            explorationDeckLibrary?.Tick();
            resourceRewardMenu?.Tick();
            RefreshSystemMenu();
        }

        private void TickLogicalFrame(long frame, int deltaTimeMs, LogicalInput input)
        {
            if(DialogueOpen)return;
            inputProvider?.AllowChargeHoldGamepads();
            if (GameplayPause.InputBlocked)
            {
                // Pause後の保持タメだけを例外にし、移動/Card/新しい予約edgeは解放待ちのまま。
                bool held = input.HasChargeHoldSample ? input.ChargeHoldButton : input.BasicAttackButton;
                bool allowCharge = manager?.CurrentPhase == GamePhase.Battle && !IsUserPaused && !GameplayPause.IsPaused && !DialogueOpen;
                if (allowCharge && input.HasChargeHoldSample) GameplayPause.UpdateInputBarrier(input.AnyKeyExceptCharge);
                if (!allowCharge) {
                    if (manager?.CurrentBattle?.CustomScreen.IsOpen == true && !IsUserPaused) basicAttackInput.Suspend();
                    else basicAttackInput.SuspendForUserPause();
                }
                uiAttackHeld = uiAttackDown = uiAttackUp = false;
                input = new LogicalInput { HasChargeHoldSample = true, ChargeHoldButton = allowCharge && held, BasicAttackButton = allowCharge && held };
                queuedBasicAttackTap = false; queuedTouchJump=queuedTouchDash=queuedTouchCard=false;
            }
            if(queuedTouchJump||queuedTouchDash||queuedTouchCard) {
                input=input.Copy();
                if(manager.CurrentPhase==GamePhase.Dungeon) {input.JumpButtonDown|=queuedTouchJump;input.DashButtonDown|=queuedTouchDash;}
                if(manager.CurrentPhase==GamePhase.Battle) {
                    // UI callbackには当該pointerの生成時刻がない。queue時刻と優先比較を混同しない。
                    input.CardUsePressedAt=LogicalInputQueue.MergeAttackTimestamp(input.CardUseButtonDown,input.CardUsePressedAt,queuedTouchCard,0);
                    input.CardUseButtonDown|=queuedTouchCard;
                }
                queuedTouchJump=queuedTouchDash=queuedTouchCard=false;
            }
            if (uiAttackHeld || uiAttackDown || uiAttackUp) {
                input = input.Copy();
                input.BasicAttackPressedAt=LogicalInputQueue.MergeAttackTimestamp(input.BasicAttackButtonDown,input.BasicAttackPressedAt,uiAttackDown,0);
                input.BasicAttackButtonDown |= uiAttackDown;
                input.BasicAttackButton |= uiAttackHeld;
                input.BasicAttackButtonUp = !input.BasicAttackButton && (input.BasicAttackButtonUp || uiAttackUp);
                uiAttackDown = uiAttackUp = false;
            }
            if (queuedBasicAttackTap) { input = input.Copy(); input.BasicAttackPressedAt=LogicalInputQueue.MergeAttackTimestamp(input.BasicAttackButtonDown,input.BasicAttackPressedAt,true,0); input.BasicAttackButtonDown = input.BasicAttackButtonUp = true; input.BasicAttackButton = false; queuedBasicAttackTap = false; }
            void Process()
            {
                customScreenView?.HandleLogicalConfirmation(input);
                HandleInput(input, deltaTimeMs);
                manager.TickFrame(deltaTimeMs, input);
            }
            if (battleSession != null) battleSession.ProcessLogicalFrame(Process); else Process();
            ApplyPendingFloor();
        }

        private void HandleInput(LogicalInput input, int deltaTimeMs)
        {
            if(manager.Dungeon.ActiveVisit!=null)return;
            switch (manager.CurrentPhase)
            {
                case GamePhase.Dungeon:
                    if(manager.Dungeon.IsTerrainRecovering){
                        if(dashStartPosition>=0f){dashStartPosition=-1f;dashCooldownRemaining=LogicalFrameClock.DurationFrames(dashCooldown);}
                        return;
                    }
                    if (input.JumpButtonDown) manager.Jump();

                    // ダッシュ: 押した瞬間に発動し、指定マス数移動したら終了
                    bool dashPressed = input.DashButtonDown;
                    if (dashPressed && dashCooldownRemaining <= 0f && dashStartPosition < 0f)
                    {
                        manager.StartDash();
                        // 空中などで開始を拒否された入力から距離・クールタイムを作らない。
                        if (manager.Dungeon.IsDashing) dashStartPosition = manager.Dungeon.PlayerPosition;
                    }

                    if (dashStartPosition >= 0f)
                    {
                        float traveled = manager.Dungeon.PlayerPosition - dashStartPosition;
                        if (traveled >= dashDistanceCells || (!manager.Dungeon.IsDashing && !manager.Dungeon.IsDashJumping))
                        {
                            manager.StopDash();
                            dashStartPosition = -1f;
                            dashCooldownRemaining = LogicalFrameClock.DurationFrames(dashCooldown);
                        }
                    }

                    if (dashCooldownRemaining > 0f && !manager.Dungeon.IsDashJumping && !manager.Dungeon.IsObstacleStopped)
                        dashCooldownRemaining--;
                    break;

                case GamePhase.Battle:
                    // AltキーでBattleSessionControllerに委譲してカスタム画面を開く
                    if (input.CustomScreenButtonDown)
                        battleSession?.TryOpenCustomScreen();

                    // 入力優先とカード振分けはstandaloneと同じCore。完了通知/例外処理だけセッションへ委譲。
                    basicAttackInput.ProcessInput(manager.CurrentBattle, input, basicAttackChargeFrames, basicAttackIntervalFrames,
                        basicAttackChargeMultiplier, () => battleSession?.UseCardFromInput());
                    break;

                case GamePhase.CardReward:
                    // カード選択中はダンジョン操作を無効化
                    break;
            }
        }

        private void UpdateViews()
        {
            if(customizationUnlockWasOpen&&!CustomizationUnlockOpen){customizationUnlockWasOpen=false;if(initialHub||outsideDungeonSelection)ShowDungeonSelection();else ShowClearReturn();}
            if(customizationDraft!=null&&(!CustomizationEditorOpen||customizationEditorView.Draft==null)) {
                customizationEditorView?.Close();customizationDraft=null;
                if(initialHub||outsideDungeonSelection)ShowDungeonSelection();else ShowClearReturn();
            }
            if(CustomizationEditorOpen)customizationEditorView.transform.SetAsLastSibling();
            if(CustomizationUnlockOpen)customizationUnlockView.transform.SetAsLastSibling();
            if(CustomizationAcquisitionOpen)customizationAcquisitionView.transform.SetAsLastSibling();
            if(cardCollectionButton!=null){cardCollectionButton.gameObject.SetActive(CardCollectionUiAvailable);
                if(cardCollectionButton.gameObject.activeSelf)cardCollectionButton.transform.SetAsLastSibling();}
            if (currencyBalanceText != null) currencyBalanceText.text = $"通貨: {manager?.Dungeon.Currency ?? 0}";
            dungeonHudView?.SetDeckCountVisible(manager.CurrentPhase!=GamePhase.CardReward);
            gameFieldView?.RefreshDebugUI(manager.CurrentPhase);
            gameFieldView?.RefreshGameplayInstructions(inputProvider.KeyboardProfile, manager.CurrentPhase);
            switch (manager.CurrentPhase)
            {
                case GamePhase.Dungeon:
                    gameFieldView?.UpdateView();
                    RefreshDungeonHud();
                    break;

                case GamePhase.Battle:
                    gameFieldView?.RefreshBattleField();
                    battleView?.Refresh();
                    break;

                case GamePhase.CardReward:
                    // 戦闘で変化したHPを報酬中にも反映し、接敵前の値を残さない。
                    RefreshDungeonHud();
                    break;
            }
        }

        private void RefreshDungeonHud()
        {
            if (dungeonHudView != null && manager?.Dungeon != null)
            {
                var data = new DungeonHudData(
                    currentHp: manager.Dungeon.Player.CurrentHp,
                    maxHp: manager.Dungeon.Player.MaxHp,
                    playerPosition: manager.Dungeon.PlayerPosition,
                    dungeonLength: manager.Dungeon.Map.TotalCellCount,
                    isDashing: manager.Dungeon.IsDashing,
                    isDashCooldown: dashCooldownRemaining > 0f,
                    deckCount: manager.Dungeon.GetCurrentDeck().TotalCount,
                    obtainedCardCount: manager.Dungeon.GetObtainedCards().Count,
                    floorNumber: CurrentFloorIndex + 1
                );
                dungeonHudView.Refresh(data);
            }
        }

        // ==================== バトル開始遷移 ====================

        private void BindBattleFeedback(BattleSystem battle) => combatFeedbackAudio?.Bind(isActiveAndEnabled ? battle : null);

        private void OnBattleStarted(BattleSystem battle, ContactInfo contactInfo)
        {
            BindBattleFeedback(battle);
            pendingBattleEvaluation=null;pendingBattleElapsedFrames=null;
            gameplayAudio?.PlayBgm(PlaceholderBgm.Battle(battleBgm,dungeonBgm));
            ResetTouchInput();
            battle.ConfigureDefaultHitInvincibility(commonHitInvincibilityMs);
            battle.ConfigureBasicAttackTiming(CheckpointBattleFactory.ProductBasicTiming);
            battle.ConfigureHitStop(AttackHitStopSettings.Provisional);
            battleFieldReady = false;
            // 接敵フレームでモデルを停止する。描画遷移中にAIや状態異常を先行させない。
            battle.CustomGauge.SetGauge(CustomGaugeSystem.MAX_GAUGE);
            if (!battle.CustomScreen.IsOpen) battle.CustomScreen.Commands.Execute(new CustomScreenCommand(CustomCommandKind.Open), randomProvider);
            battle.CustomScreen.OnFusionExecuted += (materials,output)=>{if(ReferenceEquals(manager?.CurrentBattle,battle)&&!manager.IsSuspended)RecordFusionDiscovery(materials,output);};
            battle.Transformations.ShortPresentation=shortTransformationPresentation;
            battleSession?.Attach(battle);
            TransitionToBattleAsync(battle, contactInfo).Forget();
        }

        /// <summary>
        /// ダンジョン → バトルへの遷移シーケンス
        ///
        /// 1. 接敵アニメーション
        /// 2. バトルグリッドが接触位置に出現
        /// 3. ダンジョンHUD フェードアウト
        /// 4. バトルCardUI が登場
        /// 5. BattleSessionController.Attach → カスタム画面オープン
        /// </summary>
        private async UniTaskVoid TransitionToBattleAsync(BattleSystem battle, ContactInfo contactInfo)
        {
            transitionCts?.Cancel();
            transitionCts?.Dispose();
            transitionCts = new CancellationTokenSource();
            var ct = transitionCts.Token;

            var enemyView = gameFieldView?.GetEnemyView(contactInfo.Enemy);

            try
            {
                // 1. 接敵アニメーション
                if (contactAnimator != null && gameFieldView != null)
                {
                    // ダッシュ接触時もアニメーション中はカメラ追従を維持する。
                    // 即停止するとダッシュ中の追従遅延分だけカメラが後方に残り、
                    // バトル開始時にグリッド中央へ一気に動いてカメラジャンプが起きる。
                    // cameraFollowEnabled = false は OnBattleStarted 内で設定される。

                    enemyView?.SetPositionAnimating(true);
                    await contactAnimator.PlayAsync(
                        contactInfo,
                        gameFieldView.PlayerTransform,
                        enemyView?.transform,
                        ct, gameFieldView.CellSize,
                        x => gameFieldView.BattleGrid != null ? gameFieldView.BattleGrid.SnapWorldXToCellCenter(x) : x,
                        gameFieldView.SetContactPose);
                }

                // 初撃などで戦闘終了した古い開始遷移は、UIやセッションを再開しない。
                await GameplayPause.WaitAsync(ct);
                ct.ThrowIfCancellationRequested();
                if (battle.IsGameOver || !ReferenceEquals(manager.CurrentBattle, battle)) return;

                // 2. バトルグリッドを接触位置に出現
                gameFieldView?.OnBattleStarted(battle, contactInfo.ContactPositionX);
                battleFieldReady = true;

                // 3. ダンジョンHUD フェードアウトと CardUI 初期化を並行実行
                var hudHideTask = gameFieldView?.HideHUDAsync(hudFadeDuration, ct)
                    ?? UniTask.CompletedTask;

                battleView?.gameObject.SetActive(true);
                battleView?.Initialize(battle);
                battleView?.ConfigureFloorContext(CurrentFloorIndex + 1, floorDefinitions?.FloorCount ?? 1);
                customScreenView?.Initialize(battle.CustomScreen);

                // バトルセッション開始（購読・ゲージ管理をBattleSessionControllerに委譲）
                // 論理セッションは接敵フレームでAttach済み。

                await hudHideTask;

                await GameplayPause.WaitAsync(ct);
                ct.ThrowIfCancellationRequested();
                if (battle.IsGameOver || !ReferenceEquals(manager.CurrentBattle, battle)) return;

                // 4. ゲージ満タン → カスタム画面オープン
                if (battle.CustomScreen.IsOpen) battleView?.OpenCustomScreen();

                logger.LogInfo("[Controller] バトル遷移完了");
            }
            catch (System.OperationCanceledException)
            {
                enemyView?.SetPositionAnimating(false);
            }
        }

        // ==================== バトル終了遷移 ====================

        private CancellationTokenSource outcomePresentationCts;
        private DungeonBattleManager outcomePresentationOwner;
        private void CancelOutcomePresentation()
        {
            automaticPauseOwner = null;
            outcomePresentationCts?.Cancel();
            BattleVisualClock.SetPaused(this,false);
        }
        private void OnBattleEndPresentationRequested(BattleResult result)
        {
            combatFeedbackAudio?.Bind(null);
            StopGamepadVibration();
            if(outcomePresentationOwner!=null)return;
            PlayBattleOutcomeAsync(result).Forget();
        }
        private async UniTask PlayBattleOutcomeAsync(BattleResult result)
        {
            var owner=manager;
            if(owner==null||!owner.IsBattleEndPresentationPending)return;
            var cts=CancellationTokenSource.CreateLinkedTokenSource(this.GetCancellationTokenOnDestroy());
            outcomePresentationCts=cts;outcomePresentationOwner=owner;
            try
            {
                if(IsUserPaused)SetUserPaused(false);
                transitionCts?.Cancel();combatFeedbackAudio?.Bind(null);battleSession?.Detach();
                if(gameFieldView!=null)await gameFieldView.HideHUDAsync(0,cts.Token);
                BattleVisualClock.SetPaused(this,true);
                var terminal=gameFieldView!=null?gameFieldView.PlayBattleOutcomeAsync(result,cts.Token):UniTask.CompletedTask;
                if(battleView!=null)await battleView.CloseCustomScreenAsync();
                await terminal;
                cts.Token.ThrowIfCancellationRequested();
                if(!ReferenceEquals(manager,owner))return;
                if(result==BattleResult.Defeat){gameFieldView?.OnBattleEnded();battleView?.gameObject.SetActive(false);battleFieldReady=false;}
                owner.CompleteBattleEndPresentation();
            }
            catch(System.OperationCanceledException){}
            finally
            {
                if(ReferenceEquals(outcomePresentationCts,cts)){outcomePresentationCts=null;outcomePresentationOwner=null;BattleVisualClock.SetPaused(this,false);}
                cts.Dispose();
            }
        }

        private void OnBattleEnded()
        {
            combatFeedbackAudio?.Bind(null);
            StopGamepadVibration();
            if (ReferenceEquals(automaticPauseOwner, manager))
            {
                automaticPauseOwner = null;
                SetUserPaused(true);
            }
            pendingBattleEvaluation = manager?.LastBattleEvaluation;
            pendingBattleElapsedFrames = pendingBattleEvaluation?.LogicalFrames ?? pendingBattleElapsedFrames;
            gameplayAudio?.PlayBgm(PlaceholderBgm.Exploration(dungeonBgm));
            ResetTouchInput();
            if(manager.LastBattleResult==BattleResult.Defeat)return;
            if (manager.CurrentPhase == GamePhase.Dungeon) ScheduleExplorationResume();
            HandleBattleEndAsync().Forget();
        }

        private void ScheduleExplorationResume()
        {
            var owner = manager;
            double seconds = hudFadeDuration + (contactAnimator != null ? contactAnimator.ReturnDurationSeconds : 0) + returnToDungeonDelayMs / 1000d;
            logicalLoop.AfterFrames(LogicalFrameClock.DurationFrames(seconds), () => {
                if (ReferenceEquals(manager, owner) && manager.CurrentPhase == GamePhase.Dungeon) manager.ResumeAfterBattle();
            });
        }

        private void OnCardRewardPresented(IReadOnlyList<Card> choices)
        {
            pendingCardChoices = choices;
            pendingBattleEvaluation = null;
            pendingBattleElapsedFrames = manager?.CurrentBattle?.LogicalFrame;
        }

        /// <summary>
        /// バトル終了後の処理シーケンス
        /// 1. BattleSessionController.Detach
        /// 2. バトルUI退場 → グリッド消滅 → HUD復帰
        /// 3. カード報酬がある場合はカード選択画面を表示
        /// 4. インターバル後にダンジョン移動を再開
        /// </summary>
        private async UniTaskVoid HandleBattleEndAsync()
        {
            var owner = manager;
            bool useBattleGrid = battleFieldReady;
            // バトルセッション終了（購読解除）
            combatFeedbackAudio?.Bind(null);battleSession?.Detach();

            transitionCts?.Cancel();
            transitionCts?.Dispose();
            transitionCts = new CancellationTokenSource();
            var ct = transitionCts.Token;

            try
            {
                await TransitionToDungeonAsync(ct);

                await GameplayPause.WaitAsync(ct);
                // SelectCardReward を呼ぶと同期的に GamePhase.Dungeon に切り替わり、
                // 次フレームの UpdatePlayerPosition でプレイヤーがダンジョン座標にワープして
                // カメラちらつきが起きるため、先に位置更新を無効化しておく
                gameFieldView?.SetPlayerPositionUpdateEnabled(false);

                if (manager.CurrentPhase == GamePhase.CardReward && pendingCardChoices != null)
                {
                    if (cardSelectionView != null)
                    {
                        int deckCount = manager.Dungeon.GetCurrentDeck().TotalCount;
                        Card selectedCard = await cardSelectionView.ShowAsync(pendingCardChoices, deckCount, ct, pendingBattleElapsedFrames, pendingBattleEvaluation);
                        await GameplayPause.WaitAsync(ct);
                        pendingCardChoices = null;
                        logicalLoop.Schedule(() => { if (ReferenceEquals(manager, owner)) { owner.SelectCardReward(selectedCard); ScheduleExplorationResume(); } });
                        while (manager.CurrentPhase == GamePhase.CardReward && manager.Dungeon.PendingItemReward==null && manager.Dungeon.PendingCurrencyReward == 0) await GameplayPause.NextFrame(ct);
                    }
                    else
                    {
                        // CardSelectionView が未アサインの場合はスキップしてダンジョン復帰
                        logger.LogWarning("[Controller] CardSelectionView が未設定のためカード報酬をスキップします");
                        await GameplayPause.WaitAsync(ct);
                        pendingCardChoices = null;
                        logicalLoop.Schedule(() => { if (ReferenceEquals(manager, owner)) { owner.SelectCardReward(null); ScheduleExplorationResume(); } });
                        while (manager.CurrentPhase == GamePhase.CardReward && manager.Dungeon.PendingItemReward==null && manager.Dungeon.PendingCurrencyReward == 0) await GameplayPause.NextFrame(ct);
                    }
                }

                if(manager.Dungeon.PendingItemReward!=null)
                {
                    hostPanels.Show("item");
                    var item=manager.Dungeon.PendingItemReward;
                    itemRewardChoice=new UniTaskCompletionSource<bool>();var choice=itemRewardChoice;
                    itemRewardText.text=$"アイテム報酬: {item.Name}\nHP回復 {item.Heal} / 現在HP {manager.Dungeon.Player.CurrentHp}/{manager.Dungeon.Player.MaxHp}\n満タンでも受け取り時に消費します";
                    if(pendingBattleElapsedFrames.HasValue)itemRewardText.text+="\n"+CardSelectionView.FormatBattleSummary(pendingBattleElapsedFrames,pendingBattleEvaluation,true);
                    bool receive;
                    try{BindResourceReward(itemRewardOverlay,"SkipItemReward",choice,ct);using(ct.Register(()=>choice.TrySetCanceled(ct)))receive=await choice.Task;}
                    finally{CloseResourceReward(itemRewardOverlay,choice);if(ReferenceEquals(itemRewardChoice,choice))itemRewardChoice=null;}
                    await GameplayPause.WaitAsync(ct);
                    logicalLoop.Schedule(()=>{if(ReferenceEquals(manager,owner)){owner.SelectItemReward(receive);ScheduleExplorationResume();}});
                    while(manager.CurrentPhase==GamePhase.CardReward&&manager.Dungeon.PendingCurrencyReward==0)await GameplayPause.NextFrame(ct);
                }

                if (manager.Dungeon.PendingCurrencyReward > 0)
                {
                    hostPanels.Show("currency");
                    currencyChoice = new UniTaskCompletionSource<bool>();
                    var choice = currencyChoice;
                    currencyRewardText.text = $"通貨報酬: {manager.Dungeon.PendingCurrencyReward}\n所持: {manager.Dungeon.Currency}（攻略中のみ）";
                    if(pendingBattleElapsedFrames.HasValue)currencyRewardText.text+="\n"+CardSelectionView.FormatBattleSummary(pendingBattleElapsedFrames,pendingBattleEvaluation,true);
                    receiveCurrencyButton.interactable = manager.Dungeon.PendingCurrencyReward <= long.MaxValue - manager.Dungeon.Currency;
                    bool receive;
                    try { BindResourceReward(currencyOverlay,"SkipCurrencyButton",choice,ct);using (ct.Register(() => choice.TrySetCanceled(ct))) receive = await choice.Task; }
                    finally { CloseResourceReward(currencyOverlay,choice);if(ReferenceEquals(currencyChoice,choice))currencyChoice=null; }
                    await GameplayPause.WaitAsync(ct);
                    logicalLoop.Schedule(() => { if (ReferenceEquals(manager, owner)) { owner.SelectCurrencyReward(receive); ScheduleExplorationResume(); } });
                    while (manager.CurrentPhase == GamePhase.CardReward) await GameplayPause.NextFrame(ct);
                }

                // 定位置（グリッド列1）へ復帰ジャンプ（ダッシュ宙返りと同じ放物線）
                if (contactAnimator != null
                    && gameFieldView?.PlayerTransform != null)
                {
                    // 初撃全滅ではグリッドが未初期化。探索座標へ戻し画面外への移動を防ぐ。
                    float targetX = useBattleGrid && gameFieldView.BattleGrid != null
                        ? gameFieldView.BattleGrid.GridIndexToWorldX(1)
                        : gameFieldView.LogicalToWorld(manager.Dungeon.PlayerPosition);
                    float targetY = useBattleGrid ? gameFieldView.PlayerTransform.position.y : gameFieldView.LogicalToWorld(manager.Dungeon.PlayerHeight);
                    var targetPos = new UnityEngine.Vector3(targetX, targetY, 0f);
                    await contactAnimator.PlayReturnJumpAsync(
                        gameFieldView.PlayerTransform, targetPos, ct, gameFieldView.CellSize, gameFieldView.SetContactPose);
                    gameFieldView.SetPlayerPositionUpdateEnabled(true);
                }

                await GameplayPause.WaitAsync(ct);
                // ジャンプ完了後にカメラ追従を再開（バトル中にカメラはすでに列1+オフセット位置にあるため、スナップ不要）
                gameFieldView?.SetCameraFollowEnabled(true);

                // インターバル後に移動を再開（遷移アニメーション完了を保証）
                await GameplayPause.Delay(returnToDungeonDelayMs, cancellationToken: ct);
                await GameplayPause.WaitAsync(ct);
                // モデル再開はScheduleExplorationResumeの論理期限で処理済み。
            }
            catch (System.OperationCanceledException) { }
        }

        /// <summary>
        /// バトル → ダンジョンへの復帰シーケンス
        /// カメラ追従の再開は SnapCameraToPlayerAndResumeFollow() に委譲する
        /// </summary>
        private async UniTask TransitionToDungeonAsync(CancellationToken ct)
        {
            battleView?.gameObject.SetActive(false);
            gameFieldView?.OnBattleEnded();
            await (gameFieldView?.ShowHUDAsync(hudFadeDuration, ct) ?? UniTask.CompletedTask);
            // SetCameraFollowEnabled(true) はここでは呼ばない
            // → カード選択後に SnapCameraToPlayerAndResumeFollow() でスナップしてから再開
            logger.LogInfo("[Controller] ダンジョン復帰完了");
        }

        // ==================== ゲームオーバー / クリア ====================

        private void OnGameOver()
        {
            logger.LogInfo("[Controller] ゲームオーバー");
            EndRunWithoutRewards(RunReturnOutcome.Defeated);
        }

        private void OnDungeonCleared(IReadOnlyList<Card> obtainedCards)
        {
            StopGamepadVibration();
            // 最終報酬の選択後はDungeonフェーズを経由しないため、ここで最新値を反映する。
            RefreshDungeonHud();
            logger.LogInfo($"[Controller] ダンジョンクリア！ 獲得カード: {obtainedCards.Count}枚");
            BeginClearReturn();
        }

        // ==================== 初期デッキ ====================

        private IReadOnlyDictionary<string, PlayerAttackTiming> configuredCardTimings;
        /// <summary>出撃デッキ生成前の製品時間データ。保存済み定義を起動後に書き換えない。</summary>
        public void ConfigureCardAttackData(IReadOnlyDictionary<string, PlayerAttackTiming> timings)
        {
            if (manager != null || configuredDepartureDeck != null) throw new System.InvalidOperationException("時間定義は編成・攻略開始前に設定してください");
            if (timings == null) throw new System.ArgumentNullException(nameof(timings));
            // 全件を検証してから公開し、外部辞書の変更を引き継がない。
            _ = new SimpleCardFactory(new CardPoiseSettings(swordPoiseDamage, bombPoiseDamage, fireSwordPoiseDamage), cardTimings: timings);
            configuredCardTimings = timings.ToDictionary(entry => entry.Key, entry => entry.Value);
        }
        private DungeonChoice RewardChoiceFor(string key)=>key==null||dungeonChoices==null?null:dungeonChoices.Concat(knownLegacyDungeons).FirstOrDefault(c=>c.Key==key);
        private Olca.Application.Management.DungeonCoreFactory CreateCoreFactory(bool suppressEvaluation=false,DungeonChoice rewardChoice=null)
            => new Olca.Application.Management.DungeonCoreFactory(randomProvider,logger,CreateCardFactory,enemyAIProvider,suppressEvaluation?null:evaluationRewardProvider??rewardChoice?.Rewards);
        /// <summary>タイトルの新規保存も、host prefabの既存スターター定義を副作用なく使用する。</summary>
        public IReadOnlyList<Card> CreateNewGameStarterCards()=>CreateNewGameLoadout().Dungeon;
        public InitialDeckLoadout CreateNewGameLoadout()=>trialCustomizationRegistered?CreateTrialNewGameLoadout():CreateCardFactory().CreateTrialInitialLoadout();
        // タイトルの標準起動は未初期化prefabから呼ぶため、runtime登録状態と分離する。
        public InitialDeckLoadout CreateTrialNewGameLoadout(){var loadout=CreateCardFactory().CreateTrialInitialLoadout();return new InitialDeckLoadout(loadout.Dungeon,loadout.Outside,Olca.Application.Management.TrialCustomizationDefinitions.NewGameProgress());}
        private SimpleCardFactory CreateCardFactory()
            => new SimpleCardFactory(new CardPoiseSettings(swordPoiseDamage, bombPoiseDamage, fireSwordPoiseDamage), cardTimings: configuredCardTimings);

        private Deck CreateInitialDeck() => CreateDepartureDeck(legacyPoise: false);
        private Deck CreateDepartureDeck(bool legacyPoise)
        {
            if (configuredDepartureDeck != null)
            {
                var cards = new List<Card>();
                foreach (var card in configuredDepartureDeck.GetAllCards()) cards.Add(card.Clone());
                return new Deck(cards);
            }
            // 編成入力のない既存シーンは加工・戦闘確認用のfixtureを使用する。
            var f = legacyPoise ? new SimpleCardFactory(legacyPoise: true) : CreateCardFactory();
            return new Deck(new List<Card>
            {
                // 超越テスト用: 同名カード2枚
                f.CreateById(SimpleCardFactory.Sword),
                f.CreateById(SimpleCardFactory.Sword),
                // 融合テスト用: ソード＋ボム → ファイアソード
                f.CreateById(SimpleCardFactory.Bomb),
                // 調律テスト用: 調律カード
                f.CreateById(SimpleCardFactory.Tuning),
                // 通常カード
                f.CreateById(SimpleCardFactory.Heal),
                f.CreateById(SimpleCardFactory.Shield),
            });
        }

        private DungeonCheckpointSession memoryCheckpoints;
        public bool RetryMemoryCheckpoint()
        {
            // 停止中の待機と同期保存の所要時間を、成功後の最初のUpdateへ持ち込まない。
            // 既に獲得済みの論理フレームは消さず、観測点だけを区切る。
            logicalLoop.Observe(manager != null && !IsUserPaused && !awaitingCheckpointChoice &&
                !manager.Dungeon.IsCheckpointBlocked && Time.timeScale > 0);
            try
            {
                bool saved = manager != null && manager.RetryCheckpoint();
                ApplyPendingFloor();
                if (saved && manager.CurrentPhase == GamePhase.Dungeon) manager.ResumeAfterBattle();
                return saved;
            }
            finally
            {
                logicalLoop.Observe(false);
                logicalLoop.ReleaseInput();
                inputProvider?.QueueSnapshot();
            }
        }
        // 候補と保存形式を検証した後でのみ旧モデルを破棄する。
        public bool TryRestoreMemoryCheckpoint(out string error)
        {
            if (clearReturnVisible) { error = "帰還処理を先に完了してください"; return false; }
            // 呼出し前の進行時間は保持し、検証・初期化に費やす同期時間だけを除外する。
            logicalLoop.Observe(manager != null && !IsUserPaused && !awaitingCheckpointChoice &&
                !manager.Dungeon.IsCheckpointBlocked && Time.timeScale > 0);
            try { return RestoreMemoryCheckpoint(out error); }
            finally
            {
                // 成功・拒否・例外のどの経路でも、完了後から再び経過時間を計測する。
                logicalLoop.Observe(false);
                logicalLoop.ReleaseInput();
                inputProvider?.QueueSnapshot();
            }
        }
        private void OnFloorCompleted() { floorSwapPending = true; }

        private DungeonBattleManager CreateFloorManager(FloorSequenceSession route, out DungeonCheckpointSession session, FloorSequenceDefinitions definitions = null,DungeonChoice rewardChoice=null)
        {
            return CreateCoreFactory(rewardChoice:rewardChoice??RewardChoiceFor((definitions??floorDefinitions)?.RouteHash)).CreateFloor(route,definitions??floorDefinitions,out session);
        }

        private void ApplyPendingFloor()
        {
            // 古い戦闘イベントの配信が終わってから一度だけ交換する。
            if (!floorSwapPending || floorSession == null || floorSession.Current.FloorIndex != CurrentFloorIndex + 1) return;
            var next = CreateFloorManager(floorSession, out var session);
            if (!manager.SuspendForCheckpoint()) return;
            floorSwapPending = false;
            CurrentFloorIndex = floorSession.Current.FloorIndex;
            ReplaceManager(next, session);
        }

        private bool RestoreMemoryCheckpoint(out string error)
        {
            error = null;
            if (manager == null || memoryCheckpoints == null || manager.Dungeon.IsCheckpointBlocked)
            { error = "保存が未完了です"; return false; }
            var flow=new Olca.Application.Management.DungeonCheckpointFlow(CreateCoreFactory(rewardChoice:RewardChoiceFor(floorDefinitions?.RouteHash??memoryCheckpoints.Definitions.MapHash)));
            if(!flow.TryPrepare(memoryCheckpoints,floorDefinitions,floorStore,()=>clearReturnSession?.Snapshot?.Receipts,out var prepared,out error))return false;
            var restored=prepared.Core;var candidate=prepared.Checkpoint;var loadedRoute=prepared.Route;
            if (!manager.SuspendForCheckpoint()) { error = "現在の攻略は再開できません"; return false; }
            if (loadedRoute != null) { floorSession = loadedRoute; CurrentFloorIndex = loadedRoute.Current.FloorIndex; }
            floorSwapPending = false;
            ReplaceManager(restored, candidate);
            return true;
        }

        private void ReplaceManager(DungeonBattleManager restored, DungeonCheckpointSession candidate)
        {
            CancelExplorationResume();
            FinishDialogue(interrupt:true);
            CancelOutcomePresentation();
            if (IsUserPaused) ApplyUserPauseImmediate(false);
            transitionCts?.Cancel(); combatFeedbackAudio?.Bind(null);battleSession?.Detach();
            UnbindManagerEvents(manager);
            pendingCardChoices = null; cardSelectionView?.Hide();
            currencyChoice?.TrySetCanceled();CloseResourceReward(currencyOverlay);
                itemRewardChoice?.TrySetCanceled();CloseResourceReward(itemRewardOverlay);
            gameFieldView?.OnBattleEnded(); battleFieldReady = false;
            battleView?.gameObject.SetActive(false);
            logicalLoop.StartNewTimeline(); basicAttackInput.Reset(); queuedBasicAttackTap = false;
            runtimeSession?.ReplaceDungeon(restored);
            manager = restored;
            gameSystemSession?.Bind(manager, inputProvider);
            manager.RequireBattleEndPresentation();
            manager.Dungeon.ConfigureNormalMovementSpeed(explorationNormalSpeedMilliPerSecond);
            manager.Dungeon.ConfigureCurrencyReward(currencyPerEnemy);
            memoryCheckpoints = candidate; awaitingCheckpointChoice = false;
            dashStartPosition = -1f; dashCooldownRemaining = 0;
            ShowCheckpointStatus();
            BindManagerEvents(manager);
            gameFieldView?.SetPlayerPositionUpdateEnabled(true);
            gameFieldView?.Initialize(manager.Dungeon);
            manager.ActivateCheckpoint();
            if (manager.CurrentPhase == GamePhase.Dungeon) { gameplayAudio?.PlayBgm(PlaceholderBgm.Exploration(dungeonBgm)); gameFieldView?.ShowHUDAsync(0).Forget(); }
            RefreshDungeonHud();
            if (applicationInactive) RequestAutomaticPause();
        }

        private void BindManagerEvents(DungeonBattleManager target)
        {
            if(target==null)return;
            target.OnBattleEndPresentationRequested+=OnBattleEndPresentationRequested;
            target.OnBattleStarted+=OnBattleStarted;
            target.OnBattleEnded+=OnBattleEnded;
            target.OnCardRewardPresented+=OnCardRewardPresented;
            target.OnGameOver+=OnGameOver;
            target.OnDungeonClearCompleted+=OnDungeonCleared;
            target.OnFloorCompleted+=OnFloorCompleted;
        }

        private void UnbindManagerEvents(DungeonBattleManager target)
        {
            if(target==null)return;
            target.OnBattleEndPresentationRequested-=OnBattleEndPresentationRequested;
            target.OnBattleStarted-=OnBattleStarted;
            target.OnBattleEnded-=OnBattleEnded;
            target.OnCardRewardPresented-=OnCardRewardPresented;
            target.OnGameOver-=OnGameOver;
            target.OnDungeonClearCompleted-=OnDungeonCleared;
            target.OnFloorCompleted-=OnFloorCompleted;
        }

        private bool runtimeReleased,runtimeReleasing;
        /// <summary>host終了をView破棄より先に通知する。OnDestroyとの重複も同じ終了へまとめる。</summary>
        public void StopManagedHost()
        {
            if(runtimeReleased||runtimeReleasing)return;
            runtimeReleasing=true;
            try {
            AbortOutsideShop();AbortOutsideFastTravel();AbortOutsideObjectives();AbortOutsideWheel(release:true);
            // UnityのDestroy完了を待たずに、host終了時点で未移行親のDialog寿命も切る。
            if(progressActionDialog!=null)progressActionDialog.Abort();if(retreatDialog!=null)retreatDialog.Abort();
            transitionCts?.Cancel();transitionCts?.Dispose();transitionCts=null;
            if(manager!=null){UnbindManagerEvents(manager);if(runtimeStarted)manager.SuspendForCheckpoint();}
            CancelExplorationResume(); explorationResumeLoop.Dispose();
            gamepadVibration?.Dispose();
            CancelOutcomePresentation();
            systemMenu?.Dispose();
            resourceRewardMenu?.Dispose();
            FinishDialogue(interrupt:true);dialogueLoop.Dispose();
            combatFeedbackAudio?.Dispose();
            if (gameSystemSession == null) gameplayAudio?.Dispose();
            if (inputProvider != null) inputProvider.OnGamepadDisconnected -= OnGamepadDisconnected;
            if(runtimeSession!=null)runtimeSession.Dispose();else{inputProvider?.Dispose();logicalLoop.Dispose();}
            if (IsUserPaused) ApplyUserPauseImmediate(false);
            ReleasePresentationBindings();
            gameSystemSession?.Dispose(); gameSystemSession = null; gameSystem = null;
            if (!managedUiContent && pauseCanvas != null) Destroy(pauseCanvas);
            combatFeedbackAudio?.Bind(null);battleSession?.Detach();
            runtimeReleased=true;
            } finally {runtimeReleasing=false;}
        }
        private void OnDestroy()=>StopManagedHost();
    }
}
