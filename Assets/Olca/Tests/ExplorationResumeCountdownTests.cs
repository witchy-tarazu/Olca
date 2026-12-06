using System;
using System.Linq;
using Olca.Core.Domain;
using Olca.Core.Logic.Dungeon;
using Olca.Core.Logic.Battle;
using NUnit.Framework;
using Olca.Core.Logic.Integration;
using Olca.Core.Logic.Customization;
namespace Olca.Tests
{
    public class ExplorationResumeCountdownTests
    {
        [TestCase(0)][TestCase(1)][TestCase(2)]
        public void 引直502は未使用個体だけを戻し同じseedの抽選と費用を再現する(int variant)
        {
            using(var source=AnnexSword346(TrialInitialCardDefinitions.Shot,x:6)){
                var defs=Kick214Definitions(source);string parent=source.Cards.CaptureState(defs).Key();
                using(var a=OutsideExplorationSession.CreatePairTrial445(source,defs,variant))using(var b=OutsideExplorationSession.CreatePairTrial445(source,defs,variant))using(var la=a.AttachPresentation())using(var lb=b.AttachPresentation()){
                    foreach(var t in new[]{a,b}){var c=t.Cards.SelectedCard;Assert.IsTrue(t.Cards.TryConsumeSelected(c,t.Cards.HandRevision,t.Core.CardGauge,out _));t.Cards.TrySelect(2);}
                    var before=a.Cards.CaptureState(defs);var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(a.Cards);var used=before.Drawn.Except(before.Hand).Select(i=>deck.GetAllCards()[i]).ToArray();long gauge=a.Core.CardGauge.CurrentUnits;var oldHand=a.Cards.Hand.ToArray();
                    Assert.IsTrue(a.TryRedrawTrialHand502(a.Cards,a.Cards.HandRevision));Assert.IsTrue(b.TryRedrawTrialHand502(b.Cards,b.Cards.HandRevision));
                    Assert.AreEqual(before.Revision+1,a.Cards.HandRevision);Assert.AreEqual(0,a.Cards.SelectedIndex);Assert.AreEqual(gauge-1800,a.Core.CardGauge.CurrentUnits);Assert.AreEqual(29,a.Cards.Hand.Count+a.Cards.RemainingCount);Assert.AreEqual(a.Cards.CaptureState(defs).Key(),b.Cards.CaptureState(defs).Key());
                    var after=a.Cards.CaptureState(defs);CollectionAssert.AreEquivalent(used,after.Drawn.Except(after.Hand).Select(i=>deck.GetAllCards()[i]));Assert.IsFalse(a.Cards.Hand.Any(c=>used.Contains(c)));Assert.AreEqual(before.Random.Draws+(29-1)+3,after.Random.Draws);
                    // 元の手札も抽選候補。以後を引き切っても使用済み個体だけは復帰しない。
                    var drawn=a.Cards.Hand.ToList();while(a.Cards.Hand.Count>0){var c=a.Cards.SelectedCard;Assert.IsTrue(a.Cards.TryConsumeSelected(c,a.Cards.HandRevision,new OutsideCardGauge(100,0,100),out _));foreach(var n in a.Cards.Hand)if(!drawn.Contains(n))drawn.Add(n);}
                    CollectionAssert.IsSubsetOf(oldHand,drawn);Assert.AreEqual(29,drawn.Count);Assert.IsFalse(drawn.Any(c=>used.Contains(c)));
                }Assert.AreEqual(parent,source.Cards.CaptureState(defs).Key());
            }
        }
        [TestCase(false)][TestCase(true)]
        public void 引直502は不足と古い手札を乱数もゲージも変えず拒否する(bool stale)
        {
            using(var source=AnnexSword346(TrialInitialCardDefinitions.Shot,x:6)){
                var defs=Kick214Definitions(source);using(var t=OutsideExplorationSession.CreatePairTrial445(source,defs))using(var l=t.AttachPresentation()){
                    if(!stale)t.Core.CardGauge.TrySpend(71);var before=t.Cards.CaptureState(defs).Key();long gauge=t.Core.CardGauge.CurrentUnits;
                    Assert.IsFalse(t.TryRedrawTrialHand502(t.Cards,t.Cards.HandRevision+(stale?1:0)));Assert.AreEqual(before,t.Cards.CaptureState(defs).Key());Assert.AreEqual(gauge,t.Core.CardGauge.CurrentUnits);
                    Assert.IsFalse(source.TryRedrawTrialHand502(source.Cards,source.Cards.HandRevision));
                    t.EnableTrialNormalKick();Assert.IsTrue(t.ProcessAttackInput(new LogicalInput{BasicAttackButtonDown=true},false,true,true,out _));Assert.IsFalse(t.TryRedrawTrialHand502(t.Cards,t.Cards.HandRevision));
                }
            }
        }
        [Test] public void 引直502は枯渇寸前も同じ手札個体を再抽選し使用済みを復活させない()
        {
            using(var source=AnnexSword346(TrialInitialCardDefinitions.Shot,x:6)){
                var defs=Kick214Definitions(source);using(var t=OutsideExplorationSession.CreatePairTrial445(source,defs))using(var l=t.AttachPresentation()){
                    while(t.Cards.Hand.Count+t.Cards.RemainingCount>3){var c=t.Cards.SelectedCard;Assert.IsTrue(t.Cards.TryConsumeSelected(c,t.Cards.HandRevision,new OutsideCardGauge(100,0,100),out _));}
                    var hand=t.Cards.Hand.ToArray();Assert.IsTrue(t.TryRedrawTrialHand502(t.Cards,t.Cards.HandRevision));CollectionAssert.AreEquivalent(hand,t.Cards.Hand);Assert.AreEqual(0,t.Cards.RemainingCount);
                }
            }
        }
        [TestCase(1,false)][TestCase(-1,false)][TestCase(1,true)][TestCase(-1,true)]
        public void 壁接点461は実際の遮蔽だけを記録し高さ外れと保存へ混ぜない(int facing,bool above)
        {
            using(var source=AnnexSword346(TrialInitialCardDefinitions.Shot,x:6))using(var t=OutsideExplorationSession.CreateForestTrial460(source,Kick214Definitions(source)))using(var l=t.AttachPresentation()){
                BombPosition289(t,(facing==1?19:21)*60000,facing,above?180000:0);int index=t.Cards.Hand.ToList().FindIndex(c=>TrialInitialCardDefinitions.IsShot(c.Id));Assert.GreaterOrEqual(index,0);t.Cards.TrySelect(index);
                Assert.IsTrue(t.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,true,true,out var error),error);for(int n=0;n<60;n++)t.TickTraversal(0);
                Assert.AreEqual(29,t.Cards.Hand.Count+t.Cards.RemainingCount);Assert.AreEqual(30,t.TrialTarget.CurrentHp);
                if(above)Assert.IsNull(l.ShotWallContact461);else{var hit=l.ShotWallContact461;Assert.IsNotNull(hit);Assert.AreEqual(20*60000,hit.X);Assert.AreEqual(72000,hit.Height);Assert.AreEqual(facing,hit.Facing);Assert.Greater(hit.Frame,0);Assert.Less(hit.Frame,t.Core.Frame);}
                Assert.IsFalse(System.Text.Encoding.UTF8.GetString(PortableCheckpointJson.Serialize(t.Core.CaptureState())).Contains("ShotWallContact"));
                t.RecoverOutside(OutsideTrialRoute.DoorAnnexPoint);Assert.IsNull(l.ShotWallContact461);
            }
        }
        [TestCase(false)][TestCase(true)] public void 森460は遮蔽で地上攻撃を止め空中射撃を通しジャンプで越せる(bool airborne)
        {
            using(var source=AnnexSword346(TrialInitialCardDefinitions.Shot,x:6))using(var t=OutsideExplorationSession.CreateForestTrial460(source,Kick214Definitions(source)))using(var l=t.AttachPresentation()){
                Assert.IsTrue(t.IsForest460);Assert.AreEqual(OutsideExplorationSession.ForestDefinition460+"-1",t.TrialTarget.EnemyId);Assert.AreEqual(1,t.Core.TraversalProfile.Walls.Count);
                for(int n=0;n<90;n++)t.TickTraversal(1);Assert.Less(t.Core.Position,20*60000);Assert.Greater(t.FirstTrialTargetX,20*60000);
                Assert.IsTrue(t.ProcessAttackInput(new LogicalInput{BasicAttackButtonDown=true},false,true,true,out _));for(int n=0;n<35;n++)t.TickTraversal(0);Assert.AreEqual(30,t.TrialTarget.CurrentHp,"遮蔽越しに蹴りを通さない");
                int shot=t.Cards.Hand.ToList().FindIndex(c=>TrialInitialCardDefinitions.IsShot(c.Id));Assert.GreaterOrEqual(shot,0);t.Cards.TrySelect(shot);if(airborne){t.TickTraversal(0,true,true);t.TickTraversal(0,false,true);}Assert.IsTrue(t.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,true,true,out var error),error);for(int n=0;n<60;n++)t.TickTraversal(0);Assert.AreEqual(airborne?20:30,t.TrialTarget.CurrentHp);Assert.AreEqual(29,t.Cards.Hand.Count+t.Cards.RemainingCount);
                t.TickTraversal(1,true,true);for(int n=0;n<23;n++)t.TickTraversal(1,false,true);Assert.Greater(t.Core.Position,20*60000);Assert.Greater(t.Core.Height,0);
                Assert.Throws<InvalidOperationException>(()=>t.CaptureRuntime(Kick214Definitions(source)));
            }
        }
        [TestCase(false)][TestCase(true)] public void 森460の飛行は予告を固定し壁際での回避と失敗後の立て直しができる(bool moveRight)
        {
            using(var source=AnnexSword346(TrialInitialCardDefinitions.Shot,x:6))using(var t=OutsideExplorationSession.CreateForestTrial460(source,Kick214Definitions(source)))using(var l=t.AttachPresentation()){
                t.TrialTarget.TakeDamage(30,ElementType.None);for(int n=0;n<181;n++)t.TickTraversal(0);Assert.AreEqual(OutsideFlyingPhase454.Hover,l.FlyingTrial454.Phase);Assert.AreEqual(0,l.FlyingTrial454.Age);
                Position452(t,21*60000);for(int n=0;n<60;n++)t.TickTraversal(0);Assert.AreEqual(OutsideFlyingPhase454.Windup,l.FlyingTrial454.Phase);long target=l.FlyingTrial454.LandingX;Assert.GreaterOrEqual(target,20*60000+OutsideFlyingTrial454.LandingRadius);
                for(int n=0;n<20;n++)t.TickTraversal(moveRight?1:-1);for(int n=0;n<28;n++)t.TickTraversal(0);Assert.AreEqual(target,l.FlyingTrial454.LandingX);Assert.AreEqual(OutsideFlyingPhase454.Recovery,l.FlyingTrial454.Phase);Assert.GreaterOrEqual(t.FirstTrialTargetX,20*60000+OutsideFlyingTrial454.LandingRadius);Assert.AreEqual(moveRight?100:90,t.Player.CurrentHp);for(int n=0;n<60;n++)t.TickTraversal(1);Assert.Greater(t.Core.Position,22*60000);Assert.AreEqual(moveRight?100:90,t.Player.CurrentHp);
            }
        }
        [Test] public void 森460はゴブリン撃破から飛行へHP手札と地形を継続し旧連戦と親保存を変えない()
        {
            using(var source=AnnexSword346(TrialInitialCardDefinitions.Shot,x:6)){
                var defs=Kick214Definitions(source);var original=PortableCheckpointJson.Serialize(source.Core.CaptureState());string cards=source.Cards.CaptureState(defs).Key();
                using(var t=OutsideExplorationSession.CreateForestTrial460(source,defs))using(var l=t.AttachPresentation()){
                    string hand=t.Cards.CaptureState(defs).Key();t.Player.SetHp(80);t.TrialTarget.TakeDamage(30,ElementType.None);for(int n=0;n<61;n++)t.TickTraversal(0);
                    Assert.AreEqual(2,t.PairStage445);Assert.IsNull(l.GoblinTrial);Assert.IsNull(l.SlimeTrial);Assert.IsNotNull(l.FlyingTrial454);Assert.AreEqual(192000,t.FirstTrialTargetHeight);Assert.AreEqual(80,t.Player.CurrentHp);Assert.AreEqual(hand,t.Cards.CaptureState(defs).Key());Assert.AreEqual(1,t.Core.TraversalProfile.Walls.Count);
                    t.TrialTarget.TakeDamage(30,ElementType.None);t.TickTraversal(0);Assert.IsTrue(t.PairCompleted445);
                }
                using(var old=OutsideExplorationSession.CreatePairTrial445(source,defs)){Assert.IsFalse(old.IsForest460);Assert.AreEqual(0,old.Core.TraversalProfile.Walls.Count);}
                CollectionAssert.AreEqual(original,PortableCheckpointJson.Serialize(source.Core.CaptureState()));Assert.AreEqual(cards,source.Cards.CaptureState(defs).Key());Assert.AreEqual(100,source.Player.CurrentHp);
            }
        }

        [Test]
        public void 飛行454は高さと固定着地点を同じ論理時計で進め着地一度だけ被弾する()
        {
            using(var source=AnnexSword346(TrialInitialCardDefinitions.Shot,x:6))using(var t=OutsideExplorationSession.CreateFlyingTrial454(source,Kick214Definitions(source)))using(var l=t.AttachPresentation()){
                Assert.IsTrue(t.IsFlyingTrial454);Assert.IsNull(l.GoblinTrial);Assert.IsNull(l.SlimeTrial);Assert.AreEqual(192000,t.FirstTrialTargetHeight);
                for(int n=0;n<59;n++)t.TickTraversal(0);Assert.AreEqual(OutsideFlyingPhase454.Hover,l.FlyingTrial454.Phase);
                t.TickTraversal(0);Assert.AreEqual(OutsideFlyingPhase454.Windup,l.FlyingTrial454.Phase);long target=l.FlyingTrial454.LandingX;
                for(int n=0;n<30;n++)t.TickTraversal(0);Assert.AreEqual(OutsideFlyingPhase454.Dive,l.FlyingTrial454.Phase);
                for(int n=0;n<17;n++)t.TickTraversal(0);Assert.Greater(t.FirstTrialTargetHeight,0);Assert.AreEqual(100,t.Player.CurrentHp);
                t.TickTraversal(0);Assert.AreEqual(OutsideFlyingPhase454.Recovery,l.FlyingTrial454.Phase);Assert.AreEqual(target,t.FirstTrialTargetX);Assert.AreEqual(0,t.FirstTrialTargetHeight);Assert.AreEqual(90,t.Player.CurrentHp);
                for(int n=0;n<30;n++)t.TickTraversal(0);Assert.AreEqual(90,t.Player.CurrentHp,"接触や着地の再判定なし");
            }
        }
        [TestCase(-1)][TestCase(1)]
        public void 飛行454は予告位置を追尾せず左右回避後に地上反撃できる(int direction)
        {
            using(var source=AnnexSword346(TrialInitialCardDefinitions.Shot,x:6))using(var t=OutsideExplorationSession.CreateFlyingTrial454(source,Kick214Definitions(source)))using(var l=t.AttachPresentation()){
                for(int n=0;n<60;n++)t.TickTraversal(0);long locked=l.FlyingTrial454.LandingX;
                for(int n=0;n<20;n++)t.TickTraversal(direction);for(int n=0;n<28;n++)t.TickTraversal(0);
                Assert.AreEqual(locked,l.FlyingTrial454.LandingX);Assert.AreEqual(100,t.Player.CurrentHp);Assert.AreEqual(OutsideFlyingPhase454.Recovery,l.FlyingTrial454.Phase);
                t.TickTraversal(-direction);Assert.IsTrue(t.ProcessAttackInput(new LogicalInput{BasicAttackButtonDown=true},false,true,true,out var error),error);
                for(int n=0;n<35;n++)t.TickTraversal(0);Assert.AreEqual(20,t.TrialTarget.CurrentHp);
            }
        }
        [Test]
        public void 飛行454は地上蹴りが浮遊に届かず保存せず親と通常連戦を保つ()
        {
            using(var source=AnnexSword346(TrialInitialCardDefinitions.Shot,x:6)){
                var defs=Kick214Definitions(source);string cards=source.Cards.CaptureState(defs).Key();var state=PortableCheckpointJson.Serialize(source.Core.CaptureState());
                using(var t=OutsideExplorationSession.CreateFlyingTrial454(source,defs))using(var l=t.AttachPresentation()){
                    for(int n=0;n<8;n++)t.TickTraversal(1);
                    Assert.IsTrue(t.ProcessAttackInput(new LogicalInput{BasicAttackButtonDown=true},false,true,true,out var error),error);
                    for(int n=0;n<30;n++)t.TickTraversal(0);Assert.AreEqual(30,t.TrialTarget.CurrentHp);Assert.Throws<InvalidOperationException>(()=>t.CaptureRuntime(defs));
                    var copy=l.FlyingTrial454;copy.Age=999;Assert.AreNotEqual(999,l.FlyingTrial454.Age);
                }
                Assert.AreEqual(cards,source.Cards.CaptureState(defs).Key());CollectionAssert.AreEqual(state,PortableCheckpointJson.Serialize(source.Core.CaptureState()));Assert.AreEqual(100,source.Player.CurrentHp);
                using(var ordinary=OutsideExplorationSession.CreatePairTrial445(source,defs))using(var lease=ordinary.AttachPresentation()){Assert.IsFalse(ordinary.IsFlyingTrial454);Assert.IsNotNull(lease.GoblinTrial);Assert.IsNull(lease.FlyingTrial454);}
            }
        }
        [TestCase(false)][TestCase(true)]
        public void 連戦445は通常カードと蹴りで二体を倒し手札ゲージ時計を継続して親を変更しない(bool spendFirst)
        {
            using(var source=AnnexSword346(TrialInitialCardDefinitions.Shot,x:6)){
                var defs=Kick214Definitions(source);var originalCards=source.Cards.CaptureState(defs).Key();var originalCore=PortableCheckpointJson.Serialize(source.Core.CaptureState());var originalActor=OutsidePlayerSaveData.Capture(source.Player);
                using(var trial=OutsideExplorationSession.CreatePairTrial445(source,defs))using(var lease=trial.AttachPresentation()){
                    Assert.AreEqual(1,trial.PairStage445);Assert.AreEqual(30,trial.TrialTarget.MaxHp);Assert.IsTrue(trial.SecondTrialTarget.IsDead);Assert.IsFalse(trial.IsDeckEditingLocation);Assert.AreNotSame(source.Player,trial.Player);Assert.AreNotSame(source.Cards,trial.Cards);
                    int index=trial.Cards.Hand.ToList().FindIndex(c=>TrialInitialCardDefinitions.IsShot(c.Id));Assert.GreaterOrEqual(index,0,"固定試用seedの初期デッキに射撃を含む");trial.Cards.TrySelect(index);var held=trial.Cards.SelectedCard;
                    void Tick(float move=0){trial.TickTraversal(move);}
                    void Fire(){Assert.IsTrue(trial.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,true,true,out var error),error);}
                    if(spendFirst){Fire();for(int n=0;n<90&&trial.TrialTarget.CurrentHp==30;n++)Tick();Assert.AreEqual(20,trial.TrialTarget.CurrentHp);Assert.AreEqual(29,trial.Cards.Hand.Count+trial.Cards.RemainingCount);Assert.IsFalse(trial.Cards.Hand.Contains(held));}
                    for(int n=0;n<600&&trial.PairStage445==1;n++){
                        Tick();var g=lease.GoblinTrial;
                        if(g!=null&&!trial.TrialTarget.IsDead&&Math.Abs(trial.Core.Position-trial.FirstTrialTargetX)<=OutsideKickTrialDefinition.Range&&trial.CanPerformAttack)trial.ProcessAttackInput(new LogicalInput{BasicAttackButtonDown=true},false,true,true,out _);
                    }
                    Assert.AreEqual(2,trial.PairStage445);Assert.IsNotNull(lease.SlimeTrial);Assert.IsNull(lease.GoblinTrial);Assert.AreEqual(30,trial.TrialTarget.CurrentHp);Assert.Greater(trial.FirstTrialTargetX,24*60000);Assert.AreEqual(spendFirst?29:30,trial.Cards.Hand.Count+trial.Cards.RemainingCount);Assert.AreEqual(0,trial.InitialShots.Count);Assert.AreEqual(0,trial.Bombs.Count);
                    if(!spendFirst){Assert.IsTrue(trial.Cards.Hand.Contains(held));for(int n=0;n<60&&trial.Core.Position<20*60000;n++)Tick(1);trial.Cards.TrySelect(trial.Cards.Hand.ToList().IndexOf(held));Fire();for(int n=0;n<90&&trial.TrialTarget.CurrentHp==30;n++)Tick();Assert.AreEqual(20,trial.TrialTarget.CurrentHp);}
                    for(int n=0;n<1000&&!trial.PairCompleted445&&!trial.Player.IsDead;n++){
                        Tick(trial.Core.Position<23*60000?1:0);var slime=lease.SlimeTrial;
                        if(slime!=null&&slime.Phase==OutsideSlimePhase.Recovery&&trial.CanPerformAttack&&Math.Abs(trial.Core.Position-trial.FirstTrialTargetX)<=OutsideKickTrialDefinition.Range)trial.ProcessAttackInput(new LogicalInput{BasicAttackButtonDown=true},false,true,true,out _);
                    }
                    Assert.IsTrue(trial.PairCompleted445);Assert.IsFalse(trial.Player.IsDead);Assert.AreEqual(29,trial.Cards.Hand.Count+trial.Cards.RemainingCount);Assert.AreEqual(6000,trial.Core.CardGauge.CurrentUnits);
                }
                Assert.AreEqual(originalCards,source.Cards.CaptureState(defs).Key());CollectionAssert.AreEqual(originalCore,PortableCheckpointJson.Serialize(source.Core.CaptureState()));var afterActor=OutsidePlayerSaveData.Capture(source.Player);afterActor.Id=originalActor.Id;Assert.AreEqual(originalActor.Key(),afterActor.Key(),"新しい捕捉操作のGUID以外の親個体データは不変");Assert.AreEqual(120,source.TrialTarget.MaxHp);
            }
        }
        [TestCase(1,false)][TestCase(2,false)][TestCase(2,true)]
        public void 連戦446は別初手でも予告を待つ通常攻撃とカードで二体を完走し親を保つ(int variant,bool spendFirst)
        {
            using(var source=AnnexSword346(TrialInitialCardDefinitions.Shot,x:6)){
                var defs=Kick214Definitions(source);var originalCards=source.Cards.CaptureState(defs).Key();var originalCore=PortableCheckpointJson.Serialize(source.Core.CaptureState());var originalActor=OutsidePlayerSaveData.Capture(source.Player);
                using(var trial=OutsideExplorationSession.CreatePairTrial445(source,defs,variant))using(var lease=trial.AttachPresentation()){
                    Assert.AreEqual(1,trial.PairStage445);Assert.AreEqual(30,trial.TrialTarget.MaxHp);Assert.IsTrue(trial.SecondTrialTarget.IsDead);Assert.IsFalse(trial.IsDeckEditingLocation);Assert.AreNotSame(source.Player,trial.Player);Assert.AreNotSame(source.Cards,trial.Cards);
                    int index=trial.Cards.Hand.ToList().FindIndex(c=>TrialInitialCardDefinitions.IsShot(c.Id));Assert.AreEqual(variant==2,index>=0);if(index>=0)trial.Cards.TrySelect(index);var held=index>=0?trial.Cards.SelectedCard:null;
                    void Tick(float move=0){trial.TickTraversal(move);}
                    void Fire(){Assert.IsTrue(trial.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,true,true,out var error),error);}
                    if(spendFirst){Fire();for(int n=0;n<90&&trial.TrialTarget.CurrentHp==30;n++)Tick();Assert.AreEqual(20,trial.TrialTarget.CurrentHp);Assert.AreEqual(29,trial.Cards.Hand.Count+trial.Cards.RemainingCount);Assert.IsFalse(trial.Cards.Hand.Contains(held));}
                    for(int n=0;n<600&&trial.PairStage445==1;n++){
                        var before=lease.GoblinTrial;float move=before?.Phase==OutsideGoblinPhase.Windup?-1:before?.Phase==OutsideGoblinPhase.Recovery&&trial.FirstTrialTargetX-trial.Core.Position>162000?1:0;Tick(move);var g=lease.GoblinTrial;
                        if(g!=null&&g.Phase==OutsideGoblinPhase.Recovery&&!trial.TrialTarget.IsDead&&Math.Abs(trial.Core.Position-trial.FirstTrialTargetX)<=OutsideKickTrialDefinition.Range&&trial.CanPerformAttack)trial.ProcessAttackInput(new LogicalInput{BasicAttackButtonDown=true},false,true,true,out _);
                    }
                    Assert.AreEqual(2,trial.PairStage445);Assert.IsNotNull(lease.SlimeTrial);Assert.IsNull(lease.GoblinTrial);Assert.AreEqual(30,trial.TrialTarget.CurrentHp);Assert.Greater(trial.FirstTrialTargetX,24*60000);Assert.AreEqual(spendFirst?29:30,trial.Cards.Hand.Count+trial.Cards.RemainingCount);Assert.AreEqual(0,trial.InitialShots.Count);Assert.AreEqual(0,trial.Bombs.Count);
                    if(held!=null&&!spendFirst){Assert.IsTrue(trial.Cards.Hand.Contains(held));for(int n=0;n<60&&trial.Core.Position<20*60000;n++)Tick(1);trial.Cards.TrySelect(trial.Cards.Hand.ToList().IndexOf(held));Fire();for(int n=0;n<90&&trial.TrialTarget.CurrentHp==30;n++)Tick();Assert.AreEqual(20,trial.TrialTarget.CurrentHp);}
                    for(int n=0;n<1000&&!trial.PairCompleted445&&!trial.Player.IsDead;n++){
                        Tick(trial.Core.Position<23*60000?1:0);var slime=lease.SlimeTrial;
                        if(slime!=null&&slime.Phase==OutsideSlimePhase.Recovery&&trial.CanPerformAttack&&Math.Abs(trial.Core.Position-trial.FirstTrialTargetX)<=OutsideKickTrialDefinition.Range)trial.ProcessAttackInput(new LogicalInput{BasicAttackButtonDown=true},false,true,true,out _);
                    }
                    Assert.IsTrue(trial.PairCompleted445);Assert.AreEqual(100,trial.Player.CurrentHp,"振りを避け、着地の外から反撃する");Assert.IsFalse(trial.Player.IsDead);Assert.AreEqual(held==null?30:29,trial.Cards.Hand.Count+trial.Cards.RemainingCount);Assert.AreEqual(6000,trial.Core.CardGauge.CurrentUnits);
                }
                Assert.AreEqual(originalCards,source.Cards.CaptureState(defs).Key());CollectionAssert.AreEqual(originalCore,PortableCheckpointJson.Serialize(source.Core.CaptureState()));var afterActor=OutsidePlayerSaveData.Capture(source.Player);afterActor.Id=originalActor.Id;Assert.AreEqual(originalActor.Key(),afterActor.Key(),"新しい捕捉操作のGUID以外の親個体データは不変");Assert.AreEqual(120,source.TrialTarget.MaxHp);
            }
        }
        [Test] public void 連戦446は明示した三手札だけを通常30枚シャッフルし既定と親RNGを維持する()
        {
            using(var source=AnnexSword346(TrialInitialCardDefinitions.Shot,x:6)){
                var defs=Kick214Definitions(source);string original=source.Cards.CaptureState(defs).Key();
                var hands=new[]{new[]{TrialInitialCardDefinitions.AirShot,"sword","heal"},new[]{TrialInitialCardDefinitions.Spear,"shield","sword"},new[]{TrialInitialCardDefinitions.Spear,TrialInitialCardDefinitions.Shot,"shield"}};
                for(int variant=0;variant<3;variant++)using(var a=OutsideExplorationSession.CreatePairTrial445(source,defs,variant))using(var b=OutsideExplorationSession.CreatePairTrial445(source,defs,variant)){
                    Assert.AreEqual(variant,a.PairHandVariant445);CollectionAssert.AreEqual(hands[variant],a.Cards.Hand.Select(c=>c.Id));Assert.AreEqual(30,a.Cards.TotalCount);Assert.AreEqual(a.Cards.CaptureState(defs).Key(),b.Cards.CaptureState(defs).Key());Assert.Throws<InvalidOperationException>(()=>a.CaptureRuntime(defs));
                }
                using(var a=OutsideExplorationSession.CreatePairTrial445(source,defs))CollectionAssert.AreEqual(hands[0],a.Cards.Hand.Select(c=>c.Id));
                Assert.Throws<ArgumentOutOfRangeException>(()=>OutsideExplorationSession.CreatePairTrial445(source,defs,-1));Assert.Throws<ArgumentOutOfRangeException>(()=>OutsideExplorationSession.CreatePairTrial445(source,defs,3));Assert.AreEqual(original,source.Cards.CaptureState(defs).Key());
            }
        }

        [Test] public void 連戦445の撃破間隔は60論理frameでHPと手札を補充せずゲージを通常回復だけ進める()
        {
            using(var source=AnnexSword346(TrialInitialCardDefinitions.Shot,x:6))using(var trial=OutsideExplorationSession.CreatePairTrial445(source,Kick214Definitions(source)))using(var lease=trial.AttachPresentation()){
                var defs=Kick214Definitions(source);string hand=trial.Cards.CaptureState(defs).Key();trial.Player.SetHp(64);Assert.IsTrue(trial.Core.CardGauge.TrySpend(90));trial.TrialTarget.TakeDamage(30,ElementType.None);
                trial.TickTraversal(0);Assert.AreEqual(60,trial.PairIntermissionRemaining445);for(int n=0;n<59;n++)trial.TickTraversal(0);Assert.AreEqual(1,trial.PairStage445);Assert.AreEqual(1,trial.PairIntermissionRemaining445);long frame=trial.Core.Frame,gauge=trial.Core.CardGauge.CurrentUnits;
                trial.TickTraversal(0);Assert.AreEqual(2,trial.PairStage445);Assert.AreEqual(frame+1,trial.Core.Frame);Assert.AreEqual(gauge+10,trial.Core.CardGauge.CurrentUnits);Assert.Less(trial.Core.CardGauge.CurrentUnits,6000);Assert.AreEqual(64,trial.Player.CurrentHp);Assert.AreEqual(hand,trial.Cards.CaptureState(defs).Key());Assert.AreEqual(30,trial.TrialTarget.CurrentHp);
            }
        }
        [Test] public void 連戦445は再試行の手札を再現し保存と通常の保存形式を混同しない()
        {
            using(var source=AnnexSword346(TrialInitialCardDefinitions.Shot,x:6)){
                var defs=Kick214Definitions(source);string key;
                using(var a=OutsideExplorationSession.CreatePairTrial445(source,defs)){key=a.Cards.CaptureState(defs).Key();Assert.Throws<InvalidOperationException>(()=>a.CaptureRuntime(defs));using(var lease=a.AttachPresentation()){for(int n=0;n<20;n++)a.TickTraversal(1);}Assert.Throws<InvalidOperationException>(()=>a.CaptureRuntime(defs));}
                using(var b=OutsideExplorationSession.CreatePairTrial445(source,defs)){Assert.AreEqual(key,b.Cards.CaptureState(defs).Key());Assert.AreEqual(0,b.Core.Frame);Assert.AreEqual(1080000,b.Core.Position);}
                Assert.DoesNotThrow(()=>source.CaptureRuntime(defs));Assert.AreEqual(0,source.PairStage445);
            }
        }

        [TestCase(1,false)][TestCase(-1,false)][TestCase(1,true)][TestCase(-1,true)]
        public void 別マップ通常蹴りは可視標的位置へ一度だけ命中しカードを消費しない(int facing,bool air)
        {
            using(var s=AnnexSword346(x:facing==1?21:24,facing:facing,air:air,wallX:30*60000))using(var lease=s.AttachPresentation()){
                s.EnableTrialNormalKick();long rev=s.Cards.HandRevision,gauge=s.Core.CardGauge.CurrentUnits;
                Assert.IsTrue(s.ProcessAttackInput(new LogicalInput{BasicAttackButtonDown=true},false,true,true,out var error),error);
                for(int n=0;n<6;n++)Kick214Tick(s);Assert.AreEqual(110,s.TrialTarget.CurrentHp);Assert.AreEqual(120,s.SecondTrialTarget.CurrentHp);
                for(int n=0;n<25;n++)Kick214Tick(s);Assert.AreEqual(110,s.TrialTarget.CurrentHp);Assert.AreEqual(rev,s.Cards.HandRevision);Assert.AreEqual(gauge,s.Core.CardGauge.CurrentUnits);
            }
        }
        [Test] public void 別マップ通常蹴りは三段継続し各段で一度命中する()
        {
            using(var s=AnnexSword346(x:21,wallX:30*60000))using(var lease=s.AttachPresentation()){
                s.EnableTrialNormalKick();
                for(int stage=0;stage<3;stage++){
                    s.TickTraversal(0); // 同じ論理frameに二度入力を消費しない。
                    Assert.IsTrue(s.ProcessCardUseInput(false,false,true,0,s.Core.Frame+1,out _));
                    Assert.AreEqual((OutsideKickKind)stage,s.NormalKick.Kind);
                    for(int n=0;n<21;n++)Kick214Tick(s);Assert.AreEqual(120-10*(stage+1),s.TrialTarget.CurrentHp);
                }
            }
        }
        [TestCase(0,false)][TestCase(6,false)][TestCase(12,false)]
        [TestCase(0,true)][TestCase(6,true)][TestCase(12,true)]
        public void 別マップ通常蹴りの前隙命中後保存は壁遮蔽とcoldの二重命中防止を保つ(int age,bool blocked)
        {
            using(var s=AnnexSword346(x:21,wallX:(blocked?22:30)*60000))using(var cold=new OutsideExplorationSession()){
                s.EnableTrialNormalKick();using(var lease=s.AttachPresentation()){
                    Assert.IsTrue(s.ProcessCardUseInput(false,false,true,0,1,out _));for(int n=0;n<age;n++)Kick214Tick(s);
                }
                var defs=Kick214Definitions(s);var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                var copy=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(PortableCheckpointJson.Serialize(runtime));Assert.IsTrue(cold.TryConfigureTraversal(s.Core.TraversalProfile));
                Assert.IsTrue(cold.RestoreSavedState(actor,copy,OutsideTrialRoute.DoorAnnexPoint,defs));Assert.IsFalse(cold.RestoreSavedState(actor,copy,OutsideTrialRoute.DoorAnnexPoint,defs));
                using(var a=s.AttachPresentation())using(var b=cold.AttachPresentation())for(int n=0;n<30;n++){Kick214Tick(s);Kick214Tick(cold);Assert.AreEqual(s.TrialTarget.CurrentHp,cold.TrialTarget.CurrentHp);Assert.AreEqual(s.Core.Position,cold.Core.Position);}
                Assert.AreEqual(blocked?120:110,cold.TrialTarget.CurrentHp);Assert.AreEqual(120,cold.SecondTrialTarget.CurrentHp);
            }
        }
        [TestCase(1,false)][TestCase(59,false)][TestCase(60,true)]
        public void 別マップの保持は解放まで攻撃せず六十論理frameでタメになる(int frames,bool charged)
        {
            using(var s=AnnexSword346(x:21,wallX:30*60000))using(var lease=s.AttachPresentation()){
                s.EnableTrialNormalKick();long rev=s.Cards.HandRevision,gauge=s.Core.CardGauge.CurrentUnits;
                for(int n=0;n<frames;n++){Assert.IsFalse(ChargeStep291(s,true,n==0));Assert.IsFalse(s.IsAttacking);}
                Assert.AreEqual(frames,s.ChargeFrames);Assert.IsTrue(ChargeStep291(s,false));Assert.AreEqual(charged,s.NormalKick.IsCharged);
                for(int n=0;n<30;n++)s.TickTraversal(0);Assert.AreEqual(charged?100:110,s.TrialTarget.CurrentHp);Assert.AreEqual(120,s.SecondTrialTarget.CurrentHp);Assert.AreEqual(rev,s.Cards.HandRevision);Assert.AreEqual(gauge,s.Core.CardGauge.CurrentUnits);
            }
        }
        [TestCase(1,false)][TestCase(-1,false)][TestCase(1,true)][TestCase(-1,true)]
        public void 別マップの地上タメは左右の壁で遮蔽し各敵一回だけ命中する(int facing,bool blocked)
        {
            using(var s=AnnexSword346(x:facing==1?21:24,facing:facing,wallX:(blocked?(facing==1?22:23):30)*60000))using(var lease=s.AttachPresentation()){
                s.EnableTrialNormalKick();for(int n=0;n<60;n++)ChargeStep291(s,true,n==0);Assert.IsTrue(ChargeStep291(s,false));Assert.IsTrue(s.NormalKick.IsCharged);
                for(int n=0;n<30;n++)s.TickTraversal(0);Assert.AreEqual(blocked?120:100,s.TrialTarget.CurrentHp);Assert.AreEqual(120,s.SecondTrialTarget.CurrentHp);
            }
        }
        [Test] public void 別マップの保持は待機移動ジャンプを妨げず空中解放後も横移動落下し着地で終わる()
        {
            using(var s=AnnexSword346(x:10,wallX:30*60000))using(var lease=s.AttachPresentation()){
                s.EnableTrialNormalKick();for(int n=0;n<60;n++)ChargeStep291(s,true,n==0);Assert.IsFalse(s.IsAttacking);long x=s.Core.Position;
                s.TickTraversal(.5f);s.ProcessAttackInput(new LogicalInput{BasicAttackButton=true},false,true,true,out _);Assert.Greater(s.Core.Position,x);
                s.TickTraversal(.5f,true,true);s.ProcessAttackInput(new LogicalInput{BasicAttackButton=true},false,true,true,out _);Assert.Greater(s.Core.Height,0);Assert.IsFalse(s.IsAttacking);
                Assert.IsTrue(ChargeStep291(s,false));Assert.IsTrue(s.NormalKick.IsCharged);Assert.AreEqual(OutsideKickKind.AirForward,s.NormalKick.Kind);long y=s.Core.Height;x=s.Core.Position;
                s.TickTraversal(.5f);Assert.Greater(s.Core.Position,x);for(int n=0;n<100&&!s.Core.IsGrounded;n++)s.TickTraversal(0);Assert.IsTrue(s.Core.IsGrounded);Assert.IsFalse(s.NormalKick.IsActive);
            }
        }
        [TestCase(0,false)][TestCase(6,false)][TestCase(12,false)][TestCase(0,true)][TestCase(6,true)][TestCase(12,true)]
        public void 別マップの解放攻撃保存は壁遮蔽と計画をcold復元し二重命中しない(int age,bool blocked)
        {
            using(var s=AnnexSword346(x:21,wallX:(blocked?22:30)*60000))using(var cold=new OutsideExplorationSession()){
                s.EnableTrialNormalKick();using(var lease=s.AttachPresentation()){for(int n=0;n<60;n++)ChargeStep291(s,true,n==0);Assert.IsTrue(ChargeStep291(s,false));for(int n=0;n<age;n++)s.TickTraversal(0);}
                var defs=Kick214Definitions(s);var runtime=s.CaptureRuntime(defs);Assert.NotNull(runtime.ChargeKick);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;var round=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(PortableCheckpointJson.Serialize(runtime));
                Assert.IsTrue(cold.TryConfigureTraversal(s.Core.TraversalProfile));Assert.IsTrue(cold.RestoreSavedState(actor,round,OutsideTrialRoute.DoorAnnexPoint,defs));Assert.IsFalse(cold.RestoreSavedState(actor,round,OutsideTrialRoute.DoorAnnexPoint,defs));Assert.IsTrue(cold.NormalKick.IsCharged);Assert.AreEqual(0,cold.ChargeFrames);
                using(var a=s.AttachPresentation())using(var b=cold.AttachPresentation())for(int n=0;n<30;n++){s.TickTraversal(0);cold.TickTraversal(0);Assert.AreEqual(s.TrialTarget.CurrentHp,cold.TrialTarget.CurrentHp);Assert.AreEqual(s.NormalKick.IsCharged,cold.NormalKick.IsCharged);}Assert.AreEqual(blocked?120:100,cold.TrialTarget.CurrentHp);
            }
        }
        private static OutsideExplorationSession AnnexBomb378(bool polished=true,int side=1,bool air=false,ExceedLevel level=ExceedLevel.Normal,int startup=0,long wallX=1860000)
        {
            var s=Bomb289(side,startup,level,recovery:0);var p=OutsideTraversalProfile.ValidationWall(true);
            Assert.IsTrue(s.TryConfigureTraversal(new OutsideTraversalProfile("annex-bomb378",p.DashSpeedPerSecond,p.DashFrames,p.DashCooldownFrames,p.DashResetFrames,p.DashJumpSpeedPerSecond,p.BodyHalfWidth,p.BodyHeight,p.WallSlidePerFrame,p.WallKickVelocity,p.WallKickSpeedPerSecond,p.WallKickPushFrames,p.WallKickMotionFrames,true,new OutsideValidationWall("wall378",wallX,0,60000000))));
            s.RecoverOutside(OutsideTrialRoute.DoorAnnexPoint);for(int n=0;n<1000&&!s.Cards.Hand.Any(c=>c.Id=="bomb"&&c.ExceedLevel==level);n++)s.Cards.Reload();Assert.IsTrue(s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="bomb"&&c.ExceedLevel==level)));
            BombPosition289(s,(side==1?(polished?17:20):(polished?30:28))*60000,side,air?60000:0);if(polished)s.EnableTrialCardPolish();return s;
        }
        [TestCase(false,1,false)][TestCase(false,-1,false)][TestCase(true,1,false)][TestCase(true,-1,false)][TestCase(true,1,true)][TestCase(true,-1,true)]
        public void 別マップボムは可視標的位置へ一度命中し飛翔前に爆風を作らない(bool polished,int side,bool air)
        {
            using(var s=AnnexBomb378(polished,side,air))using(var lease=s.AttachPresentation()){
                long rev=s.Cards.HandRevision,gauge=s.Core.CardGauge.CurrentUnits;var card=s.Cards.SelectedCard;int power=card.GetFinalPower();Assert.IsTrue(s.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,true,true,out var error),error);Assert.AreEqual(rev+1,s.Cards.HandRevision);Assert.AreEqual(gauge-card.GetFinalCost()*OutsideCardGauge.UnitsPerPoint,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(1,s.Bombs.Count);var plan=s.Bombs.Single().Launch;Assert.IsTrue(plan.MatchesTerrain(s.Core));
                for(int n=1;n<plan.Duration;n++){s.TickTraversal(0);Assert.IsEmpty(s.BombBlasts);Assert.AreEqual(120,s.TrialTarget.CurrentHp);Assert.AreEqual(120,s.SecondTrialTarget.CurrentHp);}
                s.TickTraversal(0);Assert.IsEmpty(s.Bombs);Assert.AreEqual(1,s.BombBlasts.Count);Assert.AreEqual(side==1?120-power:120,s.TrialTarget.CurrentHp);Assert.AreEqual(side==-1?120-power:120,s.SecondTrialTarget.CurrentHp);for(int n=0;n<100;n++)s.TickTraversal(0);Assert.AreEqual(side==1?120-power:120,s.TrialTarget.CurrentHp);Assert.AreEqual(side==-1?120-power:120,s.SecondTrialTarget.CurrentHp);
            }
        }
        [TestCase(ExceedLevel.Normal)][TestCase(ExceedLevel.Lv1)][TestCase(ExceedLevel.Lv2)]
        public void 別マップボムの登録済み超越は既存性能と高速計画を引き継ぐ(ExceedLevel level)
        {
            using(var s=AnnexBomb378(level:level))using(var lease=s.AttachPresentation()){var c=s.Cards.SelectedCard;Assert.IsTrue(s.TryUseSelectedCard(c,s.Cards.HandRevision,out _));var plan=s.Bombs.Single().Launch;Assert.AreEqual(level,plan.Level);Assert.AreEqual(c.GetFinalPower(),plan.Power);Assert.AreEqual(OutsideBombLaunchData.FastTerrainDefinition,plan.DefinitionId);Assert.AreEqual(36,plan.FlightDuration);for(int n=0;n<50;n++)s.TickTraversal(0);Assert.AreEqual(Math.Max(0,120-c.GetFinalPower()),s.TrialTarget.CurrentHp);}
        }
        [Test] public void 別マップボムは爆風範囲内でも壁の反対側へ命中させない()
        {
            using(var s=AnnexBomb378(wallX:1530000))using(var lease=s.AttachPresentation()){
                BombPosition289(s,1470000,1);Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));var plan=s.Bombs.Single().Launch;long dx=s.SecondTrialTargetX-plan.ImpactX;Assert.LessOrEqual((decimal)dx*dx+(decimal)plan.ImpactHeight*plan.ImpactHeight,(decimal)OutsideBombLaunchData.Radius*OutsideBombLaunchData.Radius);Assert.IsFalse(OutsideBombOcclusion.CanReach(s.Core.TraversalProfile.Walls,plan.X,plan.ImpactX,plan.ImpactHeight,s.SecondTrialTargetX));for(int n=0;n<60;n++)s.TickTraversal(0);Assert.AreEqual(120,s.SecondTrialTarget.CurrentHp);
            }
        }
        [TestCase(0)][TestCase(2)][TestCase(3)][TestCase(8)][TestCase(39)]
        public void 別マップボムの前隙飛翔着弾保存は失敗再試行とcoldで消費命中を二重適用しない(int age)
        {
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"annex-bomb378-"+Guid.NewGuid().ToString("N"));
            try{using(var s=AnnexBomb378(startup:3))using(var cold=new OutsideExplorationSession()){
                using(var lease=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));for(int n=0;n<age;n++)s.TickTraversal(0);}
                var defs=Kick214Definitions(s);var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;var profile=new ClearReturnProfile{Revision=1,CommitId=Guid.NewGuid().ToString("N"),OutsideRecoveryPointId=OutsideTrialRoute.DoorAnnexPoint,OutsidePlayerSave=actor,OutsideRuntimeSave=runtime,OutsideItemState=new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=runtime.Key()}};var io=new Action159Io();var store=new Olca.Unity.ClearReturnFileStore(dir,io);Assert.IsFalse(store.TryWrite(0,profile,out _));io.Fail=false;Assert.IsTrue(store.TryWrite(0,profile,out var error),error);var saved=store.Read(out _);Assert.IsTrue(cold.RestoreSavedState(saved.OutsidePlayerSave,saved.OutsideRuntimeSave,OutsideTrialRoute.DoorAnnexPoint,defs,s.Core.TraversalProfile));Assert.IsFalse(cold.RestoreSavedState(saved.OutsidePlayerSave,saved.OutsideRuntimeSave,OutsideTrialRoute.DoorAnnexPoint,defs,s.Core.TraversalProfile));long rev=s.Cards.HandRevision;
                using(var a=s.AttachPresentation())using(var b=cold.AttachPresentation())for(int n=0;n<100;n++){s.TickTraversal(0);cold.TickTraversal(0);Assert.AreEqual(s.TrialTarget.CurrentHp,cold.TrialTarget.CurrentHp);Assert.AreEqual(s.Bombs.Count,cold.Bombs.Count);}Assert.AreEqual(rev,cold.Cards.HandRevision);Assert.AreEqual(80,cold.TrialTarget.CurrentHp);Assert.AreEqual(120,cold.SecondTrialTarget.CurrentHp);
            }}finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
        }
        [TestCase(21,true)][TestCase(23,true)][TestCase(20,false)][TestCase(24,false)]
        public void 別マップ任意敵AIは可視の第一標的から射程と壁を判定する(int x,bool hits)
        {
            using(var s=AnnexSword346(x:x))using(var lease=s.AttachPresentation()){
                for(int n=0;n<100;n++)s.TickTraversal(0);Assert.AreEqual(100,s.Player.CurrentHp);
                Assert.IsTrue(s.SetTrialEnemyAttack(true));Assert.IsTrue(lease.TrialEnemyAttackEnabled);
                for(int n=0;n<59;n++)s.TickTraversal(0);Assert.AreEqual(100,s.Player.CurrentHp);
                s.TickTraversal(0);Assert.AreEqual(hits?90:100,s.Player.CurrentHp);
                for(int n=0;n<89;n++)s.TickTraversal(0);Assert.AreEqual(hits?90:100,s.Player.CurrentHp);
                s.TickTraversal(0);Assert.AreEqual(hits?80:100,s.Player.CurrentHp);
                Assert.IsTrue(s.SetTrialEnemyAttack(false));for(int n=0;n<100;n++)s.TickTraversal(0);Assert.AreEqual(hits?80:100,s.Player.CurrentHp);
            }
        }
        [Test] public void 別マップ任意敵AIの残り一フレーム保存はcold後一度だけ発動し通常復帰では解除する()
        {
            using(var s=AnnexSword346(x:21))using(var cold=new OutsideExplorationSession()){
                using(var lease=s.AttachPresentation()){Assert.IsTrue(s.SetTrialEnemyAttack(true,true));for(int n=0;n<59;n++)s.TickTraversal(0);}
                var defs=Door239Definitions(s);var rt=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=rt.Id;
                Assert.AreEqual(s.Core.Frame+1,rt.TrialEnemyAttack.NextFrame);var bytes=PortableCheckpointJson.Serialize(rt);
                var copy=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(bytes);
                Assert.IsTrue(cold.RestoreSavedState(actor,copy,OutsideTrialRoute.DoorAnnexPoint,defs,s.Core.TraversalProfile));
                Assert.IsFalse(cold.RestoreSavedState(actor,copy,OutsideTrialRoute.DoorAnnexPoint,defs,s.Core.TraversalProfile));
                using(var a=s.AttachPresentation())using(var b=cold.AttachPresentation()){
                    cold.TickTraversal(0);s.TickTraversal(0);Assert.AreEqual(90,cold.Player.CurrentHp);Assert.AreEqual(s.Player.AccumulatedDamage,cold.Player.AccumulatedDamage);
                    for(int n=0;n<89;n++){cold.TickTraversal(0);s.TickTraversal(0);}Assert.AreEqual(90,cold.Player.CurrentHp);
                    cold.TickTraversal(0);s.TickTraversal(0);Assert.AreEqual(80,cold.Player.CurrentHp);
                }
                CollectionAssert.AreEqual(bytes,PortableCheckpointJson.Serialize(rt));Assert.IsNull(rt.ForRun(Guid.NewGuid().ToString("N")).TrialEnemyAttack);
                using(var normal=new OutsideExplorationSession()){normal.ClassifyStartupRestore(true);normal.RestoreForPresentation(actor,rt,OutsideTrialRoute.DoorAnnexPoint,defs,s.Core.TraversalProfile);using(var lease=normal.AttachPresentation())Assert.IsFalse(lease.TrialEnemyAttackEnabled);}
            }
        }
        [Test] public void 別マップ任意敵AIは非表示中に進まず標的撃破で停止する()
        {
            using(var s=AnnexSword346(x:21)){
                using(var lease=s.AttachPresentation()){Assert.IsTrue(s.SetTrialEnemyAttack(true));for(int n=0;n<10;n++)s.TickTraversal(0);}
                long frame=s.Core.Frame;Assert.Throws<InvalidOperationException>(()=>s.TickTraversal(0));Assert.AreEqual(frame,s.Core.Frame);
                using(var lease=s.AttachPresentation()){s.TrialTarget.TakeDamage(120,ElementType.None);for(int n=0;n<100;n++)s.TickTraversal(0);Assert.IsFalse(lease.TrialEnemyAttackEnabled);Assert.AreEqual(100,s.Player.CurrentHp);}
            }
        }
        private static void Goblin431Position(OutsideExplorationSession s,long x,long height=0)
        {
            var state=s.Core.CaptureState();state.Position=x;state.Height=height;state.SupportId=height==0?state.SupportId:null;state.Velocity=0;state.Moving=false;
            typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{state});
        }
        [TestCase(20,-1)][TestCase(24,1)]
        public void Goblin431接近は現在位置を共有し予告中の向きを固定する(int x,int facing)
        {
            using(var s=AnnexSword346(x:x))using(var l=s.AttachPresentation()){
                Assert.IsTrue(l.StartGoblinTrial());long first=l.FirstTargetX;s.TickTraversal(0);Assert.AreEqual(first+facing*OutsideGoblinTrialData.Speed,l.FirstTargetX);
                for(int n=0;n<100&&l.GoblinTrial.Phase==OutsideGoblinPhase.Approach;n++)s.TickTraversal(0);
                Assert.AreEqual(OutsideGoblinPhase.Windup,l.GoblinTrial.Phase);Assert.AreEqual(facing,l.GoblinTrial.Facing);long locked=l.FirstTargetX;
                Goblin431Position(s,locked-facing*72000);for(int n=0;n<24;n++)s.TickTraversal(0);
                Assert.AreEqual(OutsideGoblinPhase.Strike,l.GoblinTrial.Phase);Assert.AreEqual(facing,l.GoblinTrial.Facing);Assert.AreEqual(locked,l.FirstTargetX);Assert.AreEqual(100,s.Player.CurrentHp);
            }
        }
        [TestCase(false)][TestCase(true)]
        public void Goblin431振り下ろしは一回だけで空中回避後は反撃時間を残す(bool air)
        {
            using(var s=AnnexSword346(x:21))using(var l=s.AttachPresentation()){
                Assert.IsTrue(l.StartGoblinTrial());for(int n=0;n<100&&l.GoblinTrial.Phase==OutsideGoblinPhase.Approach;n++)s.TickTraversal(0);
                for(int n=0;n<23;n++)s.TickTraversal(0);if(air)Goblin431Position(s,s.Core.Position,180000);s.TickTraversal(0);
                Assert.AreEqual(air?100:90,s.Player.CurrentHp);Assert.AreEqual(OutsideGoblinPhase.Strike,l.GoblinTrial.Phase);if(air)Goblin431Position(s,s.Core.Position,0);
                for(int n=0;n<6;n++)s.TickTraversal(0);Assert.AreEqual(OutsideGoblinPhase.Recovery,l.GoblinTrial.Phase);
                int hp=s.Player.CurrentHp;for(int n=0;n<47;n++)s.TickTraversal(0);Assert.AreEqual(hp,s.Player.CurrentHp);Assert.AreEqual(OutsideGoblinPhase.Recovery,l.GoblinTrial.Phase);
                s.TickTraversal(0);Assert.AreEqual(OutsideGoblinPhase.Approach,l.GoblinTrial.Phase);
            }
        }
        [TestCase(1)][TestCase(15)][TestCase(25)][TestCase(31)]
        public void Goblin431途中保存は位相位置と次の命中を厳密復元する(int ticks)
        {
            using(var s=AnnexSword346(x:21))using(var cold=new OutsideExplorationSession()){
                var defs=Door239Definitions(s);using(var l=s.AttachPresentation()){Assert.IsTrue(l.StartGoblinTrial());for(int n=0;n<ticks;n++)s.TickTraversal(0);}
                var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                var round=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(PortableCheckpointJson.Serialize(runtime));
                Assert.IsTrue(cold.RestoreSavedState(actor,round,OutsideTrialRoute.DoorAnnexPoint,defs,s.Core.TraversalProfile));
                using(var a=s.AttachPresentation())using(var b=cold.AttachPresentation())for(int n=0;n<80;n++){
                    Assert.AreEqual(a.GoblinTrial.Phase,b.GoblinTrial.Phase);Assert.AreEqual(a.GoblinTrial.Age,b.GoblinTrial.Age);Assert.AreEqual(a.FirstTargetX,b.FirstTargetX);Assert.AreEqual(s.Player.CurrentHp,cold.Player.CurrentHp);s.TickTraversal(0);cold.TickTraversal(0);
                }
                Assert.AreEqual(runtime.GoblinTrial.X,runtime.ForRun(Guid.NewGuid().ToString("N")).GoblinTrial.X);Assert.IsNotNull(runtime.GoblinTrial);
            }
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)]
        public void Goblin431不正な定義と地形と旧AI併存を復元前に拒否する(int kind)
        {
            using(var s=AnnexSword346(x:21))using(var cold=new OutsideExplorationSession()){
                var defs=Door239Definitions(s);using(var l=s.AttachPresentation())Assert.IsTrue(l.StartGoblinTrial());var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                if(kind==0)runtime.GoblinTrial.Facing=0;if(kind==1)runtime.GoblinTrial.X=24*60000;if(kind==2)runtime.GoblinTrial.DefinitionId="unknown";if(kind==3)runtime.GoblinTrial.Age=24;if(kind==4)runtime.TrialEnemyAttack=new OutsideTrialEnemyAttackData{NextFrame=s.Core.Frame+60};
                Assert.Throws<ArgumentException>(()=>cold.RestoreSavedState(actor,runtime,OutsideTrialRoute.DoorAnnexPoint,defs,s.Core.TraversalProfile));Assert.IsNull(cold.Player);
            }
        }
        [Test] public void Goblin431同じ攻撃フレームで撃破すると敵の振り下ろしは消え死位置を保存する()
        {
            using(var s=AnnexSword346(x:21)){
                using(var l=s.AttachPresentation()){
                    int power=s.Cards.SelectedCard.GetFinalPower(s.Player.AttackPower);s.TrialTarget.TakeDamage(120-power,ElementType.None);Assert.IsTrue(l.StartGoblinTrial());
                    for(int n=0;n<100&&l.GoblinTrial.Phase==OutsideGoblinPhase.Approach;n++)s.TickTraversal(0);for(int n=0;n<16;n++)s.TickTraversal(0);long x=l.FirstTargetX;
                    Assert.IsTrue(s.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,true,true,out var error),error);for(int n=0;n<7;n++){s.TickTraversal(0);Assert.IsFalse(s.TrialTarget.IsDead);}s.TickTraversal(0);
                    Assert.IsTrue(s.TrialTarget.IsDead);Assert.AreEqual(100,s.Player.CurrentHp);Assert.AreEqual(OutsideGoblinPhase.Dead,l.GoblinTrial.Phase);Assert.AreEqual(x,l.FirstTargetX);
                }
                Assert.DoesNotThrow(()=>s.CaptureRuntime(Door239Definitions(s)));
            }
        }
        [Test] public void Goblin431壁の手前で接近が止まり壁越しに攻撃しない()
        {
            using(var s=AnnexSword346(x:20,wallX:21*60000))using(var l=s.AttachPresentation()){
                Assert.IsTrue(l.StartGoblinTrial());for(int n=0;n<200;n++)s.TickTraversal(0);Assert.Greater(l.FirstTargetX,21*60000+24000);Assert.AreEqual(100,s.Player.CurrentHp);Assert.AreEqual(OutsideGoblinPhase.Approach,l.GoblinTrial.Phase);
            }
        }
        [Test] public void Goblin431旧AIは自動昇格せず新モード中の旧切替と非表示の時計を止める()
        {
            using(var s=AnnexSword346(x:21)){
                using(var l=s.AttachPresentation()){Assert.IsNull(l.GoblinTrial);Assert.IsTrue(s.SetTrialEnemyAttack(true));Assert.IsNull(l.GoblinTrial);Assert.IsTrue(l.StartGoblinTrial());Assert.IsFalse(l.TrialEnemyAttackEnabled);Assert.IsFalse(s.SetTrialEnemyAttack(true));Assert.IsFalse(l.StartGoblinTrial());}
                long frame=s.Core.Frame;Assert.Throws<InvalidOperationException>(()=>s.TickTraversal(0));Assert.AreEqual(frame,s.Core.Frame);
                s.RecoverOutside(OutsideTrialRoute.DoorAnnexPoint);using(var l=s.AttachPresentation())Assert.IsNull(l.GoblinTrial);
            }
        }
        [Test] public void Goblin431移動した敵への接触は古い初期位置を使わない()
        {
            using(var s=AnnexSword346(x:20))using(var l=s.AttachPresentation()){
                Assert.IsTrue(l.StartGoblinTrial());for(int n=0;n<70;n++)s.TickTraversal(0);long x=l.FirstTargetX;
                Goblin431Position(s,x-54000);s.TickTraversal(0);Assert.AreEqual(90,s.Player.CurrentHp);Assert.Less(x,1350000);Assert.AreEqual(120,s.TrialTarget.CurrentHp);
            }
        }
        [Test] public void Goblin431接近は左端を越えず現在位置へのソードが当たる()
        {
            using(var s=AnnexSword346(x:18))using(var l=s.AttachPresentation()){
                Assert.IsTrue(l.StartGoblinTrial());for(int n=0;n<150;n++)s.TickTraversal(0);Assert.AreEqual(OutsideGoblinTrialData.MinX,l.FirstTargetX);
                int hp=s.TrialTarget.CurrentHp;Assert.IsTrue(s.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,true,true,out var error),error);for(int n=0;n<8;n++)s.TickTraversal(0);Assert.Less(s.TrialTarget.CurrentHp,hp);Assert.AreEqual(100,s.Player.CurrentHp);
            }
        }
        private static OutsideExplorationSession Slime432(bool contact=false)
        {
            if(!contact)return AnnexSword346(x:21);
            var s=new OutsideExplorationSession(trialContactDamage:true);s.TryConfigureTraversal(OutsideTraversalProfile.ValidationWall(true));s.TryInitializePlayer(()=>new PlayerCharacter(100));s.RecoverOutside(OutsideTrialRoute.DoorAnnexPoint);Goblin431Position(s,21*60000);return s;
        }
        private static void Slime432Flight(OutsideExplorationSession s,int age)
        {
            using(var l=s.AttachPresentation()){Assert.IsTrue(l.StartSlimeTrial());s.TickTraversal(0);for(int n=0;n<30+age;n++)s.TickTraversal(0);Assert.AreEqual(OutsideSlimePhase.Flight,l.SlimeTrial.Phase);Assert.AreEqual(age,l.SlimeTrial.Age);}
        }
        [Test] public void Slime432着地点を固定して同じ整数軌道で上昇下降し着地からだけ硬直に入る()
        {
            using(var s=Slime432())using(var l=s.AttachPresentation()){
                Assert.IsTrue(l.StartSlimeTrial());s.TickTraversal(0);Assert.AreEqual(OutsideSlimePhase.Squash,l.SlimeTrial.Phase);Assert.AreEqual(21*60000,l.SlimeTrial.LandingX);Goblin431Position(s,23*60000);
                for(int n=0;n<30;n++)s.TickTraversal(0);Assert.AreEqual(OutsideSlimePhase.Flight,l.SlimeTrial.Phase);Assert.AreEqual(0,l.FirstTargetHeight);Assert.AreEqual(1350000,l.FirstTargetX);
                for(int n=0;n<18;n++)s.TickTraversal(0);Assert.AreEqual(OutsideSlimeTrialData.Peak,l.FirstTargetHeight);Assert.AreEqual(1305000,l.FirstTargetX);Assert.AreEqual(21*60000,l.SlimeTrial.LandingX);
                for(int n=0;n<17;n++)s.TickTraversal(0);Assert.Greater(l.FirstTargetHeight,0);Assert.AreEqual(OutsideSlimePhase.Flight,l.SlimeTrial.Phase);s.TickTraversal(0);Assert.AreEqual(0,l.FirstTargetHeight);Assert.AreEqual(21*60000,l.FirstTargetX);Assert.AreEqual(OutsideSlimePhase.Recovery,l.SlimeTrial.Phase);Assert.AreEqual(100,s.Player.CurrentHp);
                for(int n=0;n<59;n++)s.TickTraversal(0);Assert.AreEqual(OutsideSlimePhase.Recovery,l.SlimeTrial.Phase);s.TickTraversal(0);Assert.AreEqual(OutsideSlimePhase.Idle,l.SlimeTrial.Phase);
            }
        }
        [TestCase(false)][TestCase(true)]
        public void Slime432着地の一打は待機で受け高い足元なら回避し硬直中に連打しない(bool air)
        {
            using(var s=Slime432()){
                Slime432Flight(s,35);using(var l=s.AttachPresentation()){
                    Assert.AreEqual(100,s.Player.CurrentHp);if(air)Goblin431Position(s,s.Core.Position,180000);s.TickTraversal(0);Assert.AreEqual(air?100:90,s.Player.CurrentHp);Assert.AreEqual(OutsideSlimePhase.Recovery,l.SlimeTrial.Phase);if(air)Goblin431Position(s,s.Core.Position,0);int hp=s.Player.CurrentHp;for(int n=0;n<59;n++)s.TickTraversal(0);Assert.AreEqual(hp,s.Player.CurrentHp);
                }
            }
        }
        [Test] public void Slime432予定地点から退いて着地を待ち硬直へソード反撃できる()
        {
            using(var s=Slime432()){
                Slime432Flight(s,0);using(var l=s.AttachPresentation()){
                    Goblin431Position(s,19*60000);for(int n=0;n<36;n++)s.TickTraversal(0);Assert.AreEqual(100,s.Player.CurrentHp);Assert.AreEqual(OutsideSlimePhase.Recovery,l.SlimeTrial.Phase);
                    Assert.IsTrue(s.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,true,true,out var error),error);for(int n=0;n<8;n++)s.TickTraversal(0);Assert.Less(s.TrialTarget.CurrentHp,120);Assert.AreEqual(100,s.Player.CurrentHp);
                }
            }
        }
        [Test] public void Slime432空中の実位置は接触にも使い頭より上なら床の接触を作らない()
        {
            using(var s=Slime432(true)){
                Slime432Flight(s,18);using(var l=s.AttachPresentation()){
                    Goblin431Position(s,l.FirstTargetX);s.TickTraversal(0);Assert.AreEqual(100,s.Player.CurrentHp);Goblin431Position(s,l.FirstTargetX,180000);s.TickTraversal(0);Assert.AreEqual(90,s.Player.CurrentHp);
                }
                var runtime=s.CaptureRuntime(null);Assert.AreEqual(s.Core.Frame+60,runtime.TrialContact.NextFrame);Assert.AreEqual(0,runtime.TrialContact.SecondNextFrame);
            }
        }
        [Test] public void Slime432地上ソードは跳躍頂点近くの敵に床の判定を作らない()
        {
            using(var s=Slime432()){
                Slime432Flight(s,18);using(var l=s.AttachPresentation()){
                    Goblin431Position(s,l.FirstTargetX-2*60000);Assert.IsTrue(s.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,true,true,out var error),error);for(int n=0;n<8;n++)s.TickTraversal(0);Assert.Greater(l.FirstTargetHeight,90000);Assert.AreEqual(120,s.TrialTarget.CurrentHp);Assert.IsFalse(s.TrialStrike.Hit);
                }
            }
        }
        [TestCase(1)][TestCase(20)][TestCase(31)][TestCase(49)][TestCase(67)][TestCase(82)]
        public void Slime432途中保存は整数軌道と一回限りの着地打撃を厳密復元する(int ticks)
        {
            using(var s=Slime432())using(var cold=new OutsideExplorationSession()){
                var defs=Door239Definitions(s);using(var l=s.AttachPresentation()){Assert.IsTrue(l.StartSlimeTrial());for(int n=0;n<ticks;n++)s.TickTraversal(0);}
                var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;var round=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(PortableCheckpointJson.Serialize(runtime));Assert.IsTrue(cold.RestoreSavedState(actor,round,OutsideTrialRoute.DoorAnnexPoint,defs,s.Core.TraversalProfile));
                Assert.IsNotNull(runtime.ForRun(Guid.NewGuid().ToString("N")).SlimeTrial);
                using(var a=s.AttachPresentation())using(var b=cold.AttachPresentation())for(int n=0;n<150;n++){
                    Assert.AreEqual(a.FirstTargetX,b.FirstTargetX);Assert.AreEqual(a.FirstTargetHeight,b.FirstTargetHeight);Assert.AreEqual(a.SlimeTrial.Phase,b.SlimeTrial.Phase);Assert.AreEqual(a.SlimeTrial.Age,b.SlimeTrial.Age);Assert.AreEqual(s.Player.CurrentHp,cold.Player.CurrentHp);s.TickTraversal(0);cold.TickTraversal(0);
                }
            }
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)][TestCase(6)][TestCase(7)]
        public void Slime432不正な位相や別AIの同時保存を採用前に拒否する(int kind)
        {
            using(var s=Slime432())using(var cold=new OutsideExplorationSession()){
                var defs=Door239Definitions(s);using(var l=s.AttachPresentation())Assert.IsTrue(l.StartSlimeTrial());var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                if(kind==0)runtime.SlimeTrial.Age=1;if(kind==1)runtime.SlimeTrial.LandingX=24*60000;if(kind==2)runtime.SlimeTrial.DefinitionId="unknown";if(kind==3)runtime.GoblinTrial=new OutsideGoblinTrialData{X=1350000};if(kind==4)runtime.TrialEnemyAttack=new OutsideTrialEnemyAttackData{NextFrame=s.Core.Frame+60};if(kind==5)runtime.SlimeTrial.DeadHeight=1;if(kind==6)runtime.SlimeTrial.LandingX=20*60000;if(kind==7){runtime.SlimeTrial.Phase=OutsideSlimePhase.Recovery;runtime.SlimeTrial.LandingX=20*60000;}
                Assert.Throws<ArgumentException>(()=>cold.RestoreSavedState(actor,runtime,OutsideTrialRoute.DoorAnnexPoint,defs,s.Core.TraversalProfile));Assert.IsNull(cold.Player);
            }
        }
        [Test] public void Slime432空中撃破は死位置と高さを保ち着地攻撃を出さない()
        {
            using(var s=Slime432()){
                Slime432Flight(s,18);long x,y;using(var l=s.AttachPresentation()){x=l.FirstTargetX;y=l.FirstTargetHeight;s.TrialTarget.TakeDamage(120,ElementType.None);s.TickTraversal(0);Assert.AreEqual(OutsideSlimePhase.Dead,l.SlimeTrial.Phase);Assert.AreEqual(x,l.FirstTargetX);Assert.AreEqual(y,l.FirstTargetHeight);for(int n=0;n<60;n++)s.TickTraversal(0);Assert.AreEqual(100,s.Player.CurrentHp);}
                Assert.DoesNotThrow(()=>s.CaptureRuntime(Door239Definitions(s)));
            }
        }
        [Test] public void Slime432着地と同Tickのソード撃破は着地打撃を取り消す()
        {
            using(var s=Slime432()){
                int power=s.Cards.SelectedCard.GetFinalPower(s.Player.AttackPower);s.TrialTarget.TakeDamage(120-power,ElementType.None);Slime432Flight(s,28);
                using(var l=s.AttachPresentation()){Assert.IsTrue(s.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,true,true,out var error),error);for(int n=0;n<7;n++)s.TickTraversal(0);Assert.IsFalse(s.TrialTarget.IsDead);s.TickTraversal(0);Assert.IsTrue(s.TrialTarget.IsDead);Assert.AreEqual(100,s.Player.CurrentHp);Assert.AreEqual(OutsideSlimePhase.Dead,l.SlimeTrial.Phase);}
            }
        }
        [Test] public void Slime432壁を跨ぐ跳躍は始めず既存の枠と他AIを保つ()
        {
            using(var s=AnnexSword346(x:20,wallX:21*60000))using(var l=s.AttachPresentation()){
                Assert.IsTrue(l.StartSlimeTrial());Assert.IsFalse(l.StartGoblinTrial());Assert.IsFalse(s.SetTrialEnemyAttack(true));for(int n=0;n<150;n++)s.TickTraversal(0);Assert.AreEqual(OutsideSlimePhase.Idle,l.SlimeTrial.Phase);Assert.AreEqual(1350000,l.FirstTargetX);Assert.AreEqual(1560000,l.SecondTargetX);Assert.AreEqual(100,s.Player.CurrentHp);
            }
        }
        [Test] public void Slime432実接触の初回を着地と重ねると既存二経路の合計20を受ける()
        {
            using(var s=Slime432(true)){
                Slime432Flight(s,0);using(var l=s.AttachPresentation()){Goblin431Position(s,19*60000);for(int n=0;n<35;n++)s.TickTraversal(0);Assert.AreEqual(100,s.Player.CurrentHp);Goblin431Position(s,21*60000);s.TickTraversal(0);Assert.AreEqual(80,s.Player.CurrentHp);Assert.AreEqual(OutsideSlimePhase.Recovery,l.SlimeTrial.Phase);}
                var runtime=s.CaptureRuntime(null);Assert.AreEqual(s.Core.Frame+60,runtime.TrialContact.NextFrame);Assert.AreEqual(0,runtime.TrialContact.SecondNextFrame);
            }
        }
        private static OutsideExplorationSession AnnexSword346(string id="sword",int x=20,int facing=1,bool air=false,long wallBottom=0,long wallTop=60000000,long wallX=24*60000,int stagger=0)
        {
            var s=new OutsideExplorationSession();var p=OutsideTraversalProfile.ValidationWall(true);
            Assert.IsTrue(s.TryConfigureTraversal(new OutsideTraversalProfile("annex-sword346",p.DashSpeedPerSecond,p.DashFrames,p.DashCooldownFrames,p.DashResetFrames,p.DashJumpSpeedPerSecond,p.BodyHalfWidth,p.BodyHeight,p.WallSlidePerFrame,p.WallKickVelocity,p.WallKickSpeedPerSecond,p.WallKickPushFrames,p.WallKickMotionFrames,true,new OutsideValidationWall("wall346",wallX,wallBottom,wallTop))));
            s.TryInitializePlayer(()=>new PlayerCharacter(100,staggerDurationFrames:stagger));var f=new Olca.Application.Battle.SimpleCardFactory();var cards=f.CreateTrialInitialLoadout().Outside.ToArray();if(id=="fire_sword")cards[0]=f.CreateById(id);Assert.IsTrue(s.QueueSelectedDeck("annex-sword346",cards,Owned(cards),new SeededBattleRandom(346),out var error),error);Walk155(s,10*60000);s.RecoverOutside(OutsideTrialRoute.DoorAnnexPoint);
            using(var lease=s.AttachPresentation())for(int n=0;n<60;n++)s.TickTraversal(1);
            for(int n=0;n<1000&&!s.Cards.Hand.Any(c=>c.Id==id);n++)s.Cards.Reload();Assert.IsTrue(s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id==id)));
            var state=s.Core.CaptureState();state.Position=x*60000;state.Facing=facing;state.Moving=false;state.MovementFrame=0;if(air){state.Height=60000;state.SupportId=null;state.Velocity=0;}typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{state});s.EnableTrialCardPolish();return s;
        }
        [TestCase("sword",1,false)][TestCase("sword",-1,false)][TestCase("sword",1,true)][TestCase("sword",-1,true)]
        [TestCase("fire_sword",1,false)][TestCase("fire_sword",-1,true)]
        [TestCase(TrialInitialCardDefinitions.WideSword,1,false)][TestCase(TrialInitialCardDefinitions.WideSword,-1,true)]
        [TestCase(TrialInitialCardDefinitions.Spear,1,false)][TestCase(TrialInitialCardDefinitions.Spear,-1,true)]
        public void 別マップソードは可視の標的位置へ既存威力を一度だけ与え使用消費と前隙を保つ(string id,int facing,bool air)
        {
            using(var s=AnnexSword346(id,facing==1?20:23,facing,air))using(var lease=s.AttachPresentation()){
                var card=s.Cards.SelectedCard;int power=card.GetFinalPower(s.Player.AttackPower);long rev=s.Cards.HandRevision,gauge=s.Core.CardGauge.CurrentUnits;
                Assert.AreEqual(OutsideCardUseRestriction.None,s.SelectedCardRestriction);Assert.IsFalse(s.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,false,true,out _));Assert.AreEqual(rev,s.Cards.HandRevision);s.TickTraversal(0);
                Assert.IsTrue(s.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,true,true,out var error),error);Assert.AreEqual(rev+1,s.Cards.HandRevision);Assert.AreEqual(gauge-card.GetFinalCost()*OutsideCardGauge.UnitsPerPoint,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(120,s.TrialTarget.CurrentHp);
                for(int n=0;n<7;n++)s.TickTraversal(0);Assert.AreEqual(120,s.TrialTarget.CurrentHp);s.TickTraversal(0);Assert.AreEqual(Math.Max(0,120-power),s.TrialTarget.CurrentHp);Assert.AreEqual(120,s.SecondTrialTarget.CurrentHp);Assert.IsTrue(s.TrialStrike.Hit);
                for(int n=0;n<40;n++)s.TickTraversal(0);Assert.AreEqual(Math.Max(0,120-power),s.TrialTarget.CurrentHp);Assert.IsFalse(s.IsAttacking);Assert.AreEqual(rev+1,s.Cards.HandRevision);
            }
        }
        [TestCase(0L,72000L,false)][TestCase(0L,71999L,true)][TestCase(72000L,80000L,false)][TestCase(72001L,80000L,true)]
        public void 別マップソードの壁上下端は射撃と同じ試用中心高で包含判定する(long bottom,long top,bool hits)
        {
            using(var s=AnnexSword346(x:23,wallBottom:bottom,wallTop:top))using(var lease=s.AttachPresentation()){
                var card=s.Cards.SelectedCard;Assert.IsTrue(s.TryUseSelectedCard(card,s.Cards.HandRevision,out var error),error);for(int n=0;n<30;n++)s.TickTraversal(0);
                Assert.AreEqual(120,s.TrialTarget.CurrentHp);Assert.AreEqual(hits?120-card.GetFinalPower(s.Player.AttackPower):120,s.SecondTrialTarget.CurrentHp);Assert.AreEqual(hits,s.TrialStrike.Hit);
            }
        }
        [Test] public void 別マップソードは壁手前の敵を左向きにも命中し壁向こうへ貫通しない()
        {
            using(var s=AnnexSword346(TrialInitialCardDefinitions.Spear,27,-1))using(var lease=s.AttachPresentation()){
                var card=s.Cards.SelectedCard;Assert.IsTrue(s.TryUseSelectedCard(card,s.Cards.HandRevision,out _));for(int n=0;n<30;n++)s.TickTraversal(0);Assert.AreEqual(120,s.TrialTarget.CurrentHp);Assert.AreEqual(120-card.GetFinalPower(s.Player.AttackPower),s.SecondTrialTarget.CurrentHp);
            }
        }
        [Test] public void 別マップソードの壁と標的が同じ位置なら壁を優先して命中しない()
        {
            using(var s=AnnexSword346(wallX:1350000))using(var lease=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));for(int n=0;n<30;n++)s.TickTraversal(0);Assert.AreEqual(120,s.TrialTarget.CurrentHp);Assert.AreEqual(120,s.SecondTrialTarget.CurrentHp);Assert.IsFalse(s.TrialStrike.Hit);}
        }
        [TestCase(1,false)][TestCase(8,false)][TestCase(12,false)][TestCase(1,true)][TestCase(12,true)]
        public void 別マップソードの前隙と命中済み保存は失敗再試行とcoldで消費命中を二重適用しない(int age,bool blocked)
        {
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"annex-sword346-"+Guid.NewGuid().ToString("N"));
            try{using(var s=AnnexSword346(x:blocked?23:20))using(var cold=new OutsideExplorationSession()){
                int power=s.Cards.SelectedCard.GetFinalPower(s.Player.AttackPower);using(var lease=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));for(int n=0;n<age;n++)s.TickTraversal(0);}
                var defs=Door239Definitions(s);var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;long rev=s.Cards.HandRevision;var plan=new ClearReturnProfile{Revision=1,CommitId=Guid.NewGuid().ToString("N"),OutsideRecoveryPointId=OutsideTrialRoute.DoorAnnexPoint,OutsideRuntimeSave=runtime,OutsidePlayerSave=actor,OutsideItemState=new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=runtime.Key()}};var io=new Action159Io();var store=new Olca.Unity.ClearReturnFileStore(dir,io);Assert.IsFalse(store.TryWrite(0,plan,out _));Assert.IsFalse(System.IO.File.Exists(store.ActivePath));io.Fail=false;Assert.IsTrue(store.TryWrite(0,plan,out var error),error);var bytes=System.IO.File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryWrite(0,plan,out _));CollectionAssert.AreEqual(bytes,System.IO.File.ReadAllBytes(store.ActivePath));var saved=store.Read(out _);Assert.IsTrue(cold.TryConfigureTraversal(s.Core.TraversalProfile));Assert.IsTrue(cold.RestoreSavedState(saved.OutsidePlayerSave,saved.OutsideRuntimeSave,OutsideTrialRoute.DoorAnnexPoint,defs));Assert.IsFalse(cold.RestoreSavedState(saved.OutsidePlayerSave,saved.OutsideRuntimeSave,OutsideTrialRoute.DoorAnnexPoint,defs));using(var lease=cold.AttachPresentation())for(int n=0;n<50;n++)cold.TickTraversal(0);Assert.AreEqual(blocked?120:120-power,cold.TrialTarget.CurrentHp);Assert.AreEqual(120,cold.SecondTrialTarget.CurrentHp);Assert.AreEqual(rev,cold.Cards.HandRevision);Assert.IsFalse(cold.IsAttacking);
            }}finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)]
        public void 通常マップ帰着と操作範囲の右端は登録済み全地形で待機しても被弾しない(int profileIndex)
        {
            var profiles=new[]{OutsideTraversalProfile.ValidationWater,OutsideTraversalProfile.ValidationDoubleJump,OutsideTraversalProfile.ValidationPit,OutsideTraversalProfile.ValidationWall(true),OutsideTraversalProfile.ValidationWall(false),OutsideTraversalProfile.ValidationDash};
            foreach(long offset in new[]{0L,OutsideTrialRoute.DoorRadius})using(var s=new OutsideExplorationSession(true)){
                Assert.IsTrue(s.TryConfigureTraversal(profiles[profileIndex]));s.TryInitializePlayer(()=>new PlayerCharacter(100));s.RecoverOutside(OutsideTrialRoute.DoorHomePoint);var state=s.Core.CaptureState();state.Position+=offset;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{state});
                Assert.Greater(OutsideExplorationSession.TrialTargetX-s.Core.Position,OutsideExplorationSession.TrialContactHalfWidth+s.Core.TraversalProfile.BodyHalfWidth);Assert.IsTrue(OutsideTrialRoute.CanUseDoor(s.Core));
                using(var lease=s.AttachPresentation()){for(int n=0;n<600;n++)s.TickTraversal(0);Assert.AreEqual(100,s.Player.CurrentHp);Assert.IsTrue(OutsideTrialRoute.CanUseDoor(s.Core));for(int n=0;n<20;n++)s.TickTraversal(1);Assert.Less(s.Player.CurrentHp,100,"敵へ近づく既存接触ダメージは維持");}
            }
        }
        [TestCase(false)][TestCase(true)] public void 通常マップ帰着の旧十七半world保存は厳密復元で維持し通常再開だけ安全地点へ戻す(bool normalContinue)
        {
            using(var source=new OutsideExplorationSession(true))using(var cold=new OutsideExplorationSession(true)){
                source.TryInitializePlayer(()=>new PlayerCharacter(100));source.RecoverOutside(OutsideTrialRoute.DoorHomePoint);var state=source.Core.CaptureState();state.Position=1050000;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(source.Core,new object[]{state});source.Player.SetHp(37);
                var runtime=source.CaptureRuntime();var actor=OutsidePlayerSaveData.Capture(source.Player);actor.Id=runtime.Id;var before=PortableCheckpointJson.Serialize(runtime);cold.ClassifyStartupRestore(normalContinue);Assert.IsTrue(cold.RestoreForPresentation(actor,runtime,OutsideTrialRoute.DoorHomePoint));Assert.AreEqual(normalContinue?OutsideTrialRoute.HomeDoorX:1050000,cold.Core.Position);Assert.AreEqual(normalContinue?100:37,cold.Player.CurrentHp);
                using(var lease=cold.AttachPresentation()){cold.TickTraversal(0);Assert.AreEqual(normalContinue?100:27,cold.Player.CurrentHp);}
                CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(runtime));Assert.AreEqual(37,actor.Player.Hp);
            }
        }
        [Test] public void 通常マップ帰着の扉保存失敗と再試行は元の別マップを維持し成功後だけ安全に帰る()
        {
            using(var s=new OutsideExplorationSession(true)){
                s.TryInitializePlayer(()=>new PlayerCharacter(100));var cards=new Olca.Application.Battle.SimpleCardFactory().CreateTrialInitialLoadout().Outside.ToArray();Assert.IsTrue(s.QueueSelectedDeck("arrival337",cards,Owned(cards),new SeededBattleRandom(337),out _));Walk155(s,10*OutsideMovementDefinition.UnitsPerWorldUnit);s.RecoverOutside(OutsideTrialRoute.DoorAnnexPoint);var defs=Door239Definitions(s);var store=new Style231Store{Fail=true};var save=new ClearReturnSession(store);
                using(var lease=s.AttachPresentation()){var actor=s.Player;long frame=s.Core.Frame;Assert.IsFalse(s.TryTravelThroughDoor(save,defs,out _));Assert.AreSame(actor,s.Player);Assert.IsTrue(lease.IsCurrent);Assert.AreEqual(OutsideTrialRoute.AnnexMapId,s.Core.TrialMapId);Assert.AreEqual(frame,s.Core.Frame);store.Fail=false;Assert.IsTrue(s.TryTravelThroughDoor(save,defs,out var error),error);Assert.IsFalse(lease.IsCurrent);}
                Assert.IsNull(s.Core.TrialMapId);Assert.AreEqual(OutsideTrialRoute.HomeDoorX,s.Core.Position);Assert.AreEqual(OutsideTrialRoute.HomeDoorX,save.Snapshot.OutsideRuntimeSave.Core.Position);Assert.AreEqual(OutsideTrialRoute.DoorHomePoint,save.Snapshot.OutsideRecoveryPointId);
                using(var lease=s.AttachPresentation())for(int n=0;n<600;n++)s.TickTraversal(0);Assert.AreEqual(100,s.Player.CurrentHp);
            }
        }

        [Test] public void 試用未知マップへ偽装したソード途中保存は元Sessionを変えず拒否する()
        {
            using(var s=Sword161(startup:3,recovery:8))using(var cold=Heal158()){
                using(var lease=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));s.TickTraversal(0);}
                var defs=Door239Definitions(s);var runtime=s.CaptureRuntime(defs);runtime.Core.TrialMapId="unregistered-map";var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                var before=cold.CaptureRuntime(Door239Definitions(cold));var prior=cold.Player;var cards=cold.Cards;
                Assert.Throws<ArgumentException>(()=>cold.RestoreSavedState(actor,runtime,OutsideTrialRoute.DoorAnnexPoint,defs));
                var after=cold.CaptureRuntime(Door239Definitions(cold));after.Id=before.Id;Assert.AreEqual(before.Key(),after.Key());Assert.AreSame(prior,cold.Player);Assert.AreSame(cards,cold.Cards);
            }
        }
        [TestCase(5,false)][TestCase(6,true)]
        public void 試用別マップのヒール予約も六frame境界を維持する(int pressAge,bool starts)
        {
            using(var s=AnnexSupport335("heal",3,8))using(var lease=s.AttachPresentation()){
                for(int n=0;n<1000&&s.Cards.Hand.Count(c=>c.Id=="heal")<2;n++)s.Cards.Reload();Assert.AreEqual(2,s.Cards.Hand.Count(c=>c.Id=="heal"));
                s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="heal"));s.Player.SetHp(10);Assert.IsTrue(s.TryUseSelectedHealingCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="heal"));long rev=s.Cards.HandRevision;
                for(int n=1;n<=11;n++){s.TickTraversal(0);s.ProcessCardUseInput(n==pressAge,false,false,0,0,out _);}
                // 予約後6frame目の開始に失効する。age5は期限切れ、age6は5frame後の終了で開始。
                Assert.AreEqual(starts?rev+1:rev,s.Cards.HandRevision);Assert.AreEqual(starts,s.IsAttacking);
            }
        }
        [TestCase(false)][TestCase(true)] public void 試用別マップのヒール保存失敗再試行はcoldで回復を重複しない(bool applied)
        {
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"annex335-"+Guid.NewGuid().ToString("N"));
            try{using(var s=AnnexSupport335("heal",3,8))using(var cold=new OutsideExplorationSession()){
                s.Player.SetHp(50);using(var lease=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));for(int n=0;n<(applied?3:1);n++)s.TickTraversal(0);}
                var defs=Door239Definitions(s);var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;long rev=s.Cards.HandRevision;var plan=new ClearReturnProfile{Revision=1,CommitId=Guid.NewGuid().ToString("N"),OutsideRecoveryPointId=OutsideTrialRoute.DoorAnnexPoint,OutsideRuntimeSave=runtime,OutsidePlayerSave=actor,OutsideItemState=new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=runtime.Key()}};
                var io=new Action159Io();var store=new Olca.Unity.ClearReturnFileStore(dir,io);Assert.IsFalse(store.TryWrite(0,plan,out _));Assert.IsFalse(System.IO.File.Exists(store.ActivePath));io.Fail=false;Assert.IsTrue(store.TryWrite(0,plan,out var error),error);var bytes=System.IO.File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryWrite(0,plan,out _));CollectionAssert.AreEqual(bytes,System.IO.File.ReadAllBytes(store.ActivePath));var saved=store.Read(out _);Assert.IsTrue(cold.RestoreSavedState(saved.OutsidePlayerSave,saved.OutsideRuntimeSave,saved.OutsideRecoveryPointId,defs));Assert.IsFalse(cold.RestoreSavedState(saved.OutsidePlayerSave,saved.OutsideRuntimeSave,saved.OutsideRecoveryPointId,defs));using(var lease=cold.AttachPresentation()){for(int n=0;n<20;n++)cold.TickTraversal(0);}Assert.AreEqual(70,cold.Player.CurrentHp);Assert.AreEqual(rev,cold.Cards.HandRevision);
            }}finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
        }
        private static OutsideExplorationSession AnnexSupport335(string id,int startup=0,int recovery=0)
        {
            var s=Heal158(startup,recovery);s.RecoverOutside(OutsideTrialRoute.DoorAnnexPoint);
            using(var lease=s.AttachPresentation()){for(int n=0;n<60;n++)s.TickTraversal(1);}
            for(int n=0;n<200&&!s.Cards.Hand.Any(c=>c.Id==id);n++)s.Cards.Reload();
            Assert.IsTrue(s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id==id)));return s;
        }
        [TestCase("heal",false)][TestCase("heal",true)][TestCase("shield",false)][TestCase("shield",true)]
        public void 試用別マップの自己回復防御カードは通常入力で一度だけ消費し発動する(string id,bool air)
        {
            using(var s=AnnexSupport335(id))using(var lease=s.AttachPresentation()){
                s.Player.SetHp(50);if(air)s.TickTraversal(0,true,true);var card=s.Cards.SelectedCard;long rev=s.Cards.HandRevision,gauge=s.Core.CardGauge.CurrentUnits;
                Assert.AreEqual(OutsideCardUseRestriction.None,s.SelectedCardRestriction);
                Assert.IsTrue(s.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,true,true,out var error),error);
                Assert.AreEqual(id=="heal"?70:50,s.Player.CurrentHp);Assert.AreEqual(id=="shield"?15:0,s.Player.BarrierHp);
                Assert.AreEqual(rev+1,s.Cards.HandRevision);Assert.AreEqual(gauge-card.GetFinalCost()*OutsideCardGauge.UnitsPerPoint,s.Core.CardGauge.CurrentUnits);
                Assert.IsFalse(s.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,true,true,out _));Assert.AreEqual(rev+1,s.Cards.HandRevision);
            }
        }
        [TestCase(1)][TestCase(3)][TestCase(7)]
        public void 試用別マップのヒール前後隙coldは回復と消費を二重適用しない(int age)
        {
            using(var s=AnnexSupport335("heal",3,8))using(var cold=new OutsideExplorationSession()){
                s.Player.SetHp(50);using(var lease=s.AttachPresentation()){Assert.IsTrue(s.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,true,true,out var error),error);for(int n=0;n<age;n++)s.TickTraversal(0);}
                var defs=Door239Definitions(s);var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;long rev=s.Cards.HandRevision;
                var bytes=PortableCheckpointJson.Serialize(runtime);Assert.IsTrue(cold.RestoreSavedState(actor,PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(bytes),OutsideTrialRoute.DoorAnnexPoint,defs));Assert.IsFalse(cold.RestoreSavedState(actor,runtime,OutsideTrialRoute.DoorAnnexPoint,defs));
                using(var lease=cold.AttachPresentation()){for(int n=0;n<20;n++)cold.TickTraversal(0);}
                Assert.AreEqual(70,cold.Player.CurrentHp);Assert.AreEqual(rev,cold.Cards.HandRevision);Assert.IsFalse(cold.IsAttacking);CollectionAssert.AreEqual(bytes,PortableCheckpointJson.Serialize(runtime));
            }
        }
        [Test] public void 試用別マップのシールド残量はcold復帰しボムと固有攻撃は未登録のまま拒否する()
        {
            using(var s=AnnexSupport335("shield"))using(var cold=new OutsideExplorationSession()){
                using(var lease=s.AttachPresentation()){Assert.IsTrue(s.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,true,true,out _));s.Player.TakeDamage(10,affectsPoise:false);}
                var defs=Door239Definitions(s);var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;Assert.IsTrue(cold.RestoreSavedState(actor,runtime,OutsideTrialRoute.DoorAnnexPoint,defs));Assert.AreEqual(5,cold.Player.BarrierHp);
                using(var lease=cold.AttachPresentation()){Assert.IsFalse(cold.ProcessCardUseInput(false,false,true,0,1,out _));Assert.IsFalse(cold.IsAttacking);}
            }
            using(var s=AnnexSupport335("bomb"))using(var lease=s.AttachPresentation()){
                long rev=s.Cards.HandRevision,gauge=s.Core.CardGauge.CurrentUnits;var card=s.Cards.SelectedCard;Assert.AreEqual(OutsideCardUseRestriction.None,s.SelectedCardRestriction);Assert.IsTrue(s.ProcessAttackInput(new LogicalInput{CardUseButtonDown=true},false,true,true,out var error),error);Assert.AreEqual(rev+1,s.Cards.HandRevision);Assert.AreEqual(gauge-card.GetFinalCost()*OutsideCardGauge.UnitsPerPoint,s.Core.CardGauge.CurrentUnits);
            }
        }

        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)]
        public void 試用目的は保存済みの実発見実訪問と対象ルート確定だけを読み進行を変えない(int mode)
        {
            var profile=new Olca.Core.Domain.ClearReturnProfile();const string route="trial-two-floor-v1";
            if(mode==1)profile.OutsideDiscoveredRecoveryPoints=new[]{Olca.Core.Logic.Integration.OutsideTrialRoute.RecoveryPointId};
            if(mode==2)profile.OutsideItemRevealedMaps=new[]{Olca.Core.Logic.Integration.OutsideTrialRoute.AnnexMapId};
            if(mode==3)profile.OutsideMapReveals=new[]{new Olca.Core.Domain.OutsideMapRevealData{MapId=Olca.Core.Logic.Integration.OutsideTrialRoute.AnnexMapId,Cells=new[]{new Olca.Core.Domain.OutsideMapCellData{X=1,Y=0}}}};
            if(mode>=4)profile.ClearedDungeons=new[]{mode==4?route:"other-route"};
            var before=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(profile);var rows=Olca.Core.Logic.Integration.OutsideTrialGoalOverview.Build(profile,route);Assert.AreEqual(3,rows.Count);Assert.AreEqual(mode==1,rows[0].Completed);Assert.AreEqual(mode==3,rows[1].Completed);Assert.AreEqual(mode==4,rows[2].Completed);CollectionAssert.AreEqual(before,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(profile));
            var missing=Olca.Core.Logic.Integration.OutsideTrialGoalOverview.Build(profile,null);Assert.IsFalse(missing[2].Completed);Assert.AreEqual(3,missing.Count);Assert.Throws<System.ArgumentNullException>(()=>Olca.Core.Logic.Integration.OutsideTrialGoalOverview.Build(null,route));
        }

        [TestCase("trial-find-recovery",false,6d)][TestCase("trial-clear-two-floors",false,20d)][TestCase("trial-visit-annex",true,16.5d)]
        public void 試用ナビは同一マップの目的地と別マップの出口を区別する(string id,bool exit,double x)
        {
            var nav=new OutsideTrialNavigation();Assert.IsTrue(nav.Select(id));var t=nav.Resolve(OutsideMapRevealTrial.HomeMapId);Assert.AreEqual(exit,t.ViaExit);Assert.AreEqual(x*OutsideMovementDefinition.UnitsPerWorldUnit,t.GuidePosition);
            var a=nav.Resolve(OutsideTrialRoute.AnnexMapId);Assert.AreEqual(id!="trial-visit-annex",a.ViaExit);Assert.AreEqual(OutsideTrialRoute.AnnexDoorX,a.GuidePosition);
        }
        [Test] public void 試用ナビは解除非表示不正IDと未知マップを安全に扱い保存開示達成を変えない()
        {
            var profile=new ClearReturnProfile();var before=PortableCheckpointJson.Serialize(profile);var nav=new OutsideTrialNavigation();Assert.IsNull(nav.Resolve(OutsideMapRevealTrial.HomeMapId));Assert.IsTrue(nav.Select("trial-find-recovery"));Assert.IsFalse(nav.Select("unknown"));Assert.AreEqual("trial-find-recovery",nav.SelectedId);Assert.IsNull(nav.Resolve("unknown"));nav.ToggleVisibility();Assert.IsNull(nav.Resolve(OutsideMapRevealTrial.HomeMapId));Assert.AreEqual("trial-find-recovery",nav.SelectedId);nav.ToggleVisibility();Assert.IsNotNull(nav.Resolve(OutsideMapRevealTrial.HomeMapId));nav.Select(null);Assert.IsNull(nav.Resolve(OutsideMapRevealTrial.HomeMapId));nav.Select("trial-visit-annex");nav.ToggleVisibility();nav.Reset();Assert.IsNull(nav.SelectedId);Assert.IsTrue(nav.Visible);CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(profile));
        }

        [TestCase(150,1,true)][TestCase(149,1,false)][TestCase(210,-1,true)][TestCase(211,-1,false)]
        public void 改善カードのソードは振りかぶり後に三world境界へ一回命中する(int position,int side,bool firstHit)
        {
            using(var s=Sword161(position,side))using(var lease=s.AttachPresentation()){
                s.EnableTrialCardPolish();var selected=s.Cards.SelectedCard;long revision=s.Cards.HandRevision;Assert.IsTrue(s.TryUseSelectedCard(selected,revision,out var error),error);Assert.AreEqual(OutsideCardPolishTrial.SwordMotionId,s.AttackState.SwordMotionId);Assert.AreEqual(120,s.TrialTarget.CurrentHp);Assert.IsTrue(lease.IsSwingingSword);Assert.IsFalse(s.TryUseSelectedCard(selected,revision,out _));
                for(int n=0;n<7;n++)s.TickTraversal(0);Assert.AreEqual(120,s.TrialTarget.CurrentHp);s.TickTraversal(0);Assert.AreEqual(firstHit?90:120,s.TrialTarget.CurrentHp);Assert.AreEqual(180000,s.TrialStrike.Reach);Assert.IsTrue(s.TrialStrike.SpriteSwing);for(int n=0;n<80;n++)s.TickTraversal(0);Assert.AreEqual(firstHit?90:120,s.TrialTarget.CurrentHp);Assert.IsFalse(s.IsAttacking);
            }
        }
        [TestCase(false,3)][TestCase(true,3)][TestCase(true,9)]
        public void 改善カードのソード保存は旧前隙を維持し新前隙と命中済みを二重適用しない(bool polished,int age)
        {
            using(var s=Sword161(165,startup:5,recovery:12))using(var cold=new OutsideExplorationSession()){
                if(polished)s.EnableTrialCardPolish();using(var lease=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));for(int n=0;n<age;n++)s.TickTraversal(0);}
                var defs=Kick214Definitions(s);var data=s.CaptureRuntime(defs);Assert.AreEqual(polished?OutsideCardPolishTrial.SwordMotionId:null,data.Attack.SwordMotionId);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;var bytes=PortableCheckpointJson.Serialize(data);Assert.IsTrue(cold.RestoreSavedState(actor,PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(bytes),null,defs));Assert.IsFalse(cold.RestoreSavedState(actor,data,null,defs));CollectionAssert.AreEqual(bytes,PortableCheckpointJson.Serialize(data));using(var lease=cold.AttachPresentation()){for(int n=0;n<100;n++)cold.TickTraversal(0);Assert.AreEqual(90,cold.TrialTarget.CurrentHp);Assert.IsFalse(cold.IsAttacking);}
            }
        }
        [TestCase(1)][TestCase(-1)]
        public void 改善カードのボムは五worldを三十六frameで飛び着弾までダメージを与えない(int side)
        {
            using(var s=Bomb289(side,recovery:0))using(var lease=s.AttachPresentation()){
                s.EnableTrialCardPolish();BombPosition289(s,(side==1?14:24)*60000,side);Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out var error),error);var plan=s.Bombs.Single().Launch;Assert.AreEqual(OutsideBombLaunchData.FastTerrainDefinition,plan.DefinitionId);Assert.AreEqual(300000,plan.FlightDistance);Assert.AreEqual(36,plan.FlightDuration);Assert.AreEqual(19*60000,plan.ImpactX);Assert.AreEqual(36,plan.Duration);for(int n=0;n<35;n++)s.TickTraversal(0);Assert.AreEqual(120,s.TrialTarget.CurrentHp);Assert.AreEqual(0,s.BombBlasts.Count);s.TickTraversal(0);Assert.AreEqual(80,s.TrialTarget.CurrentHp);Assert.AreEqual(80,s.SecondTrialTarget.CurrentHp);Assert.IsEmpty(s.Bombs);Assert.AreEqual(18,s.BombBlasts.Single().VisualFrames);for(int n=0;n<17;n++)s.TickTraversal(0);Assert.AreEqual(1,s.BombBlasts.Count);Assert.AreEqual(80,s.TrialTarget.CurrentHp);s.TickTraversal(0);Assert.IsEmpty(s.BombBlasts);for(int n=0;n<100;n++)s.TickTraversal(0);Assert.AreEqual(80,s.TrialTarget.CurrentHp);
            }
        }
        [TestCase(false)][TestCase(true)]
        public void 改善カードのボム冷復帰は旧軌道と新軌道を混ぜず消費命中を一回に保つ(bool polished)
        {
            using(var s=Bomb289(recovery:0))using(var cold=new OutsideExplorationSession()){
                if(polished)s.EnableTrialCardPolish();BombPosition289(s,14*60000,1);using(var lease=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));for(int n=0;n<5;n++)s.TickTraversal(0);}
                var defs=Kick214Definitions(s);var data=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;var bytes=PortableCheckpointJson.Serialize(data);Assert.IsTrue(cold.RestoreSavedState(actor,PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(bytes),null,defs));var plan=cold.Bombs.Single().Launch;Assert.AreEqual(polished?36:90,plan.FlightDuration);Assert.AreEqual(polished?300000:120000,plan.FlightDistance);CollectionAssert.AreEqual(bytes,PortableCheckpointJson.Serialize(data));using(var lease=cold.AttachPresentation()){for(int n=0;n<120;n++)cold.TickTraversal(0);Assert.IsEmpty(cold.Bombs);Assert.AreEqual(polished?80:120,cold.TrialTarget.CurrentHp);}
            }
        }

        private static OutsideExplorationSession Charge291(){var s=Sword161(175);s.EnableTrialNormalKick();return s;}
        private static bool ChargeStep291(OutsideExplorationSession s,bool held,bool down=false,bool card=false,bool actions=true,bool permit=true)
        {s.TickTraversal(0);return s.ProcessAttackInput(new LogicalInput{HasChargeHoldSample=true,ChargeHoldButton=held,BasicAttackButton=held,BasicAttackButtonDown=down,CardUseButtonDown=card,CardUsePressedAt=card?1:0,BasicAttackPressedAt=down?2:0},false,actions,permit,out _);}
        [TestCase(1,false)] [TestCase(59,false)] [TestCase(60,true)] [TestCase(90,true)]
        public void 探索の押下だけは攻撃せず解放で通常またはタメが各敵へ一回命中する(int frames,bool charged)
        {
            using(var s=Charge291())using(var lease=s.AttachPresentation()){
                long gauge=s.Core.CardGauge.CurrentUnits,revision=s.Cards.HandRevision;for(int n=0;n<frames;n++){Assert.IsFalse(ChargeStep291(s,true,n==0));Assert.IsFalse(s.IsAttacking);}Assert.AreEqual(Math.Min(frames,60),s.ChargeFrames);Assert.IsTrue(ChargeStep291(s,false));Assert.AreEqual(charged,s.NormalKick.IsCharged);
                for(int n=0;n<8;n++)s.TickTraversal(0);Assert.AreEqual(charged?100:110,s.TrialTarget.CurrentHp);Assert.AreEqual(charged?100:110,s.SecondTrialTarget.CurrentHp);for(int n=0;n<15;n++)s.TickTraversal(0);Assert.AreEqual(charged?100:110,s.TrialTarget.CurrentHp);Assert.AreEqual(gauge,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(revision,s.Cards.HandRevision);if(charged)Assert.AreEqual(1,s.NormalKick.NextGroundStage);
            }
        }
        [TestCase(0)] [TestCase(5)] [TestCase(6)] [TestCase(8)] [TestCase(20)]
        public void 発動したタメは任意planと命中済みを保存しcoldで同じ効果だけ継続する(int age)
        {
            using(var s=Charge291())using(var cold=new OutsideExplorationSession()){
                using(var lease=s.AttachPresentation()){for(int n=0;n<60;n++)ChargeStep291(s,true,n==0);Assert.IsTrue(ChargeStep291(s,false));for(int n=0;n<age;n++)s.TickTraversal(0);}
                var defs=Kick214Definitions(s);var data=s.CaptureRuntime(defs);Assert.NotNull(data.ChargeKick);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;var round=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(PortableCheckpointJson.Serialize(data));Assert.AreEqual(data.Key(),round.Key());Assert.IsTrue(cold.RestoreSavedState(actor,round,null,defs));Assert.IsFalse(cold.RestoreSavedState(actor,round,null,defs));Assert.IsTrue(cold.NormalKick.IsCharged);Assert.AreEqual(0,cold.ChargeFrames);
                using(var a=s.AttachPresentation())using(var b=cold.AttachPresentation())for(int n=0;n<30;n++){s.TickTraversal(0);cold.TickTraversal(0);Assert.AreEqual(s.TrialTarget.CurrentHp,cold.TrialTarget.CurrentHp);Assert.AreEqual(s.SecondTrialTarget.CurrentHp,cold.SecondTrialTarget.CurrentHp);Assert.AreEqual(s.NormalKick.IsCharged,cold.NormalKick.IsCharged);}Assert.AreEqual(100,cold.TrialTarget.CurrentHp);
            }
        }
        [Test] public void 保持中は通常移動でき離地後の解放は空中タメとして落下を続け着地で中断する()
        {
            using(var s=Charge291())using(var lease=s.AttachPresentation()){
                for(int n=0;n<60;n++)ChargeStep291(s,true,n==0);long x=s.Core.Position;s.TickTraversal(.5f);s.ProcessAttackInput(new LogicalInput{BasicAttackButton=true},false,true,true,out _);Assert.Greater(s.Core.Position,x);BombPosition289(s,s.Core.Position,s.Core.Facing,60000);Assert.IsTrue(ChargeStep291(s,false));Assert.IsTrue(s.NormalKick.IsCharged);Assert.AreEqual(OutsideKickKind.AirForward,s.NormalKick.Kind);long height=s.Core.Height;
                s.TickTraversal(.5f);Assert.Less(s.Core.Height,height);Assert.Greater(s.Core.Position,x);for(int n=0;n<60&&!s.Core.IsGrounded;n++)s.TickTraversal(0);Assert.IsTrue(s.Core.IsGrounded);Assert.IsFalse(s.NormalKick.IsActive);
            }
        }
        [Test] public void カード入力は蓄積を解除し保持中ならカード後隙終了後にゼロから始める()
        {
            using(var s=Charge291())using(var lease=s.AttachPresentation()){
                for(int n=0;n<60;n++)ChargeStep291(s,true,n==0);ChargeStep291(s,true,false,true);Assert.AreEqual(0,s.ChargeFrames);Assert.IsFalse(s.NormalKick.IsCharged);for(int n=0;n<60&&s.IsAttacking;n++){ChargeStep291(s,true);if(s.IsAttacking)Assert.AreEqual(0,s.ChargeFrames);}if(s.ChargeFrames==0)ChargeStep291(s,true);Assert.AreEqual(1,s.ChargeFrames);Assert.IsTrue(ChargeStep291(s,false));Assert.IsFalse(s.NormalKick.IsCharged);
            }
        }
        [TestCase(14,false)] [TestCase(17,true)]
        public void 後隙中の解放は元の六frame予約の有効期限だけで通常へ接続する(int pressAge,bool expected)
        {
            using(var s=Charge291())using(var lease=s.AttachPresentation()){
                for(int n=0;n<60;n++)ChargeStep291(s,true,n==0);ChargeStep291(s,false);long start=s.Core.Frame;for(int n=1;n<pressAge;n++)ChargeStep291(s,false);ChargeStep291(s,true,true);ChargeStep291(s,false);while(s.Core.Frame<start+21)ChargeStep291(s,false);Assert.AreEqual(expected,s.NormalKick.IsActive);if(expected){Assert.IsFalse(s.NormalKick.IsCharged);Assert.AreEqual(OutsideKickKind.GroundFirst,s.NormalKick.Kind);}
            }
        }
        [Test] public void Pause取消後の保持例外はゼロで始まりfocus無効化の解放は発動しない()
        {
            using(var s=Charge291())using(var lease=s.AttachPresentation()){
                for(int n=0;n<60;n++)ChargeStep291(s,true,n==0);s.CancelChargeInput();ChargeStep291(s,true,false,false,false,true);Assert.AreEqual(1,s.ChargeFrames);Assert.IsTrue(ChargeStep291(s,false,false,false,false,true));Assert.IsFalse(s.NormalKick.IsCharged);while(s.IsAttacking)ChargeStep291(s,false);s.CancelChargeInput();ChargeStep291(s,true,false,false,false,false);Assert.IsFalse(ChargeStep291(s,false));Assert.IsFalse(s.IsAttacking);
            }
        }
        [TestCase(1,false)] [TestCase(60,true)]
        public void 明示Pause復帰の物理保持sampleだけは中立待ち中にも解放攻撃できる(int frames,bool charged)
        {
            using(var s=Charge291())using(var lease=s.AttachPresentation()){
                for(int n=0;n<frames;n++)Assert.IsFalse(ChargeStep291(s,true,false,false,false,true));
                Assert.IsTrue(ChargeStep291(s,false,false,false,false,true));Assert.AreEqual(charged,s.NormalKick.IsCharged);
            }
        }
        [TestCase(1)] [TestCase(60)]
        public void 信頼済みsampleの欠落またはfocus初回host停止は蓄積を捨て次の解放を発動しない(int frames)
        {
            using(var s=Charge291())using(var lease=s.AttachPresentation()){
                for(int n=0;n<frames;n++)ChargeStep291(s,true,n==0);
                s.TickTraversal(0);Assert.IsFalse(s.ProcessAttackInput(new LogicalInput(),false,false,true,out _));Assert.AreEqual(0,s.ChargeFrames);
                Assert.IsFalse(ChargeStep291(s,false));Assert.IsFalse(s.IsAttacking);
                for(int n=0;n<frames;n++)ChargeStep291(s,true,n==0);
                ChargeStep291(s,true,false,false,false,false);Assert.AreEqual(0,s.ChargeFrames);
                Assert.IsFalse(ChargeStep291(s,false));Assert.IsFalse(s.IsAttacking);
            }
        }
        [TestCase(false)] [TestCase(true)]
        public void 停止した製品入力は期限内のカードまたは通常予約も実行せず取り消す(bool card)
        {
            using(var s=Charge291())using(var lease=s.AttachPresentation()){
                for(int n=0;n<60;n++)ChargeStep291(s,true,n==0);Assert.IsTrue(ChargeStep291(s,false));
                long started=s.Core.Frame;while(s.Core.Frame<started+17)s.TickTraversal(0);
                s.ProcessCardUseInput(card,false,!card,card?2:0,card?0:2,out _);Assert.AreNotEqual(AttackReservationKind.None,s.PendingAttack);
                while(s.Core.Frame<started+21)s.TickTraversal(0);
                Assert.IsFalse(s.ProcessAttackInput(new LogicalInput{HasChargeHoldSample=true},false,false,false,out _));
                Assert.AreEqual(AttackReservationKind.None,s.PendingAttack);Assert.IsFalse(s.IsAttacking);
            }
        }
        [TestCase(1)] [TestCase(-1)]
        public void 空中タメ専用の試用範囲は腰高へ置き通常蹴りの旧境界を変えない(int facing)
        {
            var actor=new PlayerCharacter(100);var air=OutsideChargeKickData.Create(actor,false);OutsideChargeKickData.Bounds(false,out long low,out long high);Assert.AreEqual(30000,low);Assert.AreEqual(120000,high);
            Assert.IsTrue(air.Contains(0,24000,facing,180000*facing));Assert.IsFalse(air.Contains(0,24001,facing,180000*facing));Assert.IsFalse(air.Contains(0,24000,facing,180001*facing));Assert.IsFalse(air.Contains(0,0,facing,-facing));
            Assert.IsTrue(OutsideKickTrialDefinition.Contains(OutsideKickKind.AirForward,0,99000,facing,facing));Assert.IsFalse(air.Contains(0,99000,facing,facing));
        }
        [TestCase(30000,true)] [TestCase(240000,false)]
        public void 空中タメは下の足元ではなく試用蹴り範囲の敵だけへ一回命中する(long height,bool hits)
        {
            using(var s=Charge291())using(var lease=s.AttachPresentation()){
                for(int n=0;n<60;n++)ChargeStep291(s,true,n==0);BombPosition289(s,s.Core.Position,1,height);Assert.IsTrue(ChargeStep291(s,false));Assert.IsTrue(s.NormalKick.IsCharged);
                for(int n=0;n<15;n++)s.TickTraversal(0);Assert.AreEqual(hits?100:120,s.TrialTarget.CurrentHp);Assert.AreEqual(hits?100:120,s.SecondTrialTarget.CurrentHp);
            }
        }
        [TestCase(0)] [TestCase(5)] [TestCase(8)]
        public void 空中タメの専用範囲をcold復元して同じ落下と命中結果へ戻る(int age)
        {
            using(var s=Charge291())using(var cold=new OutsideExplorationSession()){
                using(var lease=s.AttachPresentation()){for(int n=0;n<60;n++)ChargeStep291(s,true,n==0);BombPosition289(s,s.Core.Position,1,240000);Assert.IsTrue(ChargeStep291(s,false));for(int n=0;n<age;n++)s.TickTraversal(0);}
                var defs=Kick214Definitions(s);var data=s.CaptureRuntime(defs);Assert.IsFalse(data.ChargeKick.Grounded);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;Assert.IsTrue(cold.RestoreSavedState(actor,PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(PortableCheckpointJson.Serialize(data)),null,defs));
                using(var a=s.AttachPresentation())using(var b=cold.AttachPresentation())for(int n=0;n<30;n++){s.TickTraversal(0);cold.TickTraversal(0);Assert.AreEqual(s.Core.Height,cold.Core.Height);Assert.AreEqual(s.TrialTarget.CurrentHp,cold.TrialTarget.CurrentHp);}Assert.AreEqual(120,cold.TrialTarget.CurrentHp);
            }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)]
        public void タメplanの破損とActor不一致はlive置換前に拒否する(int invalid)
        {
            using(var s=Charge291())using(var cold=new OutsideExplorationSession()){
                using(var lease=s.AttachPresentation()){for(int n=0;n<60;n++)ChargeStep291(s,true,n==0);ChargeStep291(s,false);}var defs=Kick214Definitions(s);var data=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;
                switch(invalid){case 0:data.ChargeKick.Power=999;break;case 1:data.ChargeKick.DefinitionId="unknown";break;case 2:data.ChargeKick.Grounded=false;break;case 3:data.ChargeKick.RequiredFrames=7;break;case 4:data.ChargeKick.StyleId=DepartureStyleDefinition.TrialFire.Id;data.ChargeKick.Element=ElementType.Fire;break;}
                cold.TryInitializePlayer(()=>new PlayerCharacter(100));var before=cold.CaptureRuntime();var prior=cold.Player;Assert.Throws<ArgumentException>(()=>cold.RestoreSavedState(actor,data,null,defs));var after=cold.CaptureRuntime();after.Id=before.Id;Assert.AreEqual(before.Key(),after.Key());Assert.AreSame(prior,cold.Player);
            }
        }
        private static OutsideExplorationSession Bomb289(int side=1,int startup=0,ExceedLevel level=ExceedLevel.Normal,int recovery=8)
        {
            var session=new OutsideExplorationSession();session.TryInitializePlayer(()=>new PlayerCharacter(100));var factory=new Olca.Application.Battle.SimpleCardFactory(cardTimings:new System.Collections.Generic.Dictionary<string,PlayerAttackTiming>{{"bomb",new PlayerAttackTiming(startup,recovery)}});var cards=factory.CreateStarterDeck().GetAllCards().ToArray();
            if(level!=ExceedLevel.Normal){int at=Array.FindIndex(cards,c=>c.Id=="bomb");cards[at]=factory.CreateExceeded(cards[at],level);}
            Assert.IsTrue(session.TryInitializeCards(cards,Owned(cards),new SeededBattleRandom(289),out _));for(int n=0;n<1000&&!session.Cards.Hand.Any(c=>c.Id=="bomb"&&c.ExceedLevel==level);n++)session.Cards.Reload();Assert.IsTrue(session.Cards.TrySelect(session.Cards.Hand.ToList().FindIndex(c=>c.Id=="bomb"&&c.ExceedLevel==level)));
            BombPosition289(session,side==1?1008000:1242000,side);return session;
        }
        [TestCase(1)] [TestCase(-1)]
        public void 探索爆風の遮蔽は壁前後の複数敵を分け各一回だけ命中する(int side)
        {
            using(var s=Bomb289(side,recovery:0)){
                var p=OutsideTraversalProfile.ValidationWall(true);var test=new OutsideTraversalProfile("test-bomb-wall19",p.DashSpeedPerSecond,p.DashFrames,p.DashCooldownFrames,p.DashResetFrames,p.DashJumpSpeedPerSecond,p.BodyHalfWidth,p.BodyHeight,p.WallSlidePerFrame,p.WallKickVelocity,p.WallKickSpeedPerSecond,p.WallKickPushFrames,p.WallKickMotionFrames,true,new OutsideValidationWall("between-targets",19*60000,0,600000));Assert.IsTrue(s.TryConfigureTraversal(test));BombPosition289(s,(side==1?17:21)*60000,side);
                using(var lease=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out var error),error);for(int n=0;n<100;n++)s.TickTraversal(0);Assert.AreEqual(side==1?80:120,s.TrialTarget.CurrentHp);Assert.AreEqual(side==1?120:80,s.SecondTrialTarget.CurrentHp);for(int n=0;n<50;n++)s.TickTraversal(0);Assert.AreEqual(side==1?80:120,s.TrialTarget.CurrentHp);Assert.AreEqual(side==1?120:80,s.SecondTrialTarget.CurrentHp);Assert.AreEqual(0,s.Bombs.Count);}
            }
        }
        [TestCase(1)] [TestCase(-1)]
        public void 旧v2進行弾は保存bytesを保ちcold後も固定発射側から遮蔽する(int side)
        {
            using(var s=Bomb289(side,recovery:0))using(var cold=new OutsideExplorationSession()){
                Assert.IsTrue(s.TryConfigureTraversal(OutsideTraversalProfile.ValidationWall(true)));BombPosition289(s,side==1?1392000:1488000,side);
                using(var lease=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out var error),error);for(int n=0;n<5;n++)s.TickTraversal(0);}
                var defs=Kick214Definitions(s);var data=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;var before=PortableCheckpointJson.Serialize(data);Assert.AreEqual(OutsideBombLaunchData.TerrainDefinition,data.Bombs[0].Launch.DefinitionId);
                Assert.IsTrue(cold.TryConfigureTraversal(OutsideTraversalProfile.ValidationWall(true)));Assert.IsTrue(cold.RestoreSavedState(actor,data,null,defs));CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(data));
                var plan=cold.Bombs.Single().Launch;Assert.IsTrue(OutsideBombOcclusion.CanReach(cold.Core.TraversalProfile.Walls,plan.X,plan.ImpactX,plan.ImpactHeight,(side==1?23:25)*60000));Assert.IsFalse(OutsideBombOcclusion.CanReach(cold.Core.TraversalProfile.Walls,plan.X,plan.ImpactX,plan.ImpactHeight,(side==1?25:23)*60000));
                using(var next=cold.AttachPresentation()){for(int n=0;n<100;n++)cold.TickTraversal(0);Assert.AreEqual(120,cold.TrialTarget.CurrentHp);Assert.AreEqual(120,cold.SecondTrialTarget.CurrentHp);Assert.AreEqual(0,cold.Bombs.Count);}
            }
        }
        private static void BombPosition289(OutsideExplorationSession s,long x,int side,long height=0)
        {var state=s.Core.CaptureState();state.Position=x;state.Facing=side;state.Height=height;state.SupportId=height==0?"floor":null;state.Velocity=0;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{state});}
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)]
        public void 改善カード非平地の高速ボムは壁足場穴水境界空中を掃引し終端を固定する(int kind)
        {
            var core=new OutsideExplorationCore(OutsideMovementDefinition.ValidationLandingTerrain,kind==3?OutsideTraversalProfile.ValidationWater:OutsideTraversalProfile.ValidationPit);
            long x=kind==0?23*60000:kind==1?10*60000:kind==2?9*60000:kind==3?60000:kind==4?30000:1008000;
            int side=kind==2||kind==4?-1:1;long height=kind==1?120000:kind==5?240000:0;
            var terrain=OutsideBombTerrainData.Create(core,x,side,height,OutsideCardPolishTrial.BombDistance,OutsideCardPolishTrial.BombFrames);
            var plan=new OutsideBombLaunchData{DefinitionId=OutsideBombLaunchData.FastTerrainDefinition,X=x,Facing=side,Power=40,Terrain=terrain};plan.Validate();Assert.IsTrue(plan.MatchesTerrain(core));Assert.AreEqual(kind>=2&&kind<=4,terrain.Dissipates);
            if(kind==0){Assert.AreEqual(24*60000,terrain.ImpactX);Assert.Less(terrain.ImpactFrame,36);Assert.Greater(terrain.ImpactHeight,0);}
            if(kind==1){Assert.AreEqual(60000,terrain.ImpactHeight);Assert.That(terrain.ImpactX,Is.InRange(12*60000,16*60000));}
            if(kind==2){Assert.AreEqual(4*60000,terrain.ImpactX);Assert.AreEqual(36,terrain.ImpactFrame);}
            if(kind==3)Assert.AreEqual(1,terrain.ImpactFrame);
            if(kind==4){Assert.AreEqual(0,terrain.ImpactX);Assert.Less(terrain.ImpactFrame,36);}
            if(kind==5){Assert.AreEqual(x+5*60000,terrain.ImpactX);Assert.AreEqual(0,terrain.ImpactHeight);}
            Assert.IsTrue(terrain.SameAs(OutsideBombTerrainData.Create(core,x,side,height,300000,36)));
        }
        [TestCase(0)][TestCase(1)][TestCase(2)]
        public void 改善カード非平地の高速ボムはcold後も同じ終端で一回だけ爆発し水域では消える(int kind)
        {
            using(var s=Bomb289(recovery:0))using(var cold=new OutsideExplorationSession()){
                var profile=OutsideTraversalProfile.ValidationWater;Assert.IsTrue(s.TryConfigureTraversal(profile));s.EnableTrialCardPolish();BombPosition289(s,(kind==0?23:kind==1?10:3)*60000,kind==2?-1:1,kind==1?120000:0);
                using(var lease=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out var error),error);s.TickTraversal(0);}
                var defs=Kick214Definitions(s);var saved=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=saved.Id;var bytes=PortableCheckpointJson.Serialize(saved);var plan=s.Bombs.Single().Launch;
                Assert.IsTrue(cold.TryConfigureTraversal(profile));Assert.IsTrue(cold.RestoreSavedState(actor,saved,null,defs));CollectionAssert.AreEqual(bytes,PortableCheckpointJson.Serialize(saved));Assert.IsFalse(cold.RestoreSavedState(actor,saved,null,defs));Assert.IsTrue(plan.Terrain.SameAs(cold.Bombs.Single().Launch.Terrain));
                var notices=new System.Collections.Generic.HashSet<long>();using(var lease=cold.AttachPresentation()){for(int n=0;n<80;n++){cold.TickTraversal(0);foreach(var blast in cold.BombBlasts)notices.Add(blast.Frame);}}
                Assert.AreEqual(plan.Dissipates?0:1,notices.Count);Assert.IsEmpty(cold.Bombs);Assert.AreEqual(120,cold.TrialTarget.CurrentHp);Assert.AreEqual(120,cold.SecondTrialTarget.CurrentHp);
            }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void ボム地形v2は壁足場穴水域境界空中の終端を固定する(int kind)
        {
            var core=new OutsideExplorationCore(OutsideMovementDefinition.ValidationLandingTerrain,kind==3?OutsideTraversalProfile.ValidationWater:OutsideTraversalProfile.ValidationPit);
            long x=kind==0?1380000:kind==1?720000:kind==2?120000:kind==3?60000:kind==4?30000:1008000;
            int side=kind==4?-1:1;long height=kind==1?120000:kind==3?0:kind==5?240000:0;
            var plan=OutsideBombTerrainData.Create(core,x,side,height);plan.Validate();
            Assert.AreEqual(kind>=2&&kind<=4,plan.Dissipates);
            if(kind==0){Assert.AreEqual(1440000,plan.ImpactX);Assert.Less(plan.ImpactFrame,90);Assert.Greater(plan.ImpactHeight,0);}
            if(kind==1){Assert.AreEqual(60000,plan.ImpactHeight);Assert.That(plan.ImpactX,Is.InRange(720000,960000));}
            if(kind==2){Assert.AreEqual(240000,plan.ImpactX);Assert.AreEqual(90,plan.ImpactFrame);}
            if(kind==3)Assert.AreEqual(1,plan.ImpactFrame);
            if(kind==4){Assert.AreEqual(0,plan.ImpactX);Assert.Less(plan.ImpactFrame,90);}
            if(kind==5){Assert.AreEqual(1128000,plan.ImpactX);Assert.AreEqual(0,plan.ImpactHeight);}
            Assert.IsTrue(plan.SameAs(OutsideBombTerrainData.Create(core,x,side,height)));
        }
        [TestCase(1)] [TestCase(20)] [TestCase(80)]
        public void ボム地形v2は空中消費後の失敗再試行とcoldで同じ一回の爆発になる(int age)
        {
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"bomb294-"+Guid.NewGuid().ToString("N"));
            try{using(var s=Bomb289())using(var cold=new OutsideExplorationSession()){
                s.TryConfigureTraversal(OutsideTraversalProfile.ValidationWater);BombPosition289(s,1008000,1,120000);
                using(var lease=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));for(int n=0;n<age;n++)Tick160(s);}
                var defs=Kick214Definitions(s);var data=s.CaptureRuntime(defs);Assert.AreEqual(OutsideBombLaunchData.TerrainDefinition,data.Bombs[0].Launch.DefinitionId);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;
                var profile=new ClearReturnProfile{Revision=1,CommitId=Guid.NewGuid().ToString("N"),OutsidePlayerSave=actor,OutsideRuntimeSave=data,OutsideItemState=new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=data.Key()}};
                var io=new Action159Io();var store=new Olca.Unity.ClearReturnFileStore(dir,io);Assert.IsFalse(store.TryWrite(0,profile,out _));Assert.AreEqual(1,s.Bombs.Count);io.Fail=false;Assert.IsTrue(store.TryWrite(0,profile,out _));var saved=store.Read(out _);Assert.IsTrue(cold.RestoreSavedState(saved.OutsidePlayerSave,saved.OutsideRuntimeSave,null,defs,OutsideTraversalProfile.ValidationWater));
                using(var a=s.AttachPresentation())using(var b=cold.AttachPresentation()){long revision=cold.Cards.HandRevision;for(int n=age;n<100;n++){Tick160(s);Tick160(cold);Assert.AreEqual(s.TrialTarget.CurrentHp,cold.TrialTarget.CurrentHp);Assert.AreEqual(s.Bombs.Count,cold.Bombs.Count);}Assert.AreEqual(revision,cold.Cards.HandRevision);Assert.AreEqual(80,cold.TrialTarget.CurrentHp);Assert.AreEqual(80,cold.SecondTrialTarget.CurrentHp);}
            }}finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)]
        public void ボム地形v2の終端改変はlive置換前に拒否する(int kind)
        {
            using(var s=Bomb289())using(var cold=new OutsideExplorationSession()){
                BombPosition289(s,1008000,1,120000);using(var lease=s.AttachPresentation())Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));var defs=Kick214Definitions(s);var data=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;var terrain=data.Bombs[0].Launch.Terrain;
                if(kind==0)terrain.ImpactFrame--;if(kind==1)terrain.ImpactX++;if(kind==2)terrain.Dissipates=true;if(kind==3)data.Bombs[0].Launch.Terrain=null;if(kind==4)data.Bombs[0].Launch.Terrain=OutsideBombTerrainData.Create(s.Core,1008000,1,100000000);
                var before=cold.CaptureRuntime();Assert.Throws<ArgumentException>(()=>cold.RestoreSavedState(actor,data,null,defs));var after=cold.CaptureRuntime();after.Id=before.Id;Assert.AreEqual(before.Key(),after.Key());
            }
        }
        [Test] public void ボム平地v1の発射保存bytesは地形追加でも変わらない()
        {
            const string bytes="{\"DefinitionId\":\"trial-outside-flat-bomb-v1\",\"Element\":0,\"Facing\":1,\"HitStopFrames\":0,\"Level\":0,\"PoiseDamage\":null,\"Power\":40,\"X\":1008000}";
            var plan=PortableCheckpointJson.Deserialize<OutsideBombLaunchData>(System.Text.Encoding.UTF8.GetBytes(bytes));plan.Validate();Assert.IsNull(plan.Terrain);Assert.AreEqual(bytes,System.Text.Encoding.UTF8.GetString(PortableCheckpointJson.Serialize(plan)));
        }
        [TestCase(1,ExceedLevel.Normal)] [TestCase(-1,ExceedLevel.Normal)] [TestCase(1,ExceedLevel.Lv1)] [TestCase(-1,ExceedLevel.Lv1)] [TestCase(1,ExceedLevel.Lv2)] [TestCase(-1,ExceedLevel.Lv2)]
        public void 探索ボムは一度消費し90frameで二体へ各一回だけ既存威力を渡す(int side,ExceedLevel level)
        {
            using(var s=Bomb289(side,0,level))using(var lease=s.AttachPresentation()){
                var c=s.Cards.SelectedCard;string hash=CollectionDisplay.DefinitionHash(c);int power=c.GetFinalPower();long revision=s.Cards.HandRevision,gauge=s.Core.CardGauge.CurrentUnits;Assert.IsTrue(s.TryUseSelectedCard(c,revision,out var error),error);Assert.AreEqual(revision+1,s.Cards.HandRevision);Assert.AreEqual(gauge-c.GetFinalCost()*60,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(1,s.Bombs.Count);
                for(int i=0;i<100;i++)s.AdvancePlayerFrame();Assert.AreEqual(1,s.Bombs.Count);Assert.AreEqual(120,s.TrialTarget.CurrentHp);
                for(int n=1;n<90;n++)Tick160(s);Assert.AreEqual(120,s.TrialTarget.CurrentHp);Assert.AreEqual(120,s.SecondTrialTarget.CurrentHp);Tick160(s);Assert.AreEqual(Math.Max(0,120-power),s.TrialTarget.CurrentHp);Assert.AreEqual(Math.Max(0,120-power),s.SecondTrialTarget.CurrentHp);Assert.AreEqual(0,s.Bombs.Count);Assert.AreEqual(1,s.BombBlasts.Count);for(int n=0;n<20;n++)Tick160(s);Assert.AreEqual(Math.Max(0,120-power),s.TrialTarget.CurrentHp);Assert.AreEqual(0,s.BombBlasts.Count);Assert.AreEqual(hash,CollectionDisplay.DefinitionHash(c));lease.Dispose();var saved=s.CaptureRuntime(Kick214Definitions(s));Assert.AreEqual(1,saved.TrialTarget.Hits);Assert.AreEqual(1,saved.SecondTrialTarget.Hits);
            }
        }
        [Test] public void 瞬時ボムの表示通知はゲームを拘束せず保存とcold再演に混入しない()
        {
            using(var s=Bomb289(recovery:0))using(var cold=new OutsideExplorationSession())using(var lease=s.AttachPresentation()){
                Assert.AreEqual(-1,lease.InstantBombReleasedAt);Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));
                Assert.IsNull(s.AttackState);Assert.IsFalse(lease.HasAttackAction);Assert.IsTrue(s.AllowsTraversalInput);Assert.IsTrue(s.CanPerformAttack);Assert.AreEqual(s.Core.Frame,lease.InstantBombReleasedAt);Assert.AreEqual(1,s.Bombs.Count);
                var defs=Kick214Definitions(s);var bombs=PortableCheckpointJson.Serialize(s.Bombs.ToArray());var cards=PortableCheckpointJson.Serialize(s.Cards.CaptureState(defs));var core=PortableCheckpointJson.Serialize(s.Core.CaptureState());
                for(int n=0;n<30;n++){Assert.AreEqual(0,lease.InstantBombReleasedAt);Assert.AreEqual(1,lease.BombThrowFacing);}CollectionAssert.AreEqual(bombs,PortableCheckpointJson.Serialize(s.Bombs.ToArray()));CollectionAssert.AreEqual(cards,PortableCheckpointJson.Serialize(s.Cards.CaptureState(defs)));CollectionAssert.AreEqual(core,PortableCheckpointJson.Serialize(s.Core.CaptureState()));
                lease.Dispose();var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                Assert.IsTrue(cold.RestoreSavedState(actor,runtime,null,defs));using(var next=cold.AttachPresentation()){Assert.AreEqual(-1,next.InstantBombReleasedAt);Assert.AreEqual(1,cold.Bombs.Count);Assert.IsFalse(next.HasAttackAction);for(int n=0;n<100;n++)Tick160(cold);Assert.AreEqual(80,cold.TrialTarget.CurrentHp);Assert.AreEqual(80,cold.SecondTrialTarget.CurrentHp);Assert.AreEqual(0,cold.Bombs.Count);Assert.AreEqual(-1,next.InstantBombReleasedAt);}
            }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] public void 瞬時ボムの表示通知は再入移動別攻撃で消えて弾の結果を変えない(int boundary)
        {
            using(var s=Bomb289(recovery:0)){
                s.EnableTrialNormalKick();var lease=s.AttachPresentation();try{
                    Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));Assert.AreEqual(0,lease.InstantBombReleasedAt);
                    if(boundary==0){lease.Dispose();using(var next=s.AttachPresentation())Assert.AreEqual(-1,next.InstantBombReleasedAt);}
                    else if(boundary==1){s.TickTraversal(1);s.TickTraversal(0);Assert.AreEqual(-1,lease.InstantBombReleasedAt);}
                    else if(boundary==2){s.TickTraversal(0);Assert.IsTrue(s.ProcessCardUseInput(false,false,true,0,1,out _));Assert.AreEqual(-1,lease.InstantBombReleasedAt);}
                    else{s.Player.ApplyParalysis(1);s.TickTraversal(0);Assert.AreEqual(-1,lease.InstantBombReleasedAt);s.TickTraversal(0);Assert.AreEqual(-1,lease.InstantBombReleasedAt);}
                    Assert.AreEqual(1,s.Bombs.Count);Assert.AreEqual(120,s.TrialTarget.CurrentHp);
                }finally{lease.Dispose();}
            }
        }
        [TestCase(false,0)] [TestCase(true,0)] [TestCase(false,1)] [TestCase(true,1)] [TestCase(false,2)] [TestCase(true,2)]
        public void 空中投擲通知は横移動を妨げず反転着地で取消し保存へ混入しない(bool fire,int boundary)
        {
            using(var s=Bomb289(recovery:0))using(var lease=s.AttachPresentation()){
                if(fire){s.Player.SetDepartureStyle(DepartureStyleDefinition.TrialFire);s.Player.SetElementResistances(ElementAffinity.CreatePlayerBase(ElementType.Fire));}
                BombPosition289(s,1008000,1,120000);Assert.IsFalse(s.Core.IsGrounded);
                Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out var error),error);
                Assert.IsTrue(lease.InstantBombWasAirborne);Assert.GreaterOrEqual(lease.InstantBombReleasedAt,0);long stamp=lease.InstantBombReleasedAt;long x=s.Core.Position;
                s.TickTraversal(1);Assert.Greater(s.Core.Position,x);Assert.AreEqual(stamp,lease.InstantBombReleasedAt);Assert.IsTrue(s.AllowsTraversalInput);
                if(boundary==1){s.TickTraversal(-1);Assert.AreEqual(-1,lease.InstantBombReleasedAt);}
                if(boundary==2){for(int n=0;n<200&&!s.Core.IsGrounded;n++)s.TickTraversal(0);Assert.IsTrue(s.Core.IsGrounded);Assert.AreEqual(-1,lease.InstantBombReleasedAt);}
                var actor=OutsidePlayerSaveData.Capture(s.Player);var defs=Kick214Definitions(s);lease.Dispose();var saved=s.CaptureRuntime(defs);actor.Id=saved.Id;
                using(var cold=new OutsideExplorationSession()){Assert.IsTrue(cold.RestoreSavedState(actor,saved,null,defs));using(var next=cold.AttachPresentation())Assert.AreEqual(-1,next.InstantBombReleasedAt);}
            }
        }
        [Test] public void ボム投擲表示は発射境界と保存時計を読み古いleaseに状態を漏らさない()
        {
            using(var s=Bomb289(startup:3)){
                var lease=s.AttachPresentation();Assert.IsFalse(lease.IsThrowingBomb);Assert.AreEqual(-1,lease.BombThrowElapsedFrames);
                Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));
                Assert.IsTrue(lease.IsThrowingBomb);Assert.AreEqual(0,lease.BombThrowElapsedFrames);Assert.AreEqual(3,lease.BombThrowStartupFrames);
                var before=PortableCheckpointJson.Serialize(s.AttackState);for(int n=0;n<20;n++){Assert.AreEqual(1,lease.BombThrowFacing);Assert.AreEqual(0,lease.BombThrowElapsedFrames);}
                CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(s.AttackState));Assert.AreEqual(0,s.Bombs.Count);
                for(int n=0;n<3;n++)Tick160(s);Assert.IsTrue(s.AttackState.EffectApplied);Assert.AreEqual(3,lease.BombThrowElapsedFrames);Assert.AreEqual(1,s.Bombs.Count);
                lease.Dispose();Assert.IsFalse(lease.IsThrowingBomb);Assert.AreEqual(-1,lease.BombThrowElapsedFrames);
                using(var next=s.AttachPresentation()){Assert.IsTrue(next.IsThrowingBomb);for(int n=0;n<20;n++)Tick160(s);Assert.IsFalse(next.IsThrowingBomb);Assert.AreEqual(-1,next.BombThrowElapsedFrames);Assert.AreEqual(1,s.Bombs.Count);}
            }
        }
        [TestCase(480000,1,0L,true)] [TestCase(600000,1,0L,true)] [TestCase(1320000,1,0L,true)] [TestCase(120000,1,0L,true)] [TestCase(30000,-1,0L,true)] [TestCase(1008000,1,60000L,true)]
        public void 探索ボムは対応マップの地形と空中で一回消費して開始する(long x,int side,long height,bool allowed)
        {
            using(var s=Bomb289()){
                Assert.IsTrue(s.TryConfigureTraversal(OutsideTraversalProfile.ValidationPit));BombPosition289(s,x,side,height);using(var lease=s.AttachPresentation()){
                    long revision=s.Cards.HandRevision,gauge=s.Core.CardGauge.CurrentUnits;var card=s.Cards.SelectedCard;Assert.AreEqual(allowed,s.TryUseSelectedCard(card,revision,out _));Assert.AreEqual(revision+(allowed?1:0),s.Cards.HandRevision);if(!allowed){Assert.AreEqual(gauge,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(0,s.Bombs.Count);Assert.IsFalse(s.IsAttacking);}
                }
            }
        }
        [TestCase(0)] [TestCase(2)] [TestCase(3)] [TestCase(40)] [TestCase(92)] [TestCase(93)]
        public void ボムの前隙飛翔と爆発確定を保存失敗再試行とcold後に二重適用しない(int at)
        {
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"bomb289-"+Guid.NewGuid().ToString("N"));
            try{using(var s=Bomb289(startup:3)){
                using(var lease=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));for(int n=0;n<at;n++)Tick160(s);}
                var defs=Kick214Definitions(s);var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;string key=runtime.Key();var profile=new ClearReturnProfile{Revision=1,CommitId=Guid.NewGuid().ToString("N"),OutsidePlayerSave=actor,OutsideRuntimeSave=runtime,OutsideItemState=new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=runtime.Key()}};
                var io=new Action159Io();var store=new Olca.Unity.ClearReturnFileStore(dir,io);Assert.IsFalse(store.TryWrite(0,profile,out _));Assert.IsFalse(System.IO.File.Exists(store.ActivePath));io.Fail=false;Assert.IsTrue(store.TryWrite(0,profile,out var error),error);var bytes=System.IO.File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryWrite(0,profile,out _));CollectionAssert.AreEqual(bytes,System.IO.File.ReadAllBytes(store.ActivePath));var loaded=store.Read(out _);Assert.AreEqual(key,loaded.OutsideRuntimeSave.Key());
                using(var cold=new OutsideExplorationSession()){Assert.IsTrue(cold.RestoreSavedState(loaded.OutsidePlayerSave,loaded.OutsideRuntimeSave,null,defs));using(var lease=cold.AttachPresentation()){long revision=cold.Cards.HandRevision;for(int n=at;n<100;n++)Tick160(cold);Assert.AreEqual(revision,cold.Cards.HandRevision);Assert.AreEqual(80,cold.TrialTarget.CurrentHp);Assert.AreEqual(80,cold.SecondTrialTarget.CurrentHp);Assert.AreEqual(0,cold.Bombs.Count);lease.Dispose();Assert.AreEqual(1,cold.CaptureRuntime(defs).TrialTarget.Hits);Assert.AreEqual(1,cold.CaptureRuntime(defs).SecondTrialTarget.Hits);}}
            }}finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
        }
        [Test] public void ボムの前隙中に位置と向きが変わっても消費時の発射計画を使う()
        {
            using(var s=Bomb289(startup:3))using(var lease=s.AttachPresentation()){
                long x=s.Core.Position;Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));s.TickTraversal(-1,jumpDown:true,jumpHeld:true);s.TickTraversal(-1,jumpHeld:true);s.TickTraversal(-1,jumpHeld:true);Assert.AreNotEqual(x,s.Core.Position);Assert.AreEqual(1,s.Bombs.Count);Assert.AreEqual(x,s.Bombs[0].Launch.X);Assert.AreEqual(1,s.Bombs[0].Launch.Facing);for(int n=3;n<100;n++)Tick160(s);Assert.AreEqual(80,s.TrialTarget.CurrentHp);Assert.AreEqual(80,s.SecondTrialTarget.CurrentHp);
            }
        }
        [TestCase(false)] [TestCase(true)] public void ボムは前隙中断なら未発射で発射済みは麻痺や再装填から独立する(bool fired)
        {
            using(var s=Bomb289(startup:3))using(var lease=s.AttachPresentation()){
                long rev=s.Cards.HandRevision;Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,rev,out _));if(fired)for(int n=0;n<3;n++)Tick160(s);s.Player.ApplyParalysis(200);if(fired)s.Cards.Reload();for(int n=0;n<100;n++)Tick160(s);Assert.AreEqual(fired?80:120,s.TrialTarget.CurrentHp);Assert.AreEqual(0,s.Bombs.Count);Assert.Greater(s.Cards.HandRevision,rev);
            }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)]
        public void ボムの無効時計未知版配列と地形はlive復元前に拒否する(int invalid)
        {
            using(var s=Bomb289())using(var cold=new OutsideExplorationSession()){
                using(var lease=s.AttachPresentation())Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));var defs=Kick214Definitions(s);var data=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;
                switch(invalid){case 0:data.Bombs[0].Launch.DefinitionId="unknown";break;case 1:data.Bombs[0].FiredAt=data.Core.Frame+1;break;case 2:data.Core.Frame=90;break;case 3:data.Bombs=new[]{data.Bombs[0],data.Bombs[0].Copy()};break;case 4:data.Bombs=Array.Empty<OutsideBombFlightData>();break;case 5:data.Bombs[0].Launch.X=long.MaxValue;break;case 6:data.Bombs[0].Launch.X=12*60000;break;case 7:data.Bombs[0].Launch.Element=(ElementType)999;break;}
                cold.TryInitializePlayer(()=>new PlayerCharacter(100));var before=cold.CaptureRuntime();var player=cold.Player;Assert.Throws<Exception>(()=>{try{cold.RestoreSavedState(actor,data,null,defs);}catch(ArgumentException e){throw new Exception("validation",e);}catch(OverflowException e){throw new Exception("validation",e);}});var after=cold.CaptureRuntime();after.Id=before.Id;Assert.AreEqual(before.Key(),after.Key());Assert.AreSame(player,cold.Player);
            }
        }
        [Test] public void ボムは回復で消去しForRunと外部copyは飛翔を独立所有する()
        {
            using(var s=Bomb289()){
                using(var lease=s.AttachPresentation())Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));var defs=Kick214Definitions(s);var data=s.CaptureRuntime(defs);var copy=data.ForRun(Guid.NewGuid().ToString("N"));copy.Bombs[0].Launch.Power=1;Assert.AreEqual(40,data.Bombs[0].Launch.Power);var projected=s.Bombs[0];projected.Launch.Power=2;Assert.AreEqual(40,s.Bombs[0].Launch.Power);s.RecoverOutside(OutsideTrialRoute.RecoveryPointId);Assert.AreEqual(0,s.Bombs.Count);Assert.IsNull(s.CaptureRuntime(defs).Bombs);
            }
        }
        [TestCase(1,0)] [TestCase(-1,0)] [TestCase(1,1)] [TestCase(-1,1)]
        public void ボムの爆風は左右とも半径の境界だけを含み一単位外を除く(int side,int beyond)
        {
            using(var s=Bomb289(side))using(var lease=s.AttachPresentation()){
                long target=OutsideExplorationSession.TrialTargetX+OutsideBombLaunchData.Radius+beyond;BombPosition289(s,target-side*OutsideBombLaunchData.Distance,side);Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));for(int n=0;n<90;n++)Tick160(s);Assert.AreEqual(beyond==0?80:120,s.TrialTarget.CurrentHp);Assert.AreEqual(80,s.SecondTrialTarget.CurrentHp);
            }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)]
        public void ボム前隙の発射計画は実カード性能と版と地形の不一致を復元前に拒否する(int invalid)
        {
            using(var s=Bomb289(startup:3))using(var cold=new OutsideExplorationSession()){
                using(var lease=s.AttachPresentation())Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));var defs=Kick214Definitions(s);var data=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;var plan=data.Attack.BombLaunch;
                switch(invalid){case 0:plan.Power++;break;case 1:plan.Element=ElementType.Fire;break;case 2:plan.PoiseDamage=null;break;case 3:plan.Level=ExceedLevel.Lv1;break;case 4:plan.DefinitionId="unknown";break;case 5:plan.X=12*60000;break;case 6:plan.Facing=0;break;case 7:data.Attack.BombLaunch=null;break;}
                cold.TryInitializePlayer(()=>new PlayerCharacter(100));var player=cold.Player;var before=cold.CaptureRuntime();Assert.Throws<ArgumentException>(()=>cold.RestoreSavedState(actor,data,null,defs));var after=cold.CaptureRuntime();after.Id=before.Id;Assert.AreEqual(before.Key(),after.Key());Assert.AreSame(player,cold.Player);
            }
        }
        [Test] public void ボム飛翔中のアイテム保存失敗は効果消費CDと弾を変えず再試行後coldで一爆発する()
        {
            using(var s=Bomb289())using(var lease=s.AttachPresentation()){
                s.Player.SetHp(50);Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));for(int n=0;n<8;n++)Tick160(s);var defs=Kick214Definitions(s);var before=PortableCheckpointJson.Serialize(s.Bombs.ToArray());var item=OutsideRecoveryItemDefinition.Provisional;var store=new Style231Store{Fail=true,Value=new ClearReturnProfile{OutsideInventory=new OutsideInventoryData{Items=new[]{new OutsideItemCount{Id=item.Id,Count=2}}}}};var save=new ClearReturnSession(store);
                Assert.IsFalse(s.TryUseRecoveryItem(save,item,defs,out _));Assert.AreEqual(50,s.Player.CurrentHp);Assert.AreEqual(2,save.OutsideInventorySnapshot.Items[0].Count);Assert.AreEqual(0,s.ItemCooldownRemaining(item.Id));CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(s.Bombs.ToArray()));store.Fail=false;Assert.IsTrue(s.TryUseRecoveryItem(save,item,defs,out var error),error);Assert.AreEqual(75,s.Player.CurrentHp);Assert.AreEqual(1,save.OutsideInventorySnapshot.Items[0].Count);Assert.AreEqual(1,store.Value.OutsideRuntimeSave.Bombs.Length);
                using(var cold=new OutsideExplorationSession()){Assert.IsTrue(cold.RestoreSavedState(store.Value.OutsidePlayerSave,store.Value.OutsideRuntimeSave,null,defs));cold.RestoreItemCooldowns(store.Value.OutsideItemState,store.Value.OutsidePlayerSave,store.Value.OutsideRuntimeSave);using(var view=cold.AttachPresentation()){for(int n=0;n<100;n++)Tick160(cold);Assert.AreEqual(80,cold.TrialTarget.CurrentHp);Assert.AreEqual(80,cold.SecondTrialTarget.CurrentHp);Assert.AreEqual(0,cold.Bombs.Count);Assert.AreEqual(75,cold.Player.CurrentHp);}}
            }
        }
        [Test] public void ボム飛翔中の扉保存失敗は弾を保持し成功時だけ別マップへ全回復移動する()
        {
            using(var s=new OutsideExplorationSession()){
                s.TryInitializePlayer(()=>new PlayerCharacter(100));var cards=new Olca.Application.Battle.SimpleCardFactory().CreateTrialInitialLoadout().Outside.ToArray();Assert.IsTrue(s.QueueSelectedDeck("bomb289-door",cards,Owned(cards),new SeededBattleRandom(289),out _));Walk155(s,OutsideTrialRoute.HomeDoorX);for(int n=0;n<1000&&!s.Cards.Hand.Any(c=>c.Id=="bomb");n++)s.Cards.Reload();Assert.IsTrue(s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="bomb")));var defs=Door239Definitions(s);
                using(var lease=s.AttachPresentation()){
                    Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));for(int n=0;n<8;n++)Tick160(s);var before=PortableCheckpointJson.Serialize(s.Bombs.ToArray());var store=new Style231Store{Fail=true};var save=new ClearReturnSession(store);Assert.IsFalse(s.TryTravelThroughDoor(save,defs,out _));CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(s.Bombs.ToArray()));Assert.IsTrue(lease.IsCurrent);store.Fail=false;Assert.IsTrue(s.TryTravelThroughDoor(save,defs,out var error),error);Assert.IsFalse(lease.IsCurrent);
                }
                Assert.AreEqual(OutsideTrialRoute.AnnexMapId,s.Core.TrialMapId);Assert.AreEqual(0,s.Bombs.Count);Assert.AreEqual(s.Player.MaxHp,s.Player.CurrentHp);
            }
        }
        [Test] public void ボムは撃破済み対象を除外し残る敵だけ一度爆発させる()
        {
            using(var s=Bomb289())using(var lease=s.AttachPresentation()){s.TrialTarget.TakeDamage(120,ElementType.None);Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));for(int n=0;n<95;n++)Tick160(s);Assert.AreEqual(0,s.TrialTarget.CurrentHp);Assert.AreEqual(80,s.SecondTrialTarget.CurrentHp);lease.Dispose();var data=s.CaptureRuntime(Kick214Definitions(s));Assert.AreEqual(0,data.TrialTarget.Hits);Assert.AreEqual(1,data.SecondTrialTarget.Hits);}
        }
        [Test] public void ボムも共通六frame予約では消費せず後隙キャンセル開始で一回だけ発射する()
        {
            using(var s=Bomb289())using(var lease=s.AttachPresentation()){
                s.EnableTrialNormalKick();Assert.IsTrue(s.ProcessCardUseInput(false,false,true,0,1,out _));long revision=s.Cards.HandRevision;for(int n=1;n<10;n++)Tick160(s);Tick160(s,press:true,cardAt:2);Assert.AreEqual(AttackReservationKind.Card,s.PendingAttack);Assert.AreEqual(revision,s.Cards.HandRevision);Assert.AreEqual(0,s.Bombs.Count);for(int n=11;n<=15;n++)Tick160(s);Assert.AreEqual(revision+1,s.Cards.HandRevision);Assert.AreEqual(1,s.Bombs.Count);Assert.AreEqual(15,s.Bombs[0].FiredAt);for(int n=16;n<=110;n++)Tick160(s);Assert.AreEqual(0,s.Bombs.Count);Assert.AreEqual(70,s.TrialTarget.CurrentHp);Assert.AreEqual(70,s.SecondTrialTarget.CurrentHp);
            }
        }
        [Test] public void 探索死亡時は未着弾ボムを残さず再命中させない()
        {
            using(var s=Bomb289())using(var lease=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));s.Player.SetHp(0);Tick160(s);Assert.AreEqual(0,s.Bombs.Count);Assert.AreEqual(0,s.BombBlasts.Count);Assert.AreEqual(120,s.TrialTarget.CurrentHp);}
        }
        [Test] public void ボム欄なし旧Runtimeと旧Attack五欄は追加後も同一bytesとkeyを保つ()
        {
            string oldRuntime="{\"Cards\":null,\"Core\":{\"Afterimages\":[],\"ConsecutiveDashes\":0,\"CooldownUntil\":-1,\"DashEndsAt\":-1,\"DashJumping\":false,\"DashStartedAt\":-1,\"DefinitionKey\":\"60B10441D6D95F49F4B4B6A1CECF377BC60A445DE7AC8C12016B28758E2A1503\",\"Facing\":1,\"Frame\":0,\"GaugeMaximum\":100,\"GaugeRecovery\":10,\"GaugeUnits\":6000,\"Height\":0,\"IdleFrame\":0,\"KickAway\":0,\"LastDashAt\":-1,\"MovementFrame\":0,\"Moving\":false,\"Position\":480000,\"Remainder\":0,\"SupportId\":\"floor\",\"Velocity\":0,\"WallContact\":0,\"WallKickAt\":-1,\"WallSlideFrame\":0,\"WallSliding\":false},\"FixedCameraCenter\":null,\"Id\":\"11111111111111111111111111111111\",\"Version\":1}",oldAttack="{\"CardIndex\":1,\"EffectApplied\":false,\"RecoveryFrames\":8,\"StartedAt\":0,\"StartupFrames\":3}";var runtime=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(System.Text.Encoding.UTF8.GetBytes(oldRuntime));Assert.IsNull(runtime.Bombs);Assert.AreEqual("286D22D1B4F75590D9733614E2442858A0E80DCF02BB69682ED4A47F5F890AFE",runtime.Key());Assert.AreEqual(oldRuntime,System.Text.Encoding.UTF8.GetString(PortableCheckpointJson.Serialize(runtime)));var attack=PortableCheckpointJson.Deserialize<OutsideAttackStateData>(System.Text.Encoding.UTF8.GetBytes(oldAttack));Assert.IsNull(attack.BombLaunch);Assert.AreEqual(oldAttack,System.Text.Encoding.UTF8.GetString(PortableCheckpointJson.Serialize(attack)));Assert.AreEqual("F71F02F664B90D9E5E8CF9A6C3E3A08448A55486E46AAA60D0969FB964E36959",PortableCheckpointJson.Hash(PortableCheckpointJson.Serialize(attack)));
        }
        [Test] public void 一体目撃破後の探索ソードは範囲内の二体目へ単体命中する()
        {
            using(var s=Sword161(180,1))using(var view=s.AttachPresentation()){
                s.TrialTarget.TakeDamage(120,ElementType.None);
                Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out var error),error);
                Assert.AreEqual(0,s.TrialTarget.CurrentHp);Assert.AreEqual(90,s.SecondTrialTarget.CurrentHp);
            }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void 探索ソードは二体同時に削らず第一標的優先と死亡標的除外を保つ(int kind)
        {
            using(var s=Sword161(kind==2?190:180,1))using(var view=s.AttachPresentation()){
                if(kind==1)s.TrialTarget.TakeDamage(120,ElementType.None);
                if(kind==2)s.SecondTrialTarget.TakeDamage(120,ElementType.None);
                Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));
                Assert.AreEqual(kind==1?0:kind==0?90:120,s.TrialTarget.CurrentHp);
                Assert.AreEqual(kind==2?0:kind==1?90:120,s.SecondTrialTarget.CurrentHp);
                Assert.AreEqual(kind!=2,s.TrialStrike.Hit);
            }
        }
        [TestCase(1,90000L,0L,true)] [TestCase(1,90001L,0L,false)]
        [TestCase(-1,90000L,0L,true)] [TestCase(-1,90001L,0L,false)]
        [TestCase(1,-1L,0L,false)] [TestCase(-1,-1L,0L,false)]
        [TestCase(1,1000L,90000L,true)] [TestCase(-1,1000L,90000L,true)]
        [TestCase(1,1000L,90001L,false)] [TestCase(-1,1000L,90001L,false)]
        public void 第二標的の単体ソードも左右の距離一単位と空中高度境界を守る(int facing,long distance,long height,bool hit)
        {
            using(var s=Sword161())using(var view=s.AttachPresentation()){
                s.TrialTarget.TakeDamage(120,ElementType.None);var state=s.Core.CaptureState();state.Position=OutsideKickTrialDefinition.SecondTargetX-facing*distance;state.Facing=facing;state.Height=height;state.SupportId=height==0?"floor":null;state.Velocity=0;
                typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{state});
                Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));Assert.AreEqual(hit?90:120,s.SecondTrialTarget.CurrentHp);Assert.AreEqual(hit,s.TrialStrike.Hit);
            }
        }
        [Test] public void 第一標的の無敵で防がれても第二標的へ振り替えない()
        {
            using(var s=Sword161(180,1))using(var view=s.AttachPresentation()){
                s.TrialTarget.SetInvincible(1000);Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));
                Assert.AreEqual(120,s.TrialTarget.CurrentHp);Assert.AreEqual(120,s.SecondTrialTarget.CurrentHp);
            }
        }
        [TestCase(0,0)] [TestCase(0,3)] [TestCase(1,0)] [TestCase(1,3)] [TestCase(2,0)] [TestCase(2,3)] [TestCase(3,0)] [TestCase(3,3)]
        public void 第二標的への通常上位炎ソードは保存失敗再試行と発動前後coldで一度だけ命中する(int kind,int at)
        {
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"sword269-"+Guid.NewGuid().ToString("N"));
            try{using(var s=kind==3?Fire180(190,1):Sword161(190,1,startup:3,recovery:8,level:kind==0?ExceedLevel.Normal:kind==1?ExceedLevel.Lv1:ExceedLevel.Lv2)){
                int power=s.Cards.SelectedCard.GetFinalPower();long revision=s.Cards.HandRevision;
                using(var view=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,revision,out _));for(int n=0;n<at;n++)Tick160(s,false);}
                var definitions=Kick214Definitions(s);var runtime=s.CaptureRuntime(definitions);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                Assert.IsNull(runtime.TrialTarget);Assert.AreEqual(at==0?null:(int?)(120-power),runtime.SecondTrialTarget?.Hp);
                var profile=new ClearReturnProfile{Revision=1,CommitId=Guid.NewGuid().ToString("N"),OutsidePlayerSave=actor,OutsideRuntimeSave=runtime,OutsideItemState=new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=runtime.Key()}};
                var io=new Action159Io();var store=new Olca.Unity.ClearReturnFileStore(dir,io);Assert.IsFalse(store.TryWrite(0,profile,out _));Assert.IsFalse(System.IO.File.Exists(store.ActivePath));io.Fail=false;Assert.IsTrue(store.TryWrite(0,profile,out var error),error);
                var bytes=System.IO.File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryWrite(0,profile,out _));CollectionAssert.AreEqual(bytes,System.IO.File.ReadAllBytes(store.ActivePath));var loaded=store.Read(out error);
                using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(loaded.OutsidePlayerSave,loaded.OutsideRuntimeSave,null,definitions);using(var view=cold.AttachPresentation())for(int n=at;n<20;n++)Tick160(cold,false);
                    Assert.AreEqual(120,cold.TrialTarget.CurrentHp);Assert.AreEqual(120-power,cold.SecondTrialTarget.CurrentHp);Assert.AreEqual(revision+1,cold.Cards.HandRevision);var saved=cold.CaptureRuntime(definitions);Assert.IsNull(saved.TrialTarget);Assert.AreEqual(1,saved.SecondTrialTarget.Hits);
                }
            }}finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
        }
        public sealed class LegacyContact267 {public string DefinitionId;public long NextFrame;}
        [Test] public void 標的二体の接触間隔を共有せず個別に保存復元する()
        {
            using(var s=Contact266()){
                using(var l=s.AttachPresentation()){
                    s.TickTraversal(0);Assert.AreEqual(90,s.Player.CurrentHp);
                    var state=s.Core.CaptureState();state.Position=OutsideKickTrialDefinition.SecondTargetX;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{state});s.TickTraversal(0);Assert.AreEqual(80,s.Player.CurrentHp);
                }
                var runtime=s.CaptureRuntime(null);Assert.AreEqual(61,runtime.TrialContact.NextFrame);Assert.AreEqual(62,runtime.TrialContact.SecondNextFrame);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                using(var cold=new OutsideExplorationSession(trialContactDamage:true)){
                    cold.RestoreSavedState(actor,PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(PortableCheckpointJson.Serialize(runtime)),null);
                    using(var a=s.AttachPresentation())using(var b=cold.AttachPresentation()){
                        for(int n=0;n<59;n++){s.TickTraversal(0);cold.TickTraversal(0);Assert.AreEqual(80,cold.Player.CurrentHp);}s.TickTraversal(0);cold.TickTraversal(0);Assert.AreEqual(70,cold.Player.CurrentHp);Assert.AreEqual(s.Player.CurrentHp,cold.Player.CurrentHp);
                    }
                }
                var after=s.CaptureRuntime(null);Assert.AreEqual(0,after.TrialContact.NextFrame);Assert.AreEqual(122,after.TrialContact.SecondNextFrame);Assert.AreEqual(0,after.Copy().TrialContact.NextFrame);Assert.AreEqual(122,after.Copy().TrialContact.SecondNextFrame);
                s.RecoverOutside(null);Assert.IsNull(s.CaptureRuntime(null).TrialContact);
            }
        }
        [Test] public void 二体目の接触保存は旧一体目payloadとkeyを変えず不正時計を拒否する()
        {
            var old=new LegacyContact267{DefinitionId="trial-contact-no-poise-v1",NextFrame=60};var bytes=PortableCheckpointJson.Serialize(old);var loaded=PortableCheckpointJson.Deserialize<OutsideTrialContactData>(bytes);loaded.Validate(0);CollectionAssert.AreEqual(bytes,PortableCheckpointJson.Serialize(loaded));Assert.AreEqual(0,loaded.SecondNextFrame);
            var second=new OutsideTrialContactData{SecondNextFrame=60};second.Validate(0);var copy=PortableCheckpointJson.Deserialize<OutsideTrialContactData>(PortableCheckpointJson.Serialize(second));Assert.AreEqual(0,copy.NextFrame);Assert.AreEqual(60,copy.SecondNextFrame);
            foreach(long invalid in new long[]{-1,0,61}){second.SecondNextFrame=invalid;Assert.Throws<ArgumentException>(()=>second.Validate(0));}second.NextFrame=60;second.SecondNextFrame=-1;Assert.Throws<ArgumentException>(()=>second.Validate(0));
        }
        [TestCase(-1)] [TestCase(1)] public void 二体目も左右境界と空中を既存身体寸法で判定する(int side)
        {
            using(var probe=Contact266()){long edge=OutsideExplorationSession.TrialContactHalfWidth+probe.Core.TraversalProfile.BodyHalfWidth;long delta=OutsideKickTrialDefinition.SecondTargetX-OutsideExplorationSession.TrialTargetX;
                using(var outside=Contact266(delta+side*(edge+1)))using(var l=outside.AttachPresentation()){outside.TrialTarget.TakeDamage(120,ElementType.None);outside.TickTraversal(0);Assert.AreEqual(100,outside.Player.CurrentHp);}
                using(var inside=Contact266(delta+side*edge))using(var l=inside.AttachPresentation()){inside.TrialTarget.TakeDamage(120,ElementType.None);inside.TickTraversal(0);Assert.AreEqual(90,inside.Player.CurrentHp);}
                using(var high=Contact266(delta,OutsideExplorationSession.TrialContactHeight+10000))using(var l=high.AttachPresentation()){high.TickTraversal(0);Assert.AreEqual(100,high.Player.CurrentHp);}
            }
        }
        [Test] public void 一体目死亡でも二体目は接触し二体目死亡後は被害なし()
        {
            using(var s=Contact266(OutsideKickTrialDefinition.SecondTargetX-OutsideExplorationSession.TrialTargetX))using(var l=s.AttachPresentation()){
                s.TrialTarget.TakeDamage(120,ElementType.None);s.TickTraversal(0);Assert.AreEqual(90,s.Player.CurrentHp);s.SecondTrialTarget.TakeDamage(120,ElementType.None);for(int n=0;n<120;n++)s.TickTraversal(0);Assert.AreEqual(90,s.Player.CurrentHp);
            }
        }
        [Test] public void 二体の接触が同じframeに重なる時も各一回だけ計上する()
        {
            using(var s=Contact266((OutsideKickTrialDefinition.SecondTargetX-OutsideExplorationSession.TrialTargetX)/2))using(var l=s.AttachPresentation()){
                s.TickTraversal(0);Assert.AreEqual(80,s.Player.CurrentHp);Assert.IsFalse(s.AdvancePlayerFrame());Assert.AreEqual(80,s.Player.CurrentHp);for(int n=0;n<59;n++)s.TickTraversal(0);Assert.AreEqual(80,s.Player.CurrentHp);s.TickTraversal(0);Assert.AreEqual(60,s.Player.CurrentHp);
            }
        }
        [Test] public void 二体目だけ接触した保存も失敗再試行とcoldで間隔を厳密復元する()
        {
            using(var s=Contact266(OutsideKickTrialDefinition.SecondTargetX-OutsideExplorationSession.TrialTargetX)){
                using(var lease=s.AttachPresentation())s.TickTraversal(0);var runtime=s.CaptureRuntime(null);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;var item=new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=runtime.Key()};var store=new Style231Store{Fail=true};var save=new ClearReturnSession(store);var before=PortableCheckpointJson.Serialize(store.Value);var method=typeof(ClearReturnSession).GetMethod("TryCommitOutsideTrialPoison",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);var args=new object[]{actor,runtime,item,null};
                Assert.IsFalse((bool)method.Invoke(save,args));CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(store.Value));Assert.AreEqual(90,s.Player.CurrentHp);Assert.AreEqual(0,runtime.TrialContact.NextFrame);Assert.AreEqual(61,runtime.TrialContact.SecondNextFrame);store.Fail=false;Assert.IsTrue((bool)method.Invoke(save,args),(string)args[3]);var loaded=new ClearReturnSession(store).Snapshot;Assert.AreEqual(61,loaded.OutsideRuntimeSave.TrialContact.SecondNextFrame);
                using(var cold=new OutsideExplorationSession(trialContactDamage:true)){cold.RestoreSavedState(loaded.OutsidePlayerSave,loaded.OutsideRuntimeSave,null);using(var lease=cold.AttachPresentation()){for(int n=0;n<59;n++)cold.TickTraversal(0);Assert.AreEqual(90,cold.Player.CurrentHp);cold.TickTraversal(0);Assert.AreEqual(80,cold.Player.CurrentHp);}}
            }
        }
        [Test] public void 外界ヒットストップは移動ゲージ毒攻撃時計を三フレーム停止する()
        {
            using(var s=new OutsideExplorationSession()){
                s.TryInitializePlayer(()=>new PlayerCharacter(100));s.EnableTrialHitStop();s.EnableTrialNormalKick();
                s.Core.CardGauge.TrySpend(10);
                using(var lease=s.AttachPresentation()){
                    s.Player.ApplyPoison("hitstop",new StatusEffect(StatusEffectType.Poison,60000,2),60);
                    s.TickTraversal(0);long frame=s.Core.Frame,x=s.Core.Position,gauge=s.Core.CardGauge.CurrentUnits;
                    var poisons=s.Player.CapturePoisons();
                    s.TrialTarget.TakeDamage(1,ElementType.None,hitStopFrames:3);
                    for(int i=0;i<3;i++){
                        Assert.IsFalse(s.ProcessCardUseInput(false,false,true,0,0,out _));
                        s.TickTraversal(1,true,true,true,true);
                        Assert.AreEqual(frame,s.Core.Frame);Assert.AreEqual(x,s.Core.Position);Assert.AreEqual(gauge,s.Core.CardGauge.CurrentUnits);
                        Assert.AreEqual(poisons[0].RemainingUnits,s.Player.CapturePoisons()[0].RemainingUnits);
                    }
                    Assert.IsFalse(s.IsHitStopped);s.TickTraversal(0);Assert.AreEqual(frame+1,s.Core.Frame);
                }
            }
        }
        [Test] public void 外界ヒットストップは多対象の最長値と防御破壊条件を使う()
        {
            using(var s=new OutsideExplorationSession()){
                s.TryInitializePlayer(()=>new PlayerCharacter(100));s.EnableTrialHitStop();
                using(var lease=s.AttachPresentation()){
                    s.TrialTarget.TakeDamage(1,ElementType.None,hitStopFrames:3);
                    s.SecondTrialTarget.TakeDamage(1,ElementType.None,hitStopFrames:5);
                    Assert.AreEqual(5,s.HitStopRemainingFrames);
                    for(int i=0;i<5;i++)s.AdvanceHitStopFrame();
                    s.Player.SetBarrier(15);s.Player.TakeDamage(1,hitStopFrames:3);Assert.IsFalse(s.IsHitStopped);
                    s.Player.TakeDamage(20,hitStopFrames:3);Assert.AreEqual(3,s.HitStopRemainingFrames);
                }
            }
        }
        [Test] public void 外界ヒットストップの残数は非表示再表示と保存復元で保持する()
        {
            using(var s=new OutsideExplorationSession())using(var cold=new OutsideExplorationSession()){
                s.TryInitializePlayer(()=>new PlayerCharacter(100));s.EnableTrialHitStop();
                using(var lease=s.AttachPresentation())s.TrialTarget.TakeDamage(1,ElementType.None,hitStopFrames:3);
                Assert.IsFalse(s.AdvanceHitStopFrame());Assert.AreEqual(3,s.HitStopRemainingFrames);
                var runtime=s.CaptureRuntime();var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                Assert.AreEqual(3,runtime.Copy().HitStopFrames);Assert.AreEqual(0,runtime.ForRun(Guid.NewGuid().ToString("N")).HitStopFrames);
                Assert.IsTrue(cold.RestoreSavedState(actor,runtime,null));Assert.AreEqual(3,cold.HitStopRemainingFrames);
                using(var lease=cold.AttachPresentation())for(int i=0;i<3;i++)cold.TickTraversal(1);
                Assert.AreEqual(runtime.Core.Frame,cold.Core.Frame);Assert.IsFalse(cold.IsHitStopped);
                runtime.HitStopFrames=-1;Assert.Throws<ArgumentException>(()=>runtime.Validate());
            }
        }
        [Test] public void 外界の通常蹴りの実命中から仮ヒットストップを開始する()
        {
            using(var s=Contact266(-OutsideMovementDefinition.UnitsPerWorldUnit)){
                s.EnableTrialNormalKick();s.EnableTrialHitStop();
                using(var lease=s.AttachPresentation()){
                    Assert.IsTrue(s.ProcessCardUseInput(false,false,true,0,0,out _));
                    for(int i=0;i<30&&!s.IsHitStopped;i++)s.TickTraversal(0);
                    Assert.Less(s.TrialTarget.CurrentHp,OutsideExplorationSession.TrialTargetMaximum);
                    Assert.AreEqual(3,s.HitStopRemainingFrames);
                }
            }
        }
        private static void Position452(OutsideExplorationSession s,long x){var state=s.Core.CaptureState();state.Position=x;state.Height=0;state.SupportId="floor";state.Velocity=0;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{state});}
        [TestCase(1140000L)][TestCase(1200000L)][TestCase(1260000L)][TestCase(1218000L)]
        public void 入口452は左右端と中心と旧帰還位置で待機しても試用接触を受けない(long x)
        {
            using(var s=new OutsideExplorationSession(trialContactDamage:true,trialSafeHomePlacement:true)){
                s.TryInitializePlayer(()=>new PlayerCharacter(35));Position452(s,x);Assert.IsTrue(OutsideTrialRoute.CanInspect(s.Core));Assert.AreEqual(14*60000,s.SecondTrialTargetX);
                using(var lease=s.AttachPresentation())for(int n=0;n<180;n++)s.TickTraversal(0);
                Assert.AreEqual(35,s.Player.CurrentHp);Assert.IsFalse(s.Player.IsInvincible);Assert.AreEqual(x,s.Core.Position);Assert.AreEqual(0,s.Core.Height);
                var runtime=s.CaptureRuntime(null);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                using(var restored=new OutsideExplorationSession(trialContactDamage:true,trialSafeHomePlacement:true)){
                    Assert.IsTrue(restored.RestoreSavedState(actor,runtime,null));using(var lease=restored.AttachPresentation())for(int n=0;n<180;n++)restored.TickTraversal(0);Assert.AreEqual(35,restored.Player.CurrentHp);Assert.AreEqual(x,restored.Core.Position);
                }
            }
        }
        [TestCase(840000L)][TestCase(1080000L)]
        public void 配置452は両試用敵の通常接触十ダメージと六十フレームを維持する(long x)
        {
            using(var s=new OutsideExplorationSession(trialContactDamage:true,trialSafeHomePlacement:true)){
                s.TryInitializePlayer(()=>new PlayerCharacter(100));Position452(s,x);using(var lease=s.AttachPresentation()){
                    s.TickTraversal(0);Assert.AreEqual(90,s.Player.CurrentHp);for(int n=0;n<59;n++)s.TickTraversal(0);Assert.AreEqual(90,s.Player.CurrentHp);s.TickTraversal(0);Assert.AreEqual(80,s.Player.CurrentHp);Assert.IsFalse(s.Player.IsInvincible);
                }
            }
        }
        [Test] public void 配置452は旧配置とAnnexと保存された座標キーを変更しない()
        {
            using(var old=new OutsideExplorationSession(trialContactDamage:true))using(var safe=new OutsideExplorationSession(trialContactDamage:true,trialSafeHomePlacement:true)){
                old.TryInitializePlayer(()=>new PlayerCharacter(100));safe.TryInitializePlayer(()=>new PlayerCharacter(100));Assert.AreEqual(OutsideKickTrialDefinition.SecondTargetX,old.SecondTrialTargetX);Assert.AreEqual(old.Core.StateDefinitionKey(),safe.Core.StateDefinitionKey());
                safe.RecoverOutside(OutsideTrialRoute.DoorAnnexPoint);Assert.AreEqual(1560000,safe.SecondTrialTargetX);Assert.AreEqual(1350000,safe.FirstTrialTargetX);
            }
        }
        [Test] public void 配置452は旧保存の座標手札ゲージとpayloadを変えず接触を再開しない()
        {
            using(var old=new OutsideExplorationSession(trialContactDamage:true)){
                old.TryInitializePlayer(()=>new PlayerCharacter(100));var cards=Deck155();var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),new Deck(cards.ToList())).Definitions;
                Assert.IsTrue(old.QueueSelectedDeck("placement452",cards,Owned(cards),new SeededBattleRandom(452),out _));Walk155(old,10*60000);Assert.AreEqual(30,old.Cards.TotalCount);old.Core.CardGauge.Configure(100,0);old.Core.CardGauge.TrySpend(30);Position452(old,1218000);
                using(var lease=old.AttachPresentation())for(int n=0;n<36;n++)old.TickTraversal(0);old.Player.SetHp(35);
                var runtime=old.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(old.Player);actor.Id=runtime.Id;var bytes=PortableCheckpointJson.Serialize(runtime);var actorBytes=PortableCheckpointJson.Serialize(actor);var key=runtime.Cards.Key();long gauge=runtime.Core.GaugeUnits;
                Assert.AreEqual(25,runtime.TrialContact.SecondNextFrame-runtime.Core.Frame);
                using(var safe=new OutsideExplorationSession(trialContactDamage:true,trialSafeHomePlacement:true)){
                    Assert.IsTrue(safe.RestoreSavedState(actor,runtime,null,defs));using(var lease=safe.AttachPresentation())for(int n=0;n<180;n++)safe.TickTraversal(0);
                    Assert.AreEqual(35,safe.Player.CurrentHp);Assert.AreEqual(1218000,safe.Core.Position);Assert.AreEqual(gauge,safe.Core.CardGauge.CurrentUnits);Assert.AreEqual(key,safe.Cards.CaptureState(defs).Key());CollectionAssert.AreEqual(bytes,PortableCheckpointJson.Serialize(runtime));CollectionAssert.AreEqual(actorBytes,PortableCheckpointJson.Serialize(actor));
                    var next=safe.CaptureRuntime(defs).ForRun(Guid.NewGuid().ToString("N"));Assert.AreEqual(1218000,next.Core.Position);Assert.AreEqual(gauge,next.Core.GaugeUnits);Assert.AreEqual(key,next.Cards.Key());
                }
            }
        }
        [TestCase(false)][TestCase(true)]
        public void 配置452の旧途中攻撃は保存の軌道を保持し移動後標的へ偽命中しない(bool bomb)
        {
            using(var old=bomb?Bomb289():Sword161(190,1,startup:3,recovery:8))using(var safe=new OutsideExplorationSession(trialContactDamage:true,trialSafeHomePlacement:true)){
                old.TrialTarget.TakeDamage(120,ElementType.None);int power=old.Cards.SelectedCard.GetFinalPower();
                using(var lease=old.AttachPresentation()){Assert.IsTrue(old.TryUseSelectedCard(old.Cards.SelectedCard,old.Cards.HandRevision,out _));old.TickTraversal(0);}
                var defs=Kick214Definitions(old);var runtime=old.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(old.Player);actor.Id=runtime.Id;var bytes=PortableCheckpointJson.Serialize(runtime);
                Assert.IsTrue(safe.RestoreSavedState(actor,runtime,null,defs));Assert.AreEqual(old.Core.Position,safe.Core.Position);Assert.AreEqual(120,safe.SecondTrialTarget.CurrentHp);
                if(bomb)CollectionAssert.AreEqual(PortableCheckpointJson.Serialize(old.Bombs.Single()),PortableCheckpointJson.Serialize(safe.Bombs.Single()));
                using(var a=old.AttachPresentation())using(var b=safe.AttachPresentation())for(int n=0;n<120;n++){old.TickTraversal(0);safe.TickTraversal(0);}
                Assert.AreEqual(120-power,old.SecondTrialTarget.CurrentHp);Assert.AreEqual(120,safe.SecondTrialTarget.CurrentHp);Assert.AreEqual(old.Player.CurrentHp,safe.Player.CurrentHp);Assert.AreEqual(old.Cards.CaptureState(defs).Key(),safe.Cards.CaptureState(defs).Key());CollectionAssert.AreEqual(bytes,PortableCheckpointJson.Serialize(runtime));
            }
        }
        private static OutsideExplorationSession Contact266(long offset=0,long height=0)
        {
            var s=new OutsideExplorationSession(trialContactDamage:true);s.TryInitializePlayer(()=>new PlayerCharacter(100));
            var state=s.Core.CaptureState();state.Position=OutsideExplorationSession.TrialTargetX+offset;state.Height=height;state.SupportId=height==0?"floor":null;
            typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{state});return s;
        }
        [Test] public void 接触試用は即時十ダメージ後六十論理フレームまで再被害なし()
        {
            using(var s=Contact266())using(var l=s.AttachPresentation()){
                s.TickTraversal(0);Assert.AreEqual(90,s.Player.CurrentHp);Assert.AreEqual(0,s.Player.AccumulatedDamage);Assert.IsFalse(s.Player.IsInvincible);Assert.IsFalse(s.Player.IsStaggered);
                for(int n=0;n<59;n++)s.TickTraversal(0);Assert.AreEqual(90,s.Player.CurrentHp);s.TickTraversal(0);Assert.AreEqual(80,s.Player.CurrentHp);
            }
        }
        [TestCase(-1)] [TestCase(1)] public void 接触試用の左右境界と通り抜けは別判定(int side)
        {
            using(var probe=Contact266()){long edge=OutsideExplorationSession.TrialContactHalfWidth+probe.Core.TraversalProfile.BodyHalfWidth;
                using(var outside=Contact266(side*(edge+1)))using(var l=outside.AttachPresentation()){outside.SecondTrialTarget.TakeDamage(120,ElementType.None);outside.TickTraversal(0);Assert.AreEqual(100,outside.Player.CurrentHp);}
                using(var inside=Contact266(side*edge))using(var l=inside.AttachPresentation()){inside.SecondTrialTarget.TakeDamage(120,ElementType.None);inside.TickTraversal(0);Assert.AreEqual(90,inside.Player.CurrentHp);for(int n=0;n<30;n++)inside.TickTraversal(-side);Assert.That((inside.Core.Position-OutsideExplorationSession.TrialTargetX)*side,Is.LessThan(0));}
            }
        }
        [Test] public void 接触試用は上空と死亡敵と別マップでは発生しない()
        {
            using(var s=Contact266(0,OutsideExplorationSession.TrialContactHeight+10000))using(var l=s.AttachPresentation()){s.TickTraversal(0);Assert.AreEqual(100,s.Player.CurrentHp);}
            using(var s=Contact266())using(var l=s.AttachPresentation()){s.TrialTarget.TakeDamage(120,ElementType.None);s.TickTraversal(0);Assert.AreEqual(100,s.Player.CurrentHp);}
            using(var s=Contact266()){s.RecoverOutside(OutsideTrialRoute.DoorAnnexPoint);using(var l=s.AttachPresentation()){s.TickTraversal(0);Assert.AreEqual(100,s.Player.CurrentHp);}}
        }
        [Test] public void 接触試用のバリアと既存無敵を共通被弾判定へ委譲する()
        {
            using(var s=Contact266())using(var l=s.AttachPresentation()){s.Player.SetBarrier(15);s.TickTraversal(0);Assert.AreEqual(5,s.Player.BarrierHp);Assert.AreEqual(100,s.Player.CurrentHp);for(int n=0;n<60;n++)s.TickTraversal(0);Assert.AreEqual(0,s.Player.BarrierHp);Assert.AreEqual(100,s.Player.CurrentHp);for(int n=0;n<60;n++)s.TickTraversal(0);Assert.AreEqual(90,s.Player.CurrentHp);}
            using(var s=Contact266())using(var l=s.AttachPresentation()){s.Player.SetInvincible(1000);s.TickTraversal(0);Assert.AreEqual(100,s.Player.CurrentHp);for(int n=0;n<60;n++)s.TickTraversal(0);Assert.AreEqual(90,s.Player.CurrentHp);}
        }
        [Test] public void 接触後の再入とcold復元は間隔を保持し読込時に再被害を出さない()
        {
            using(var s=Contact266()){
                using(var l=s.AttachPresentation()){s.TickTraversal(0);for(int n=0;n<17;n++)s.TickTraversal(0);}
                long frame=s.Core.Frame;var runtime=s.CaptureRuntime(null);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;Assert.NotNull(runtime.TrialContact);
                using(var cold=new OutsideExplorationSession(trialContactDamage:true)){
                    cold.RestoreSavedState(actor,PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(PortableCheckpointJson.Serialize(runtime)),null);Assert.AreEqual(90,cold.Player.CurrentHp);Assert.AreEqual(frame,cold.Core.Frame);
                    using(var a=s.AttachPresentation())using(var b=cold.AttachPresentation()){for(int n=0;n<42;n++){s.TickTraversal(0);cold.TickTraversal(0);Assert.AreEqual(90,cold.Player.CurrentHp);}s.TickTraversal(0);cold.TickTraversal(0);Assert.AreEqual(80,cold.Player.CurrentHp);Assert.AreEqual(s.Player.CurrentHp,cold.Player.CurrentHp);}
                }
                var run=runtime.ForRun(Guid.NewGuid().ToString("N"));Assert.IsNull(run.TrialContact);Assert.NotNull(runtime.TrialContact);Assert.AreNotSame(runtime.TrialContact,runtime.Copy().TrialContact);
            }
        }
        [Test] public void 接触保存は未知定義と範囲外時計を拒否し旧nullを追加出力しない()
        {
            using(var s=Contact266()){
                var runtime=s.CaptureRuntime(null);Assert.IsNull(runtime.TrialContact);Assert.That(System.Text.Encoding.UTF8.GetString(PortableCheckpointJson.Serialize(runtime)),Does.Not.Contain("TrialContact"));
                runtime.TrialContact=new OutsideTrialContactData{DefinitionId="unknown",NextFrame=1};Assert.Throws<ArgumentException>(()=>runtime.Validate());runtime.TrialContact.DefinitionId="trial-contact-no-poise-v1";runtime.TrialContact.NextFrame=0;Assert.Throws<ArgumentException>(()=>runtime.Validate());runtime.TrialContact.NextFrame=61;Assert.Throws<ArgumentException>(()=>runtime.Validate());runtime.TrialContact.NextFrame=1;runtime.Validate();
            }
        }
        [Test] public void 未登録Sessionへの接触保存の復元拒否は元個体と時計を維持する()
        {
            using(var s=Contact266())using(var other=new OutsideExplorationSession()){
                using(var l=s.AttachPresentation())s.TickTraversal(0);var runtime=s.CaptureRuntime(null);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;other.TryInitializePlayer(()=>new PlayerCharacter(77));var prior=other.Player;var before=PortableCheckpointJson.Serialize(other.Core.CaptureState());
                Assert.Throws<ArgumentException>(()=>other.RestoreSavedState(actor,runtime,null));Assert.AreSame(prior,other.Player);Assert.AreEqual(77,other.Player.CurrentHp);CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(other.Core.CaptureState()));
            }
        }
        [Test] public void 接触後の保存失敗は元保存と被害間隔を保ち成功再試行後のcoldと一致する()
        {
            using(var s=Contact266()){
                using(var l=s.AttachPresentation())s.TickTraversal(0);var runtime=s.CaptureRuntime(null);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;var state=new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=runtime.Key()};
                var store=new Style231Store{Value=new ClearReturnProfile()};var save=new ClearReturnSession(store);var before=PortableCheckpointJson.Serialize(store.Value);string key=runtime.Key();
                var method=typeof(ClearReturnSession).GetMethod("TryCommitOutsideTrialPoison",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);var args=new object[]{actor,runtime,state,null};store.Fail=true;Assert.IsFalse((bool)method.Invoke(save,args));CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(store.Value));Assert.AreEqual(90,s.Player.CurrentHp);Assert.AreEqual(runtime.TrialContact.NextFrame,s.CaptureRuntime(null).TrialContact.NextFrame);Assert.AreEqual(key,runtime.Key());
                store.Fail=false;Assert.IsTrue((bool)method.Invoke(save,args),(string)args[3]);var cold=new ClearReturnSession(store);Assert.AreEqual(runtime.Key(),cold.Snapshot.OutsideRuntimeSave.Key());Assert.AreEqual(90,cold.Snapshot.OutsidePlayerSave.Player.Hp);Assert.AreEqual(runtime.TrialContact.NextFrame,cold.Snapshot.OutsideRuntimeSave.TrialContact.NextFrame);
            }
        }
        [Test] public void 同フレームの蹴りで撃破した敵から接触ダメージを受けない()
        {
            using(var s=Contact266(-60000))using(var l=s.AttachPresentation()){
                s.EnableTrialNormalKick();s.TrialTarget.TakeDamage(110,ElementType.None);Assert.IsTrue(s.ProcessCardUseInput(false,false,true,0,1,out _));for(int n=0;n<5;n++)s.TickTraversal(0);
                var state=s.Core.CaptureState();state.Position=OutsideExplorationSession.TrialTargetX;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{state});s.TickTraversal(0);
                Assert.IsTrue(s.TrialTarget.IsDead);Assert.AreEqual(100,s.Player.CurrentHp);l.Dispose();Assert.IsNull(s.CaptureRuntime(null).TrialContact);
            }
        }
        [Test] public void 接触の致死後は一度だけ死亡し回復で間隔を初期化する()
        {
            using(var s=Contact266()){s.Player.TakeDamage(95,affectsPoise:false);int deaths=0;s.Player.OnDeath+=()=>deaths++;using(var l=s.AttachPresentation()){s.TickTraversal(0);for(int n=0;n<120;n++)s.TickTraversal(0);Assert.AreEqual(0,s.Player.CurrentHp);Assert.AreEqual(1,deaths);}s.RecoverOutside(null);Assert.AreEqual(100,s.Player.CurrentHp);Assert.IsNull(s.CaptureRuntime(null).TrialContact);}
        }

        [Test] public void 試用回復初期販売は旧売切れ履歴を保持して無制限に購入し失敗と上限を守る()
        {
            var old=OutsideShopDefinition.TrialLimited;var id=old.Offers[1].Id;
            var store=new Style231Store{Value=new ClearReturnProfile{OutsideInventory=new OutsideInventoryData{Currency=20}}};var save=new ClearReturnSession(store);
            for(int n=0;n<2;n++)Assert.IsTrue(save.TryPurchaseOutsideShop(old,id,out _));
            Assert.AreEqual(0,save.OutsideShopRemaining(old,id));var history=save.OutsideInventorySnapshot.ClaimedSources.ToArray();
            var catalog=Olca.Application.Management.TrialCustomizationDefinitions.Catalog();var shop=Olca.Application.Management.TrialCustomizationDefinitions.OutsideShop(catalog,Olca.Application.Management.TrialCustomizationDefinitions.Abilities());
            Assert.AreEqual(int.MaxValue,save.OutsideShopRemaining(shop,id));Assert.AreEqual(0,shop.Offers[0].PurchaseLimit);Assert.AreEqual(0,shop.Offers[1].PurchaseLimit);
            var before=PortableCheckpointJson.Serialize(store.Value);store.Fail=true;Assert.IsFalse(save.TryPurchaseOutsideShop(shop,id,out _));CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(store.Value));store.Fail=false;
            for(int n=0;n<3;n++)Assert.IsTrue(save.TryPurchaseOutsideShop(shop,id,out var error),error);
            var cold=new ClearReturnSession(store);Assert.AreEqual(15,cold.OutsideInventorySnapshot.Currency);Assert.AreEqual(5,cold.OutsideInventorySnapshot.Items.Single(v=>v.Id==OutsideRecoveryItemDefinition.PoisonProvisional.Id).Count);CollectionAssert.AreEqual(history,cold.OutsideInventorySnapshot.ClaimedSources);
            Assert.AreEqual(int.MaxValue,cold.OutsideShopRemaining(shop,id));Assert.AreEqual(0,cold.OutsideShopRemaining(old,id));
            var full=new Style231Store{Value=new ClearReturnProfile{OutsideInventory=new OutsideInventoryData{Currency=20,Items=new[]{new OutsideItemCount{Id=OutsideRecoveryItemDefinition.PoisonProvisional.Id,Count=99}}}}};var capped=new ClearReturnSession(full);Assert.IsFalse(capped.TryPurchaseOutsideShop(shop,id,out _));Assert.AreEqual(0,full.Writes);
            foreach(var fallback in new[]{Olca.Application.Management.TrialCustomizationDefinitions.OutsideShop(null,null),shop})Assert.AreEqual(0,fallback.Offers[1].PurchaseLimit);
        }
        private static CheckpointDefinitions Door239Definitions(OutsideExplorationSession session)
            =>DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),new Deck(((Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(session.Cards)).GetAllCards().ToList())).Definitions;
        [TestCase(false)] [TestCase(true)] public void 扉到着点で死亡後にcold復帰しても選択30枚を一度だけ再装填する(bool annex)
        {
            using(var source=Reload182())using(var cold=new OutsideExplorationSession()){
                var defs=Door239Definitions(source);string point=annex?OutsideTrialRoute.DoorAnnexPoint:OutsideTrialRoute.DoorHomePoint;source.RecoverOutside(point);var actor=OutsidePlayerSaveData.ForRecovery(source.Player);
                cold.ClassifyStartupRestore(true);Assert.IsTrue(cold.RestoreForPresentation(actor,null,point,defs));var data=Deck155();var random=new SeededBattleRandom(239);Assert.IsTrue(cold.QueueSelectedDeck("reload182",data,Owned(data),random,out _));Assert.IsFalse(cold.IsDeckEditingLocation);Assert.IsNull(cold.Cards);Assert.AreEqual(0,random.Draws);
                using(var lease=cold.AttachPresentation()){cold.Core.TickFrame(0);Assert.IsTrue(cold.AdvanceDeckLocation());Assert.AreEqual(30,cold.Cards.TotalCount);Assert.AreEqual(3,cold.Cards.Hand.Count);Assert.AreEqual(0,cold.Cards.SelectedIndex);}
                Assert.IsTrue(OutsideTrialRoute.CanUseDoor(cold.Core));Assert.IsTrue(cold.Cards.TryConsumeSelected(cold.Cards.SelectedCard,cold.Cards.HandRevision,cold.Core.CardGauge,out _));string hand=cold.Cards.CaptureState(defs).Key();long draws=random.Draws;var cards=cold.Cards;Assert.IsFalse(cold.RestoreForPresentation(actor,null,point,defs));Assert.IsTrue(cold.QueueSelectedDeck("reload182",data,Owned(data),new SeededBattleRandom(999),out _));using(var lease=cold.AttachPresentation()){cold.Core.TickFrame(0);Assert.IsFalse(cold.AdvanceDeckLocation());}Assert.AreSame(cards,cold.Cards);Assert.AreEqual(hand,cold.Cards.CaptureState(defs).Key());Assert.AreEqual(draws,random.Draws);Assert.AreEqual(annex?OutsideTrialRoute.AnnexMapId:null,cold.Core.TrialMapId);
            }
        }
        [TestCase(0,false)][TestCase(1,false)][TestCase(2,false)][TestCase(3,false)][TestCase(0,true)][TestCase(1,true)][TestCase(2,true)][TestCase(3,true)]
        public void 発見済み回復地点への移動は地上空中別マップ麻痺から原子的に到着しcoldで維持する(int mode,bool failure)
        {
            using(var model=Reload182()){
                var definitions=Door239Definitions(model);var store=new Style231Store();var save=new ClearReturnSession(store);Assert.IsTrue(save.TryDiscoverOutsideRecoveryPoint(OutsideTrialRoute.RecoveryPointId,out _));
                if(mode==2)model.RecoverOutside(OutsideTrialRoute.DoorAnnexPoint);
                using(var lease=model.AttachPresentation()){
                    if(mode==1){model.Core.TickFrame(0,true,true);model.AdvancePlayerFrame();Assert.IsFalse(model.Core.IsGrounded);}
                    if(mode==3){model.Player.ApplyParalysis(60);model.TickTraversal(0);Assert.IsTrue(model.IsMovementLockedForNextFrame);}
                    var actor=model.Player;var cards=model.Cards;var core=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(model.Core.CaptureState());string cardKey=cards.CaptureState(definitions).Key();var profile=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(save.Snapshot);store.Fail=failure;
                    if(failure){Assert.IsFalse(model.TryFastTravelToRecovery(save,definitions,out _));Assert.IsTrue(lease.IsCurrent);Assert.AreSame(actor,model.Player);Assert.AreSame(cards,model.Cards);Assert.AreEqual(cardKey,cards.CaptureState(definitions).Key());CollectionAssert.AreEqual(core,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(model.Core.CaptureState()));CollectionAssert.AreEqual(profile,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(save.Snapshot));Assert.IsFalse(save.HasPendingSave);Assert.IsNull(save.Error);store.Fail=false;}
                    Assert.IsTrue(model.TryFastTravelToRecovery(save,definitions,out var error),error);Assert.IsFalse(lease.IsCurrent);Assert.AreEqual(OutsideTrialRoute.RecoveryX,model.Core.Position);Assert.IsNull(model.Core.TrialMapId);Assert.IsTrue(model.Core.IsGrounded);Assert.AreEqual(0,model.Core.Frame);Assert.AreEqual(model.Player.MaxHp,model.Player.CurrentHp);Assert.IsFalse(model.IsMovementLockedForNextFrame);Assert.IsEmpty(model.Player.CapturePoisons());Assert.AreEqual(3,model.Cards.Hand.Count);Assert.AreEqual(27,model.Cards.RemainingCount);Assert.AreEqual(0,model.Cards.SelectedIndex);Assert.AreEqual(7,save.Snapshot.Tokens);Assert.AreEqual(OutsideTrialRoute.RecoveryPointId,save.Snapshot.OutsideRecoveryPointId);
                    var saved=save.Snapshot;using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(saved.OutsidePlayerSave,saved.OutsideRuntimeSave,saved.OutsideRecoveryPointId,definitions,model.Core.TraversalProfile);Assert.AreEqual(OutsideTrialRoute.RecoveryX,cold.Core.Position);Assert.AreEqual(model.Cards.CaptureState(definitions).Key(),cold.Cards.CaptureState(definitions).Key());Assert.AreEqual(model.Player.CurrentHp,cold.Player.CurrentHp);}
                }
            }
        }
        [TestCase(0)][TestCase(1)][TestCase(2)] public void 進行中の弾とタメ蹴りは移動失敗なら維持し成功後だけ到着回復で終了する(int mode)
        {
            using(var model=new OutsideExplorationSession()){
                model.TryInitializePlayer(()=>new PlayerCharacter(100));model.EnableTrialNormalKick();var cards=new Olca.Application.Battle.SimpleCardFactory().CreateTrialInitialLoadout().Outside.ToArray();Assert.IsTrue(model.QueueSelectedDeck("ft309-active",cards,Owned(cards),new SeededBattleRandom(309),out _));Walk155(model,10*60000);var defs=Door239Definitions(model);var store=new Style231Store();var save=new ClearReturnSession(store);Assert.IsTrue(save.TryDiscoverOutsideRecoveryPoint(OutsideTrialRoute.RecoveryPointId,out _));
                using(var lease=model.AttachPresentation()){
                    if(mode==2){for(int n=0;n<60;n++)ChargeStep291(model,true,n==0);Assert.IsTrue(ChargeStep291(model,false));Assert.IsTrue(model.NormalKick.IsCharged);}
                    else{string id=mode==0?"bomb":TrialInitialCardDefinitions.Shot;for(int n=0;n<1000&&!model.Cards.Hand.Any(c=>c.Id==id);n++)model.Cards.Reload();model.Cards.TrySelect(model.Cards.Hand.ToList().FindIndex(c=>c.Id==id));Assert.IsTrue(model.TryUseSelectedCard(model.Cards.SelectedCard,model.Cards.HandRevision,out _));for(int n=0;n<30&&(mode==0?model.Bombs.Count:model.InitialShots.Count)==0;n++)Tick160(model);Assert.Greater(mode==0?model.Bombs.Count:model.InitialShots.Count,0);}
                    OutsideRuntimeSaveData Snapshot()=>(OutsideRuntimeSaveData)typeof(OutsideExplorationSession).GetMethod("CaptureItemRuntime",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(model,new object[]{defs});var before=Snapshot();var actor=model.Player;store.Fail=true;Assert.IsFalse(model.TryFastTravelToRecovery(save,defs,out _));var after=Snapshot();after.Id=before.Id;Assert.AreEqual(before.Key(),after.Key());Assert.AreSame(actor,model.Player);Assert.IsTrue(lease.IsCurrent);store.Fail=false;Assert.IsTrue(model.TryFastTravelToRecovery(save,defs,out var error),error);Assert.IsFalse(model.IsAttacking);Assert.AreEqual(0,model.Bombs.Count);Assert.AreEqual(0,model.InitialShots.Count);Assert.AreEqual(0,model.ChargeFrames);Assert.AreEqual(OutsideTrialRoute.RecoveryX,model.Core.Position);
                }
            }
        }
        [TestCase(0)][TestCase(1)][TestCase(2)] public void 移動は死亡HP未確定と致死落下確定から回復せず現在世代を守る(int state)
        {
            using(var model=new OutsideExplorationSession()){
                Assert.IsTrue(model.TryConfigureTraversal(OutsideTraversalProfile.ValidationPit));model.TryInitializePlayer(()=>new PlayerCharacter(100));var cards=Deck155();Assert.IsTrue(model.QueueSelectedDeck("ft309-boundary",cards,Owned(cards),new SeededBattleRandom(309),out _));Walk155(model,10*60000);var defs=Door239Definitions(model);var store=new Style231Store();var save=new ClearReturnSession(store);Assert.IsTrue(save.TryDiscoverOutsideRecoveryPoint(OutsideTrialRoute.RecoveryPointId,out _));
                using(var lease=model.AttachPresentation()){
                    if(state==0)model.Player.SetHp(0);if(state==1)Hit229(model.Player,"BeginHpFrame");if(state==2){var v=model.Core.CaptureState();v.Position=4*60000;v.Height=-model.Core.TraversalProfile.VoidDepth;v.SupportId=null;v.Velocity=0;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(model.Core,new object[]{v});Assert.IsTrue(model.Core.HasFallenOut);Assert.IsFalse(model.Player.IsDead);}
                    try{var actor=model.Player;var core=PortableCheckpointJson.Serialize(model.Core.CaptureState());string deck=model.Cards.CaptureState(defs).Key();int writes=store.Writes;Assert.IsFalse(model.TryFastTravelToRecovery(save,defs,out _));Assert.AreSame(actor,model.Player);Assert.IsTrue(lease.IsCurrent);CollectionAssert.AreEqual(core,PortableCheckpointJson.Serialize(model.Core.CaptureState()));Assert.AreEqual(deck,model.Cards.CaptureState(defs).Key());Assert.AreEqual(writes,store.Writes);Assert.IsNull(save.Snapshot.OutsideRecoveryPointId);}
                    finally{if(state==1){Hit229(model.Player,"CommitHpFrame");Hit229(model.Player,"PublishHpFrame");}}
                }
            }
        }
        [Test] public void 未発見の回復地点へ移動できず保存も現在状態も変更しない()
        {
            using(var model=Reload182()){var store=new Style231Store();var save=new ClearReturnSession(store);var definitions=Door239Definitions(model);var actor=model.Player;using(var lease=model.AttachPresentation()){Assert.IsFalse(model.TryFastTravelToRecovery(save,definitions,out _));Assert.AreSame(actor,model.Player);Assert.IsTrue(lease.IsCurrent);Assert.AreEqual(0,store.Writes);Assert.IsNull(save.Snapshot.OutsideRecoveryPointId);}}
        }
        [Test] public void 試用扉の保存失敗は個体カード時計と表示世代を維持し再試行後だけ到着する()
        {
            using(var s=Reload182()){
                Walk155(s,OutsideTrialRoute.HomeDoorX);var defs=Door239Definitions(s);var before=s.Cards.CaptureState(defs).Key();var actor=s.Player;var cards=s.Cards;long frame=s.Core.Frame,gauge=s.Core.CardGauge.CurrentUnits;
                var store=new Style231Store{Fail=true};var save=new ClearReturnSession(store);string error;using(var lease=s.AttachPresentation()){
                    Assert.IsFalse(s.TryTravelThroughDoor(save,defs,out _));Assert.IsTrue(lease.IsCurrent);Assert.AreSame(actor,s.Player);Assert.AreSame(cards,s.Cards);Assert.AreEqual(before,s.Cards.CaptureState(defs).Key());Assert.AreEqual(frame,s.Core.Frame);Assert.AreEqual(gauge,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(37,s.Player.CurrentHp);Assert.IsFalse(save.HasPendingSave);Assert.IsNull(save.Error);Assert.IsNotNull(save.LastOutsideMapTravelError);
                    store.Fail=false;Assert.IsTrue(s.TryTravelThroughDoor(save,defs,out error),error);Assert.IsFalse(lease.IsCurrent);
                }
                Assert.AreEqual(OutsideTrialRoute.AnnexMapId,s.Core.TrialMapId);Assert.AreEqual(OutsideTrialRoute.AnnexDoorX,s.Core.Position);Assert.AreEqual(s.Player.MaxHp,s.Player.CurrentHp);Assert.AreEqual(0,s.Player.CapturePoisons().Length);Assert.AreEqual(3,s.Cards.Hand.Count);Assert.AreEqual(27,s.Cards.RemainingCount);Assert.AreEqual(0,s.Cards.SelectedIndex);Assert.AreEqual(s.Core.CardGauge.MaximumUnits,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(OutsideTrialRoute.DoorAnnexPoint,save.Snapshot.OutsideRecoveryPointId);
                var saved=save.Snapshot;using(var cold=new OutsideExplorationSession()){
                    cold.RestoreSavedState(saved.OutsidePlayerSave,saved.OutsideRuntimeSave,saved.OutsideRecoveryPointId,defs,s.Core.TraversalProfile);Assert.AreEqual(s.Cards.CaptureState(defs).Key(),cold.Cards.CaptureState(defs).Key());Assert.IsFalse(OutsideTrialRoute.CanInspect(cold.Core));Assert.IsFalse(OutsideTrialRoute.CanRecover(cold.Core));Assert.IsFalse(OutsideTrialRoute.CanEditDeck(cold.Core));
                    using(var lease=cold.AttachPresentation()){Assert.IsFalse(cold.ProcessCardUseInput(true,false,true,1,2,out _));string beforeUse=cold.Cards.CaptureState(defs).Key();long beforeGauge=cold.Core.CardGauge.CurrentUnits;var beforeActor=cold.Player;Assert.IsFalse(cold.TryUseSelectedCard(cold.Cards.SelectedCard,cold.Cards.HandRevision,out _));Assert.AreEqual(beforeUse,cold.Cards.CaptureState(defs).Key());Assert.AreEqual(beforeGauge,cold.Core.CardGauge.CurrentUnits);Assert.AreSame(beforeActor,cold.Player);Assert.IsTrue(cold.TryTravelThroughDoor(save,defs,out error),error);}Assert.IsNull(cold.Core.TrialMapId);Assert.AreEqual(OutsideTrialRoute.HomeDoorX,cold.Core.Position);
                }
            }
        }
        [Test] public void 扉移動後の再表示は空CDを古い時計へ適用せず進行した状態を維持する()
        {
            using(var s=Reload182()){
                Walk155(s,OutsideTrialRoute.HomeDoorX);var defs=Door239Definitions(s);var save=new ClearReturnSession(new Style231Store());using(var lease=s.AttachPresentation())Assert.IsTrue(s.TryTravelThroughDoor(save,defs,out _));var snapshot=save.Snapshot;
                s.Player.SetHp(84);for(int i=0;i<4;i++)s.Core.TickFrame(0,false);long frame=s.Core.Frame;string key=s.Cards.CaptureState(defs).Key();
                Assert.IsFalse(s.RestoreForPresentation(snapshot.OutsidePlayerSave,snapshot.OutsideRuntimeSave,snapshot.OutsideRecoveryPointId,defs,null,snapshot.OutsideItemState));Assert.AreEqual(frame,s.Core.Frame);Assert.AreEqual(84,s.Player.CurrentHp);Assert.AreEqual(key,s.Cards.CaptureState(defs).Key());
            }
        }
        [Test] public void 旧外界保存はマップ欄を省略し未知マップと復帰地点不一致を拒否する()
        {
            using(var s=Reload182()){
                var state=s.Core.CaptureState();Assert.IsFalse(System.Text.Encoding.UTF8.GetString(PortableCheckpointJson.Serialize(state)).Contains("TrialMapId"));state.TrialMapId="unknown239";Assert.Throws<ArgumentException>(()=>state.Validate());
                Walk155(s,OutsideTrialRoute.HomeDoorX);var defs=Door239Definitions(s);var save=new ClearReturnSession(new Style231Store());using(var lease=s.AttachPresentation())Assert.IsTrue(s.TryTravelThroughDoor(save,defs,out _));var v=save.Snapshot;
                using(var cold=new OutsideExplorationSession()){Assert.Throws<ArgumentException>(()=>cold.RestoreSavedState(v.OutsidePlayerSave,v.OutsideRuntimeSave,OutsideTrialRoute.DoorHomePoint,defs));Assert.IsNull(cold.Player);Assert.IsNull(cold.Core.TrialMapId);}
                v.OutsideRuntimeSave.Core.TrialMapId=null;Assert.Throws<ArgumentException>(()=>ClearReturnProfile.Validate(v));
            }
        }
        [Test] public void 試用扉の実ファイル保存は別マップと到着地点を往復保持し保存復元後に回復できる()
        {
            string directory=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"olca-door239-"+Guid.NewGuid().ToString("N"));
            try{using(var s=Reload182()){
                Walk155(s,OutsideTrialRoute.HomeDoorX);var defs=Door239Definitions(s);var save=new ClearReturnSession(new Olca.Unity.ClearReturnFileStore(directory));using(var lease=s.AttachPresentation())Assert.IsTrue(s.TryTravelThroughDoor(save,defs,out var error),error);
                var coldSave=new ClearReturnSession(new Olca.Unity.ClearReturnFileStore(directory));Assert.IsTrue(coldSave.Ready);var v=coldSave.Snapshot;Assert.AreEqual(OutsideTrialRoute.DoorAnnexPoint,v.OutsideRecoveryPointId);
                using(var cold=new OutsideExplorationSession()){
                    cold.RestoreSavedState(v.OutsidePlayerSave,v.OutsideRuntimeSave,v.OutsideRecoveryPointId,defs,s.Core.TraversalProfile);Assert.AreEqual(v.OutsideRuntimeSave.Cards.Key(),cold.Cards.CaptureState(defs).Key());cold.Player.SetHp(1);cold.RecoverOutside(v.OutsideRecoveryPointId);Assert.AreEqual(OutsideTrialRoute.AnnexMapId,cold.Core.TrialMapId);Assert.AreEqual(OutsideTrialRoute.AnnexDoorX,cold.Core.Position);Assert.AreEqual(cold.Player.MaxHp,cold.Player.CurrentHp);
                    using(var lease=cold.AttachPresentation())Assert.IsTrue(cold.TryTravelThroughDoor(coldSave,defs,out var error),error);
                }
                var back=new ClearReturnSession(new Olca.Unity.ClearReturnFileStore(directory)).Snapshot;Assert.AreEqual(OutsideTrialRoute.DoorHomePoint,back.OutsideRecoveryPointId);Assert.IsNull(back.OutsideRuntimeSave.Core.TrialMapId);Assert.AreEqual(OutsideTrialRoute.HomeDoorX,back.OutsideRuntimeSave.Core.Position);
            }}finally{if(System.IO.Directory.Exists(directory))System.IO.Directory.Delete(directory,true);}
        }
        [Test] public void 扉は空中と距離外と未登録デッキを拒否し旧二十枚を変換しない()
        {
            var save=new ClearReturnSession(new Style231Store());using(var s=Reload182()){
                var defs=Door239Definitions(s);using(var lease=s.AttachPresentation())Assert.IsFalse(s.TryTravelThroughDoor(save,defs,out _));Walk155(s,OutsideTrialRoute.HomeDoorX);
                using(var lease=s.AttachPresentation()){s.Core.TickFrame(0,true,true);Assert.IsFalse(s.TryTravelThroughDoor(save,defs,out _));}
            }
            using(var s=new OutsideExplorationSession()){
                s.TryInitializePlayer(()=>new PlayerCharacter(100));var data=CardFixture();s.TryInitializeCards(data,Owned(data),new SeededBattleRandom(239),out _);Walk155(s,OutsideTrialRoute.HomeDoorX);var defs=Door239Definitions(s);string before=s.Cards.CaptureState(defs).Key();using(var lease=s.AttachPresentation())Assert.IsFalse(s.TryTravelThroughDoor(save,defs,out _));Assert.AreEqual(20,s.Cards.TotalCount);Assert.AreEqual(before,s.Cards.CaptureState(defs).Key());
            }
        }
        [Test] public void 初回復帰DTOと受領台帳は同じ座標でも別マップの復帰地点を拒否する()
        {
            using(var session=Reload182()){
                Walk155(session,OutsideTrialRoute.HomeDoorX);var definitions=Door239Definitions(session);var save=new ClearReturnSession(new Style231Store());using(var lease=session.AttachPresentation())Assert.IsTrue(session.TryTravelThroughDoor(save,definitions,out _));
                OutsideRecoveryData Recovery(string point){var entry=OutsideDepartureVitals.Capture(session.Player,false);entry.Runtime=session.CaptureRuntime(definitions);entry.Template.Id=entry.Runtime.Id;return OutsideFirstRecoveryFactory.Create(entry,point,definitions,Guid.NewGuid().ToString("N"));}
                foreach(bool annex in new[]{true,false}){
                    if(!annex)session.RecoverOutside(OutsideTrialRoute.RecoveryPointId);
                    var dto=Recovery(annex?OutsideTrialRoute.DoorAnnexPoint:OutsideTrialRoute.RecoveryPointId);Assert.DoesNotThrow(()=>dto.Validate());Assert.AreEqual(6*60000,dto.Runtime.Core.Position);
                    var receipt=new ClearReceipt{RunId=dto.Player.Id,Fingerprint=new string('a',64),Outcome=RunReturnOutcome.Defeated,OutsideRecovery=dto};var profile=new ClearReturnProfile{Receipts=new[]{receipt}};Assert.DoesNotThrow(()=>ClearReturnProfile.Validate(profile));
                    dto.PointId=annex?OutsideTrialRoute.RecoveryPointId:OutsideTrialRoute.DoorAnnexPoint;
                    StringAssert.Contains("外界マップと復帰地点",Assert.Throws<ArgumentException>(()=>dto.Validate()).Message);StringAssert.Contains("外界マップと復帰地点",Assert.Throws<ArgumentException>(()=>ClearReturnProfile.Validate(profile)).Message);
                }
            }
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)]
        public void 辺販売は支払所持在庫を一括保存し購入だけで解放せずcold後一度だけ適用する(int edge)
        {
            var catalog=Olca.Application.Management.TrialCustomizationDefinitions.CatalogV2();string id=Olca.Application.Management.TrialCustomizationDefinitions.EdgeV2Ids[edge];var offer=OutsideShopOffer.ForUnlock("edge"+edge,id,"辺（カリ）",100);var shop=new OutsideShopDefinition("edges277",new[]{offer},catalog);
            var store=new Style231Store{Value=new ClearReturnProfile{Customization=Olca.Application.Management.TrialCustomizationDefinitions.NewGameProgress(),OutsideInventory=new OutsideInventoryData{Currency=400,ClaimedSources=new[]{"old277"}}}};var save=new ClearReturnSession(store);var before=PortableCheckpointJson.Serialize(store.Value);store.Fail=true;Assert.IsFalse(save.TryPurchaseOutsideShop(shop,offer.Id,out _));CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(store.Value));Assert.AreEqual(1,save.OutsideShopRemaining(shop,offer.Id));Assert.IsEmpty(save.CustomizationSnapshot.OwnedUnlockItems);Assert.IsFalse(save.HasPendingSave);
            store.Fail=false;Assert.IsTrue(save.TryPurchaseOutsideShop(shop,offer.Id,out var error),error);var cold=new ClearReturnSession(store);Assert.AreEqual(300,cold.OutsideInventorySnapshot.Currency);Assert.AreEqual(9,cold.CustomizationSnapshot.UnlockedCells.Length);Assert.AreEqual(1,cold.CustomizationSnapshot.OwnedUnlockItems.Single().Count);Assert.AreEqual(0,cold.OutsideShopRemaining(shop,offer.Id));Assert.Contains("old277",cold.OutsideInventorySnapshot.ClaimedSources);int writes=store.Writes;Assert.IsFalse(cold.TryPurchaseOutsideShop(shop,offer.Id,out _));Assert.AreEqual(writes,store.Writes);Assert.IsTrue(cold.TryApplyCustomizationUnlock(catalog,id),cold.Error);var restored=new ClearReturnSession(store);Assert.AreEqual(edge<2?14:12,restored.CustomizationSnapshot.UnlockedCells.Length);long revision=restored.Snapshot.Revision;Assert.IsTrue(restored.TryApplyCustomizationUnlock(catalog,id));Assert.AreEqual(revision,restored.Snapshot.Revision);
        }
        [TestCase(99,false)][TestCase(100,true)] public void 辺販売の百通貨境界は不足で無書込とし一致時は残高零になる(int currency,bool expected)
        {
            var catalog=Olca.Application.Management.TrialCustomizationDefinitions.CatalogV2();var offer=OutsideShopOffer.ForUnlock("edge",Olca.Application.Management.TrialCustomizationDefinitions.EdgeV2Ids[0],"辺（カリ）",100);var shop=new OutsideShopDefinition("edge-boundary277",new[]{offer},catalog);var store=new Style231Store{Value=new ClearReturnProfile{Customization=Olca.Application.Management.TrialCustomizationDefinitions.NewGameProgress(),OutsideInventory=new OutsideInventoryData{Currency=currency}}};var save=new ClearReturnSession(store);Assert.AreEqual(expected,save.TryPurchaseOutsideShop(shop,offer.Id,out _));Assert.AreEqual(expected?1:0,store.Writes);Assert.AreEqual(expected?0:99,save.OutsideInventorySnapshot.Currency);
        }
        [TestCase(false)][TestCase(true)] public void 無料辺セットと購入は順序によらず再購入と二重解放を拒否し他辺を失わない(bool freeFirst)
        {
            var catalog=Olca.Application.Management.TrialCustomizationDefinitions.CatalogV2();var seed=Olca.Application.Management.TrialCustomizationDefinitions.NewGameProgress();string id=Olca.Application.Management.TrialCustomizationDefinitions.EdgeV2Ids[0];var offer=OutsideShopOffer.ForUnlock("edge",id,"辺（カリ）",100);var shop=new OutsideShopDefinition("edges277",new[]{offer},catalog);var store=new Style231Store{Value=new ClearReturnProfile{Customization=seed,OutsideInventory=new OutsideInventoryData{Currency=400}}};var save=new ClearReturnSession(store);var grant=Olca.Application.Management.TrialCustomizationDefinitions.ProviderFor(seed).Resolve(new CustomizationAcquisitionContext(null)).Snapshot.Candidates.Single(v=>v.UnlockItems.Length==4).ToGrant();
            if(!freeFirst)Assert.IsTrue(save.TryPurchaseOutsideShop(shop,offer.Id,out _));Assert.IsTrue(save.TryGrantCustomization(catalog,grant),save.Error);Assert.AreEqual(freeFirst?1:2,save.CustomizationSnapshot.OwnedUnlockItems.Single(v=>v.Id==id).Count);int writes=store.Writes;Assert.IsFalse(save.TryPurchaseOutsideShop(shop,offer.Id,out _));Assert.AreEqual(writes,store.Writes);foreach(var edge in Olca.Application.Management.TrialCustomizationDefinitions.EdgeV2Ids)Assert.IsTrue(save.TryApplyCustomizationUnlock(catalog,edge),save.Error);Assert.AreEqual(25,new ClearReturnSession(store).CustomizationSnapshot.UnlockedCells.Length);
        }
        [Test] public void 新辺販売は旧七商品と履歴IDを変えず未登録と旧盤面へ混ぜない()
        {
            var factory=new Olca.Application.Battle.SimpleCardFactory();var ability=Olca.Application.Management.TrialCustomizationDefinitions.Abilities();var old=Olca.Application.Management.TrialCustomizationDefinitions.OutsideShop(Olca.Application.Management.TrialCustomizationDefinitions.Catalog(),ability,factory.CollectionCards,new ClearReturnSettings());var next=Olca.Application.Management.TrialCustomizationDefinitions.OutsideShop(Olca.Application.Management.TrialCustomizationDefinitions.CatalogV2(),ability,factory.CollectionCards,new ClearReturnSettings());Assert.AreEqual(7,old.Offers.Count);Assert.AreEqual(11,next.Offers.Count);Assert.AreEqual(old.Id,next.Id);for(int i=0;i<7;i++){Assert.AreEqual(old.Offers[i].Id,next.Offers[i].Id);Assert.AreEqual(old.Offers[i].Price,next.Offers[i].Price);Assert.AreEqual(old.Offers[i].PurchaseLimit,next.Offers[i].PurchaseLimit);}Assert.IsTrue(next.Offers.Skip(7).All(v=>v.Price==100&&v.PurchaseLimit==1&&v.UnlockItemId!=null));Assert.Throws<ArgumentException>(()=>new OutsideShopDefinition("invalid",next.Offers.Skip(7),old.EquipmentCatalog));
        }
        [TestCase(false)][TestCase(true)] public void 地形訪問は表示中の生存個体だけを論理frame単位で蓄積しsnapshotから変更されない(bool dead)
        {
            using(var model=new OutsideExplorationSession()){
                model.TryInitializePlayer(()=>new PlayerCharacter(100));if(dead)model.Player.SetHp(0);
                model.Core.TickFrame(1);Assert.IsFalse(model.AdvancePlayerFrame());Assert.AreEqual(0,model.MapVisitSerial);
                using(var lease=model.AttachPresentation()){
                    for(int i=0;i<80;i++){model.Core.TickFrame(1);model.AdvancePlayerFrame();}
                    if(dead){Assert.AreEqual(0,model.MapVisitSerial);Assert.IsEmpty(model.CaptureMapVisits());return;}
                    Assert.GreaterOrEqual(model.MapVisitSerial,2);var visits=model.CaptureMapVisits();Assert.AreEqual(OutsideMapRevealTrial.HomeMapId,visits.Single().MapId);Assert.IsFalse(model.AdvancePlayerFrame());long serial=model.MapVisitSerial;for(int i=0;i<10;i++)model.TickTraversal(0);Assert.AreEqual(serial,model.MapVisitSerial);visits[0].Cells[0].X=999;Assert.IsFalse(model.CaptureMapVisits()[0].Cells.Any(c=>c.X==999));
                }
            }
        }
        [TestCase(0,0)][TestCase(239999,0)][TestCase(240000,1)][TestCase(1920000,7)]
        public void 地図セルは試用境界で右端を最終セルに含める(long x,int expected)
        {
            var core=new OutsideExplorationCore(OutsideMovementDefinition.ValidationLandingTerrain);var state=core.CaptureState();state.Position=x;
            typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(core,new object[]{state});
            Assert.IsTrue(OutsideMapRevealTrial.TryCell(core,out var map,out var cell));Assert.AreEqual(OutsideMapRevealTrial.HomeMapId,map);Assert.AreEqual(expected,cell.X);Assert.AreEqual(0,cell.Y);
        }
        [Test] public void 地形訪問の保存は失敗で個体や地点を変えず再試行とcoldで和集合を保つ()
        {
            var store=new Style231Store();var save=new ClearReturnSession(store);var before=PortableCheckpointJson.Serialize(save.Snapshot);
            var visits=new[]{new OutsideMapRevealData{MapId=OutsideMapRevealTrial.HomeMapId,Cells=new[]{new OutsideMapCellData{X=2,Y=0}}}};
            store.Fail=true;Assert.IsFalse(save.TryRecordOutsideMapVisits(visits,out _));CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(save.Snapshot));Assert.IsFalse(save.HasPendingSave);Assert.IsNull(save.Error);
            store.Fail=false;Assert.IsTrue(save.TryRecordOutsideMapVisits(visits,out var error),error);int writes=store.Writes;Assert.IsTrue(save.TryRecordOutsideMapVisits(visits,out _));Assert.AreEqual(writes,store.Writes);visits[0].Cells[0].X=3;Assert.AreEqual(2,save.Snapshot.OutsideMapReveals.Single().Cells.Single().X);
            Assert.IsTrue(save.TryRecordOutsideMapVisits(visits,out _));var cold=new ClearReturnSession(store);CollectionAssert.AreEqual(new[]{2,3},cold.Snapshot.OutsideMapReveals.Single().Cells.Select(c=>c.X));Assert.IsNull(cold.Snapshot.OutsideRecoveryPointId);Assert.IsNull(cold.Snapshot.OutsideDiscoveredRecoveryPoints);Assert.IsNull(cold.Snapshot.OutsidePlayerSave);var copy=cold.Snapshot;copy.OutsideMapReveals[0].Cells[0].Y=50;Assert.AreEqual(0,cold.Snapshot.OutsideMapReveals[0].Cells[0].Y);
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)]
        public void 不正な地形開示記録は保存前に拒否し現行保存を変えない(int kind)
        {
            var store=new Style231Store();var save=new ClearReturnSession(store);var map=new OutsideMapRevealData{MapId=OutsideMapRevealTrial.HomeMapId,Cells=new[]{new OutsideMapCellData{X=0,Y=0}}};
            if(kind==0)map.Version=2;else if(kind==1)map.Cells=null;else if(kind==2)map.Cells=new OutsideMapCellData[]{null};else if(kind==3)map.Cells=new[]{new OutsideMapCellData(),new OutsideMapCellData()};else if(kind==4)map.Cells[0].X=-1;else map.MapId="unknown";
            Assert.IsFalse(save.TryRecordOutsideMapVisits(new[]{map},out _));Assert.AreEqual(0,store.Writes);Assert.IsNull(save.Snapshot.OutsideMapReveals);
        }
        [TestCase(0,0)][TestCase(1,33)][TestCase(2,66)][TestCase(3,100)]
        public void 試用地図の率は等重みで切捨て依頼を除外し全部完了だけ百にする(int completed,int expected)
        {
            var objectives=new[]{new OutsideTrialMapObjective("a",OutsideTrialObjectiveKind.Chest),new OutsideTrialMapObjective("b",OutsideTrialObjectiveKind.Boss),new OutsideTrialMapObjective("c",OutsideTrialObjectiveKind.RecoveryPoint),new OutsideTrialMapObjective("q",OutsideTrialObjectiveKind.Quest)};
            Assert.AreEqual(expected,OutsideTrialMapOverview.Percent(objectives,v=>v.Id=="q"||Array.IndexOf(objectives,v)<completed));
            Assert.IsNull(OutsideTrialMapOverview.Percent(Array.Empty<OutsideTrialMapObjective>(),_=>true));Assert.IsNull(OutsideTrialMapOverview.Percent(objectives.Where(v=>v.Kind==OutsideTrialObjectiveKind.Quest),_=>true));
            Assert.Throws<ArgumentException>(()=>OutsideTrialMapOverview.Percent(new[]{objectives[0],objectives[0]},_=>true));
        }
        [Test] public void 百未満を四捨五入で百にせず固有強敵も対象に含める()
        {var data=Enumerable.Range(0,1001).Select(i=>new OutsideTrialMapObjective(i.ToString(),OutsideTrialObjectiveKind.UniqueEnemy)).ToArray();Assert.AreEqual(99,OutsideTrialMapOverview.Percent(data,v=>v.Id!="0"));}
        [TestCase(0,0)][TestCase(1,25)][TestCase(2,50)][TestCase(3,75)][TestCase(4,100)]
        public void 試用Home率は保存済み宝箱と地点からだけ計算し地形や未知購入履歴と無関係(int unlocked,int expected)
        {
            var p=new ClearReturnProfile{OutsideMapReveals=new[]{new OutsideMapRevealData{MapId=OutsideMapRevealTrial.HomeMapId,Cells=Enumerable.Range(0,8).Select(x=>new OutsideMapCellData{X=x,Y=0}).ToArray()}},OutsideInventory=new OutsideInventoryData{ClaimedSources=new[]{OutsideSupplyDefinition.Provisional.Id,OutsideSupplyDefinition.PoisonProvisional.Id,OutsideTrialRoute.CardSupplyId}.Take(Math.Min(3,unlocked)).Concat(new[]{"purchase:unknown"}).ToArray()},OutsideDiscoveredRecoveryPoints=unlocked==4?new[]{OutsideTrialRoute.RecoveryPointId}:null};
            var core=new OutsideExplorationCore(OutsideMovementDefinition.ValidationLandingTerrain);var before=PortableCheckpointJson.Serialize(p);string oldCore=CoreKey141(core);var maps=OutsideTrialMapOverview.Build(p,core);Assert.AreEqual(expected,maps.Single().ExplorationPercent);Assert.AreEqual(8,maps.Single().Cells.Count);maps[0].Cells[0].X=100;CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(p));Assert.AreEqual(oldCore,CoreKey141(core));
        }
        [Test] public void 旧保存は訪問を推測せず別マップ率未登録と現在地を分ける()
        {
            var p=new ClearReturnProfile();var core=new OutsideExplorationCore(OutsideMovementDefinition.ValidationLandingTerrain);var first=OutsideTrialMapOverview.Build(p,core);Assert.AreEqual(1,first.Length);Assert.IsEmpty(first[0].Cells);Assert.IsFalse(first[0].RecoveryKnown);Assert.AreEqual(0,first[0].ExplorationPercent);Assert.IsNull(p.OutsideMapReveals);
            p.OutsideMapReveals=new[]{new OutsideMapRevealData{MapId=OutsideTrialRoute.AnnexMapId,Cells=new[]{new OutsideMapCellData{X=1,Y=0}}}};var maps=OutsideTrialMapOverview.Build(p,core);Assert.AreEqual(2,maps.Length);Assert.IsNull(maps[1].ExplorationPercent);Assert.IsFalse(maps[1].IsCurrent);Assert.IsTrue(maps[0].IsCurrent);Assert.IsFalse(maps[1].RecoveryKnown);
        }
        [TestCase(false)][TestCase(true)] public void マップ入手は対応一地図だけを開示し実訪問移動解放や率を増やさず失敗を再試行する(bool annex)
        {
            var store=new Style231Store();store.Value.OutsideItemRevealedMaps=new[]{"future-map"};store.Value.OutsideMapReveals=new[]{new OutsideMapRevealData{MapId=OutsideMapRevealTrial.HomeMapId,Cells=new[]{new OutsideMapCellData{X=2,Y=0}}}};var save=new ClearReturnSession(store);var original=save.Snapshot;var bytes=PortableCheckpointJson.Serialize(original);string target=annex?OutsideTrialRoute.AnnexMapId:OutsideMapRevealTrial.HomeMapId,other=annex?OutsideMapRevealTrial.HomeMapId:OutsideTrialRoute.AnnexMapId;
            store.Fail=true;Assert.IsFalse(save.TryAcquireTrialOutsideMapItem(target,out _));CollectionAssert.AreEqual(bytes,PortableCheckpointJson.Serialize(save.Snapshot));Assert.IsFalse(save.HasPendingSave);Assert.IsNull(save.Error);store.Fail=false;Assert.IsTrue(save.TryAcquireTrialOutsideMapItem(target,out var error),error);Assert.IsTrue(save.HasOutsideMapItem(target));Assert.IsFalse(save.HasOutsideMapItem(other));Assert.IsTrue(OutsideMapRevealTrial.IsRevealed(save.Snapshot,target,7,250));Assert.IsFalse(OutsideMapRevealTrial.IsRevealed(save.Snapshot,other,7,250));Assert.IsNull(save.Snapshot.OutsideDiscoveredRecoveryPoints);Assert.IsNull(save.Snapshot.OutsideRecoveryPointId);Assert.IsNull(save.Snapshot.OutsidePlayerSave);
            int writes=store.Writes;Assert.IsTrue(save.TryAcquireTrialOutsideMapItem(target,out _));Assert.IsFalse(save.TryAcquireTrialOutsideMapItem("missing",out _));Assert.AreEqual(writes,store.Writes);var cold=new ClearReturnSession(store);Assert.IsTrue(cold.HasOutsideMapItem(target));Assert.IsTrue(cold.HasOutsideMapItem("future-map"));var copy=cold.Snapshot;copy.OutsideItemRevealedMaps[0]="changed";Assert.IsFalse(cold.HasOutsideMapItem("changed"));var normalized=cold.Snapshot;normalized.OutsideItemRevealedMaps=original.OutsideItemRevealedMaps;normalized.Revision=original.Revision;normalized.CommitId=original.CommitId;CollectionAssert.AreEqual(bytes,PortableCheckpointJson.Serialize(normalized));
            var maps=OutsideTrialMapOverview.Build(cold.Snapshot,new OutsideExplorationCore(OutsideMovementDefinition.ValidationLandingTerrain));var itemMap=maps.Single(m=>m.MapId==target);Assert.IsTrue(itemMap.ItemRevealed);if(!annex){Assert.IsTrue(itemMap.RecoveryVisible);Assert.IsFalse(itemMap.RecoveryKnown);Assert.AreEqual(0,itemMap.ExplorationPercent);Assert.AreEqual(1,itemMap.Cells.Count);}else{Assert.IsNull(itemMap.ExplorationPercent);Assert.IsEmpty(itemMap.Cells);}
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)] public void 不正なアイテム開示欄は読み込ませない(int kind)
        {var p=new ClearReturnProfile{OutsideItemRevealedMaps=kind==0?new[]{" "}:kind==1?new string[]{null}:kind==2?new[]{"same","same"}:new[]{new string('a',129)}};Assert.Throws<ArgumentException>(()=>ClearReturnProfile.Validate(p));}
        private sealed class Style231Store:IClearReturnStore
        {
            public ClearReturnProfile Value=new ClearReturnProfile{Tokens=7};public bool Fail;public int Writes;
            public ClearReturnProfile Read(out string error){error=null;return Value.Copy();}
            public bool TryWrite(long expected,ClearReturnProfile next,out string error){Writes++;if(Fail){error="style231 explicit failure";return false;}Assert.AreEqual(Value.Revision,expected);ClearReturnProfile.Validate(next);Value=next.Copy();error=null;return true;}
        }
        private static CustomizationCatalog Shop236Catalog()=>new CustomizationCatalog("shop236-board",new PartsBoardDefinition(1,1,new[]{new Vector2Int(0,0)}),Array.Empty<string>(),new System.Collections.Generic.Dictionary<string,PartShape>{{"part236",new PartShape(new[]{new Vector2Int(0,0)})}},null);
        [TestCase(0)][TestCase(4)] public void 外界カード販売は定義別所持と超過通貨在庫を原子的に保存しcoldで重複しない(int count)
        {
            var card=new Card("shop245","試用カード",1,CardRarity.Normal,CardCategory.Attack,ElementType.Fire,CardSeries.Sword,30,"試用");string hash=CollectionDisplay.DefinitionHash(card);var offer=OutsideShopOffer.ForCard("card-offer",card,3,2,1);var shop=new OutsideShopDefinition("shop245",new[]{offer});
            var store=new Style231Store{Value=new ClearReturnProfile{Tokens=9,OutsideInventory=new OutsideInventoryData{Currency=10},Owned=count==0?Array.Empty<OwnedCardCount>():new[]{new OwnedCardCount{Id=card.Id,Name=card.Name,Rarity=card.Rarity,Level=card.ExceedLevel,DefinitionHash=hash,Count=count}}}};var save=new ClearReturnSession(store,definitions:new[]{card});var before=PortableCheckpointJson.Serialize(store.Value);store.Fail=true;Assert.IsFalse(save.TryPurchaseOutsideShop(shop,offer.Id,out _));CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(store.Value));Assert.AreEqual(10,save.OutsideInventorySnapshot.Currency);Assert.AreEqual(1,save.OutsideShopRemaining(shop,offer.Id));Assert.IsFalse(save.HasPendingSave);
            store.Fail=false;Assert.IsTrue(save.TryPurchaseOutsideShop(shop,offer.Id,out var error),error);var cold=new ClearReturnSession(store,definitions:new[]{card});Assert.AreEqual(count==0?1:4,cold.Snapshot.Owned.Single().Count);Assert.AreEqual(hash,cold.Snapshot.Owned.Single().DefinitionHash);Assert.AreEqual(count==0?9:11,cold.Snapshot.Tokens);Assert.AreEqual(7,cold.OutsideInventorySnapshot.Currency);Assert.AreEqual(0,cold.OutsideShopRemaining(shop,offer.Id));Assert.IsEmpty(cold.Snapshot.SavedDecks);int writes=store.Writes;Assert.IsFalse(cold.TryPurchaseOutsideShop(shop,offer.Id,out _));Assert.AreEqual(writes,store.Writes);
        }
        [Test] public void 外界カード購入は旧hash省略所持を候補内だけ正規化して保存デッキ参照を保持する()
        {
            var card=new Card("shop245","試用カード",1,CardRarity.Normal,CardCategory.Attack,ElementType.Fire,CardSeries.Sword,30,"試用");var offer=OutsideShopOffer.ForCard("card-offer",card,3,2);var shop=new OutsideShopDefinition("shop245",new[]{offer});var deckId=Guid.NewGuid().ToString("N");var store=new Style231Store{Value=new ClearReturnProfile{OutsideInventory=new OutsideInventoryData{Currency=10},Owned=new[]{new OwnedCardCount{Id=card.Id,Name=card.Name,Rarity=card.Rarity,Level=card.ExceedLevel,Count=3}},SavedDecks=new[]{new SavedDepartureDeck{Id=deckId,Name="旧デッキ",Cards=new[]{new SavedDeckCard{Id=card.Id,Level=card.ExceedLevel}}}}}};var save=new ClearReturnSession(store,definitions:new[]{card});var before=PortableCheckpointJson.Serialize(store.Value);Assert.IsTrue(save.CanPurchaseOutsideShop(shop,offer.Id,out _));CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(store.Value));Assert.IsNull(save.Snapshot.Owned.Single().DefinitionHash);store.Fail=true;Assert.IsFalse(save.TryPurchaseOutsideShop(shop,offer.Id,out _));CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(store.Value));Assert.IsNull(save.Snapshot.SavedDecks.Single().Cards.Single().DefinitionKey);
            store.Fail=false;Assert.IsTrue(save.TryPurchaseOutsideShop(shop,offer.Id,out var error),error);var cold=new ClearReturnSession(store,definitions:new[]{card});Assert.AreEqual(4,cold.Snapshot.Owned.Single().Count);Assert.AreEqual(CollectionDisplay.DefinitionHash(card),cold.Snapshot.Owned.Single().DefinitionHash);Assert.AreEqual(deckId,cold.Snapshot.SavedDecks.Single().Id);Assert.AreEqual(CollectionDisplay.DefinitionHash(card),cold.Snapshot.SavedDecks.Single().Cards.Single().DefinitionKey);
        }
        [Test] public void 外界販売カードは登録hashとコピーを守り未知定義と超過overflowを保存前に拒否する()
        {
            var card=new Card("shop245","試用カード",1,CardRarity.Normal,CardCategory.Attack,ElementType.Fire,CardSeries.Sword,30,"試用");var offer=OutsideShopOffer.ForCard("card-offer",card,3,2);string hash=offer.CardDefinitionHash;var altered=offer.CardDefinition;altered.Modifier.BonusDamage=1;Assert.AreEqual(hash,offer.CardDefinitionHash);Assert.AreNotEqual(hash,CollectionDisplay.DefinitionHash(altered));var shop=new OutsideShopDefinition("shop245",new[]{offer});
            foreach(int mode in new[]{0,1,2}){var store=new Style231Store{Value=new ClearReturnProfile{Tokens=long.MaxValue,OutsideInventory=new OutsideInventoryData{Currency=10},Owned=new[]{new OwnedCardCount{Id=card.Id,Name=card.Name,Rarity=card.Rarity,Level=card.ExceedLevel,DefinitionHash=hash,Count=4}}}};var save=new ClearReturnSession(store,definitions:mode==0?null:mode==1?new[]{altered}:new[]{card});var before=PortableCheckpointJson.Serialize(store.Value);Assert.IsFalse(save.TryPurchaseOutsideShop(shop,offer.Id,out _));Assert.AreEqual(0,store.Writes);CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(store.Value));}
        }
        [Test] public void 外界装飾品購入は支払取得在庫の原子性と重複拒否を守りcold後に装備できる()
        {
            var catalog=new CustomizationCatalog("shop244-board",new PartsBoardDefinition(1,1,new[]{new Vector2Int(0,0)}),new[]{"accessory244"},null,null);
            var shop=new OutsideShopDefinition("shop244",new[]{OutsideShopOffer.ForAccessory("accessory-offer","accessory244","仮装飾品",5)},catalog);
            var store=new Style231Store{Value=new ClearReturnProfile{Tokens=9,OutsideInventory=new OutsideInventoryData{Currency=10,ClaimedSources=new[]{"unrelated244"}}}};var save=new ClearReturnSession(store);var before=PortableCheckpointJson.Serialize(store.Value);
            store.Fail=true;Assert.IsFalse(save.TryPurchaseOutsideShop(shop,"accessory-offer",out _));CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(store.Value));Assert.AreEqual(10,save.OutsideInventorySnapshot.Currency);Assert.IsEmpty(save.CustomizationSnapshot.OwnedAccessoryIds);Assert.AreEqual(1,save.OutsideShopRemaining(shop,"accessory-offer"));Assert.IsFalse(save.HasPendingSave);
            store.Fail=false;Assert.IsTrue(save.TryPurchaseOutsideShop(shop,"accessory-offer",out var error),error);var cold=new ClearReturnSession(store);Assert.AreEqual(5,cold.OutsideInventorySnapshot.Currency);CollectionAssert.AreEqual(new[]{"accessory244"},cold.CustomizationSnapshot.OwnedAccessoryIds);Assert.IsEmpty(cold.CustomizationSnapshot.EquippedAccessoryIds);Assert.AreEqual(0,cold.OutsideShopRemaining(shop,"accessory-offer"));Assert.Contains("unrelated244",cold.OutsideInventorySnapshot.ClaimedSources);Assert.AreEqual(9,cold.Snapshot.Tokens);
            int writes=store.Writes;Assert.IsFalse(cold.TryPurchaseOutsideShop(shop,"accessory-offer",out _));Assert.AreEqual(writes,store.Writes);
            var secondShop=new OutsideShopDefinition("other244",new[]{OutsideShopOffer.ForAccessory("accessory-offer","accessory244","仮装飾品",1,0)},catalog);Assert.IsFalse(cold.TryPurchaseOutsideShop(secondShop,"accessory-offer",out error));StringAssert.Contains("ショジズミ",error);Assert.AreEqual(writes,store.Writes);
            Assert.IsTrue(cold.TrySetCustomizationLoadout(catalog,new[]{"accessory244"},Array.Empty<PartPlacement>()),cold.Error);var restored=new ClearReturnSession(store);var abilities=new CustomizationAbilityCatalog("shop244-abilities",new System.Collections.Generic.Dictionary<string,CustomizationAbilityValue>{{"accessory244",new CustomizationAbilityValue(new ElementResistances(fire:10))}},null);Assert.AreEqual(10,abilities.Resolve(new CustomizationLoadoutSources(catalog,restored.CustomizationSnapshot)).CombineElements(new ElementResistances()).Fire);
        }
        [Test] public void 外界装飾品販売は未登録と盤面不一致と攻略中を保存前に拒否する()
        {
            var catalog=new CustomizationCatalog("shop244-board",new PartsBoardDefinition(1,1,new[]{new Vector2Int(0,0)}),new[]{"accessory244"},null,null);var offer=OutsideShopOffer.ForAccessory("a","accessory244","仮装飾品",5);
            Assert.Throws<ArgumentException>(()=>new OutsideShopDefinition("shop244",new[]{offer}));Assert.Throws<ArgumentException>(()=>new OutsideShopDefinition("shop244",new[]{OutsideShopOffer.ForAccessory("u","unknown","不明",1)},catalog));var shop=new OutsideShopDefinition("shop244",new[]{offer},catalog);
            foreach(int mode in new[]{0,1,2}){var store=new Style231Store{Value=new ClearReturnProfile{OutsideInventory=new OutsideInventoryData{Currency=mode==2?4:10},Customization=mode==0?new CustomizationProgress{BoardId="other244"}:null}};var save=new ClearReturnSession(store,isCustomizationRunActive:()=>mode==1);var before=PortableCheckpointJson.Serialize(store.Value);Assert.IsFalse(save.TryPurchaseOutsideShop(shop,"a",out _));Assert.AreEqual(0,store.Writes);CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(store.Value));}
        }
        [Test] public void 外界パーツ購入は支払所持在庫を一括保存して自動配置せずcoldと追加所持を守る()
        {
            var catalog=Shop236Catalog();var shop=new OutsideShopDefinition("shop236",new[]{OutsideShopOffer.ForPart("part-offer","part236","仮パーツ",4)},catalog);var store=new Style231Store{Value=new ClearReturnProfile{Tokens=9,OutsideInventory=new OutsideInventoryData{Currency=10,ClaimedSources=new[]{"unknown236"}},Customization=new CustomizationProgress{OwnedParts=new[]{new CustomizationItemCount{Id="part236",Count=2}}}}};var save=new ClearReturnSession(store);var before=PortableCheckpointJson.Serialize(store.Value);store.Fail=true;Assert.IsFalse(save.TryPurchaseOutsideShop(shop,"part-offer",out _));CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(store.Value));Assert.IsFalse(save.HasPendingSave);Assert.AreEqual(1,new ClearReturnSession(store).OutsideShopRemaining(shop,"part-offer"));store.Fail=false;Assert.IsTrue(save.TryPurchaseOutsideShop(shop,"part-offer",out var error),error);var cold=new ClearReturnSession(store);Assert.AreEqual(6,cold.OutsideInventorySnapshot.Currency);Assert.AreEqual(3,cold.CustomizationSnapshot.OwnedParts.Single().Count);Assert.AreEqual(catalog.BoardId,cold.CustomizationSnapshot.BoardId);Assert.AreEqual(0,cold.CustomizationSnapshot.Placements.Length);Assert.AreEqual(0,cold.CustomizationSnapshot.EquippedAccessoryIds.Length);Assert.AreEqual(9,cold.Snapshot.Tokens);Assert.Contains("unknown236",cold.OutsideInventorySnapshot.ClaimedSources);Assert.AreEqual(0,cold.OutsideShopRemaining(shop,"part-offer"));int writes=store.Writes;Assert.IsFalse(cold.TryPurchaseOutsideShop(shop,"part-offer",out _));Assert.AreEqual(writes,store.Writes);
            var layout=new[]{new PartPlacement("shop236-instance","part236",new Vector2Int(0,0),PartRotation.None)};Assert.IsTrue(cold.TrySetCustomizationLoadout(catalog,Array.Empty<string>(),layout),cold.Error);var abilities=new CustomizationAbilityCatalog("shop236-abilities",null,new System.Collections.Generic.Dictionary<string,CustomizationAbilityValue>{{"part236",new CustomizationAbilityValue(new ElementResistances(fire:5))}});var restored=new ClearReturnSession(store);Assert.AreEqual(5,abilities.Resolve(new CustomizationLoadoutSources(catalog,restored.CustomizationSnapshot)).CombineElements(new ElementResistances()).Fire);
        }
        [Test] public void 外界パーツ販売は未登録盤面不一致所持overflowと攻略中を保存前に拒否する()
        {
            var catalog=Shop236Catalog();var offer=OutsideShopOffer.ForPart("part-offer","part236","仮パーツ",4);Assert.Throws<ArgumentException>(()=>new OutsideShopDefinition("shop236",new[]{offer}));Assert.Throws<ArgumentException>(()=>new OutsideShopDefinition("shop236",new[]{OutsideShopOffer.ForPart("unknown","unknown","不明",1)},catalog));var shop=new OutsideShopDefinition("shop236",new[]{offer},catalog);
            foreach(int mode in new[]{0,1,2}){var store=new Style231Store{Value=new ClearReturnProfile{OutsideInventory=new OutsideInventoryData{Currency=10},Customization=mode==0?new CustomizationProgress{BoardId="other236"}:mode==1?new CustomizationProgress{OwnedParts=new[]{new CustomizationItemCount{Id="part236",Count=int.MaxValue}}}:null}};var save=new ClearReturnSession(store,isCustomizationRunActive:()=>mode==2);var before=PortableCheckpointJson.Serialize(store.Value);Assert.IsFalse(save.TryPurchaseOutsideShop(shop,offer.Id,out _));Assert.AreEqual(0,store.Writes);CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(store.Value));}
        }
        [TestCase(1)][TestCase(2)] public void 外界限定商品は支払取得在庫を一括保存し失敗coldと売切れを保つ(int limit)
        {
            var shop=new OutsideShopDefinition("s/235",new[]{new OutsideShopOffer("p/235",OutsideRecoveryItemDefinition.PoisonProvisional.Id,"毒消し",1,99,limit)});var store=new Style231Store{Value=new ClearReturnProfile{OutsideInventory=new OutsideInventoryData{Currency=10,ClaimedSources=null}}};var save=new ClearReturnSession(store);var old=PortableCheckpointJson.Serialize(store.Value);Assert.AreEqual(limit,save.OutsideShopRemaining(shop,"p/235"));Assert.AreEqual(0,store.Writes);Assert.AreEqual(old,PortableCheckpointJson.Serialize(store.Value));
            for(int i=0;i<limit;i++){store.Fail=true;old=PortableCheckpointJson.Serialize(store.Value);Assert.IsFalse(save.TryPurchaseOutsideShop(shop,"p/235",out _));Assert.AreEqual(old,PortableCheckpointJson.Serialize(store.Value));Assert.AreEqual(limit-i,new ClearReturnSession(store).OutsideShopRemaining(shop,"p/235"));Assert.IsFalse(save.HasPendingSave);store.Fail=false;Assert.IsTrue(save.TryPurchaseOutsideShop(shop,"p/235",out var error),error);save=new ClearReturnSession(store);Assert.AreEqual(limit-i-1,save.OutsideShopRemaining(shop,"p/235"));Assert.AreEqual(9-i,save.OutsideInventorySnapshot.Currency);Assert.AreEqual(i+1,save.OutsideInventorySnapshot.Items.Single().Count);}
            int writes=store.Writes;old=PortableCheckpointJson.Serialize(store.Value);Assert.IsFalse(save.TryPurchaseOutsideShop(shop,"p/235",out var sold));StringAssert.Contains("ウリキレ",sold);Assert.AreEqual(writes,store.Writes);Assert.AreEqual(old,PortableCheckpointJson.Serialize(store.Value));
        }
        [Test] public void 外界限定在庫は未知履歴と欠番を保持し店商品と無制限から分離する()
        {
            var offer=new OutsideShopOffer("a/",OutsideRecoveryItemDefinition.PoisonProvisional.Id,"毒",1,99,3);var shop=new OutsideShopDefinition("x",new[]{offer});string prefix="outside-shop-purchase-v1/1:x/2:a//";var store=new Style231Store{Value=new ClearReturnProfile{OutsideInventory=new OutsideInventoryData{Currency=10,ClaimedSources=new[]{"unknown235",prefix+"invalid",prefix+"2"}}}};var save=new ClearReturnSession(store);Assert.AreEqual(1,save.OutsideShopRemaining(shop,offer.Id));Assert.AreEqual(3,save.OutsideShopRemaining(new OutsideShopDefinition("x/",new[]{offer}),offer.Id));Assert.IsTrue(save.TryPurchaseOutsideShop(shop,offer.Id,out var error),error);Assert.AreEqual(0,save.OutsideShopRemaining(shop,offer.Id));CollectionAssert.IsSubsetOf(new[]{"unknown235",prefix+"invalid",prefix+"2",prefix+"1"},save.OutsideInventorySnapshot.ClaimedSources);var cold=new ClearReturnSession(store);Assert.AreEqual(0,cold.OutsideShopRemaining(shop,offer.Id));Assert.AreEqual(int.MaxValue,cold.OutsideShopRemaining(OutsideShopDefinition.Trial,"poison"));Assert.AreEqual(2,cold.OutsideShopRemaining(OutsideShopDefinition.TrialLimited,"poison-limited-v1"));var snap=cold.OutsideInventorySnapshot;snap.ClaimedSources[0]="mutated";Assert.Contains("unknown235",cold.OutsideInventorySnapshot.ClaimedSources);Assert.Throws<ArgumentException>(()=>new OutsideShopOffer("x","x","x",1,99,-1));
        }
        [Test] public void 外界店は任意資金と購入を一括保存し失敗と取消相当読取で旧所持を変えない()
        {
            var store=new Style231Store{Fail=true,Value=new ClearReturnProfile{Tokens=7,OutsideInventory=new OutsideInventoryData{Currency=0,Items=new[]{new OutsideItemCount{Id="unknown233",Count=9}},ClaimedSources=new[]{"old233"}}}};var save=new ClearReturnSession(store);var before=PortableCheckpointJson.Serialize(store.Value);Assert.IsFalse(save.TryClaimOutsideShopTrialFunds(out _));Assert.AreEqual(before,PortableCheckpointJson.Serialize(store.Value));Assert.IsFalse(save.HasPendingSave);store.Fail=false;Assert.IsTrue(save.TryClaimOutsideShopTrialFunds(out var error),error);Assert.AreEqual(10,save.OutsideInventorySnapshot.Currency);int writes=store.Writes;Assert.IsFalse(save.TryClaimOutsideShopTrialFunds(out _));Assert.AreEqual(writes,store.Writes);
            before=PortableCheckpointJson.Serialize(store.Value);store.Fail=true;Assert.IsFalse(save.TryPurchaseOutsideShop(OutsideShopDefinition.Trial,"heal",out _));Assert.AreEqual(before,PortableCheckpointJson.Serialize(store.Value));Assert.AreEqual(10,save.OutsideInventorySnapshot.Currency);Assert.IsFalse(save.HasPendingSave);store.Fail=false;Assert.IsTrue(save.TryPurchaseOutsideShop(OutsideShopDefinition.Trial,"heal",out error),error);Assert.AreEqual(8,save.OutsideInventorySnapshot.Currency);Assert.AreEqual(1,save.OutsideInventorySnapshot.Items.Single(v=>v.Id==OutsideRecoveryItemDefinition.Provisional.Id).Count);Assert.AreEqual(7,store.Value.Tokens);Assert.AreEqual(9,save.OutsideInventorySnapshot.Items.Single(v=>v.Id=="unknown233").Count);Assert.Contains("old233",save.OutsideInventorySnapshot.ClaimedSources);
            var cold=new ClearReturnSession(store);Assert.AreEqual(8,cold.OutsideInventorySnapshot.Currency);Assert.IsFalse(cold.TryClaimOutsideShopTrialFunds(out _));Assert.IsTrue(cold.TryPurchaseOutsideShop(OutsideShopDefinition.Trial,"poison",out error),error);Assert.AreEqual(7,cold.OutsideInventorySnapshot.Currency);Assert.IsNull(cold.Snapshot.OutsidePlayerSave);Assert.IsNull(cold.Snapshot.OutsideRuntimeSave);
        }
        [Test] public void 外界店は不足と上限と未知商品と資金overflowを保存前に拒否する()
        {
            foreach(int mode in new[]{0,1,2,3}){var store=new Style231Store{Value=new ClearReturnProfile{OutsideInventory=new OutsideInventoryData{Currency=mode==3?long.MaxValue:mode==0?1:10,Items=mode==1?new[]{new OutsideItemCount{Id=OutsideRecoveryItemDefinition.Provisional.Id,Count=99}}:Array.Empty<OutsideItemCount>()}}};var save=new ClearReturnSession(store);var before=PortableCheckpointJson.Serialize(store.Value);Assert.IsFalse(mode==3?save.TryClaimOutsideShopTrialFunds(out _):save.TryPurchaseOutsideShop(OutsideShopDefinition.Trial,mode==2?"unknown":"heal",out _));Assert.AreEqual(0,store.Writes);Assert.AreEqual(before,PortableCheckpointJson.Serialize(store.Value));}
            var legacy=new Style231Store();new ClearReturnSession(legacy);Assert.AreEqual(0,legacy.Writes);Assert.IsNull(legacy.Value.OutsideInventory);Assert.Throws<ArgumentException>(()=>new OutsideShopOffer("x","item","name",0,99));Assert.Throws<ArgumentException>(()=>new OutsideShopDefinition("x",new[]{OutsideShopDefinition.Trial.Offers[0],OutsideShopDefinition.Trial.Offers[0]}));
        }
        [Test] public void 外界試用店は専用地点の接地時だけ利用可能でジャンプと旧mapを混同しない()
        {
            var core=new OutsideExplorationCore(OutsideMovementDefinition.ValidationLandingTerrain);Assert.IsTrue(OutsideTrialRoute.CanVisitShop(core));for(int i=0;i<20;i++)core.TickFrame(1);Assert.IsFalse(OutsideTrialRoute.CanVisitShop(core));for(int i=0;i<20;i++)core.TickFrame(-1);Assert.IsTrue(OutsideTrialRoute.CanVisitShop(core));core.TickFrame(0,true,true);Assert.IsFalse(OutsideTrialRoute.CanVisitShop(core));Assert.IsFalse(OutsideTrialRoute.CanVisitShop(new OutsideExplorationCore(new OutsideMovementDefinition("legacy233",32*OutsideMovementDefinition.UnitsPerWorldUnit,8*OutsideMovementDefinition.UnitsPerWorldUnit,6*OutsideMovementDefinition.UnitsPerWorldUnit))));
        }
        [Test] public void 外界神依の失敗は個体と時計手札を保ち成功とcoldと通常復帰で火から通常へ戻せる()
        {
            using(var s=Sword161()){
                var store=new Style231Store{Fail=true};var save=new ClearReturnSession(store);var defs=Kick214Definitions(s);var cooldowns=(System.Collections.Generic.Dictionary<string,long>)typeof(OutsideExplorationSession).GetField("itemCooldowns",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s);cooldowns["style231-cd"]=s.Core.Frame+120;s.Player.SetHp(80);s.Player.SetBarrier(5);var player=s.Player;var cards=s.Cards;var hand=cards.Hand.ToArray();
                using(var l=s.AttachPresentation()){
                    s.TickTraversal(1,true,true);var before=PortableCheckpointJson.Serialize(s.Core.CaptureState());Assert.IsFalse(s.Core.IsGrounded);Assert.IsFalse(s.TrySwitchOutsideStyle(save,DepartureStyleDefinition.TrialFire,defs,out _));Assert.AreSame(player,s.Player);Assert.AreEqual("basic",player.DepartureStyle.Id);Assert.IsNull(save.Snapshot.SelectedStyleId);CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(s.Core.CaptureState()));
                    store.Fail=false;Assert.IsTrue(s.TrySwitchOutsideStyle(save,DepartureStyleDefinition.TrialFire,defs,out var error),error);Assert.AreSame(player,s.Player);Assert.AreSame(cards,s.Cards);CollectionAssert.AreEqual(hand,cards.Hand);CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(s.Core.CaptureState()));Assert.AreEqual(80,player.CurrentHp);Assert.AreEqual(5,player.BarrierHp);Assert.AreEqual(-50,player.BaseElementResistances.Water);int writes=store.Writes;Assert.IsTrue(s.TrySwitchOutsideStyle(save,DepartureStyleDefinition.TrialFire,defs,out _));Assert.AreEqual(writes,store.Writes);Assert.AreEqual(7,save.Snapshot.Tokens);
                }
                var saved=save.Snapshot;Assert.AreEqual(119,saved.OutsideItemState.Cooldowns.Single().RemainingFrames);using(var cold=new OutsideExplorationSession()){cold.RestoreForPresentation(saved.OutsidePlayerSave,saved.OutsideRuntimeSave,null,defs,itemState:saved.OutsideItemState);Assert.AreEqual(119,cold.ItemCooldownRemaining("style231-cd"));Assert.AreEqual(ElementType.Fire,cold.Player.ActiveElement);Assert.AreEqual(5,cold.Player.BarrierHp);using(var l=cold.AttachPresentation()){Assert.IsTrue(cold.TrySwitchOutsideStyle(save,DepartureStyleDefinition.Basic,defs,out var error),error);Assert.IsTrue(cold.Player.BaseElementResistances.IsNeutral);Assert.AreEqual(ElementType.None,cold.Player.ActiveElement);}Assert.IsNull(save.Snapshot.SelectedStyleId);Assert.AreEqual(DepartureStyleDefinition.TrialFire.Id,saved.OutsidePlayerSave.Player.Style.Id);}
                using(var normal=new OutsideExplorationSession()){normal.ClassifyStartupRestore(true);normal.RestoreForPresentation(saved.OutsidePlayerSave,saved.OutsideRuntimeSave,null,defs);Assert.AreEqual(ElementType.Fire,normal.Player.ActiveElement);Assert.AreEqual(100,normal.Player.CurrentHp);Assert.AreEqual(0,normal.Player.BarrierHp);}
            }
        }
        [Test] public void 外界神依は旧基礎耐性と攻略固定と反映できない無敵を上書きしない()
        {
            using(var s=Sword161())using(var l=s.AttachPresentation()){
                var store=new Style231Store();var save=new ClearReturnSession(store);s.Player.SetElementResistances(new ElementResistances(fire:5));Assert.IsFalse(s.TrySwitchOutsideStyle(save,DepartureStyleDefinition.TrialFire,null,out _));Assert.AreEqual(5,s.Player.BaseElementResistances.Fire);s.Player.SetElementResistances(ElementResistances.Neutral);s.Player.SetInvincible(1000);Assert.IsFalse(s.TrySwitchOutsideStyle(save,DepartureStyleDefinition.TrialFire,null,out _));s.Player.TickInvincible(1000);Hit229(s.Player,"FreezeDepartureState");Assert.IsFalse(s.TrySwitchOutsideStyle(save,DepartureStyleDefinition.TrialFire,null,out _));Assert.AreEqual(0,store.Writes);
            }
        }
        [Test] public void 外界カエンは火の試用キックを一回命中し動作中の切替を拒否する()
        {
            using(var s=Sword161())using(var l=s.AttachPresentation()){
                var save=new ClearReturnSession(new Style231Store());s.EnableTrialNormalKick();ElementType? element=null;int hits=0;s.TrialTarget.OnDamageObserved+=hit=>{element=hit.Element;hits++;};Assert.IsTrue(s.TrySwitchOutsideStyle(save,DepartureStyleDefinition.TrialFire,Kick214Definitions(s),out _));Assert.IsTrue(s.ProcessCardUseInput(false,false,true,0,1,out _));Assert.IsFalse(s.TrySwitchOutsideStyle(save,DepartureStyleDefinition.Basic,null,out _));for(int i=0;i<30;i++)Kick214Tick(s);Assert.AreEqual(ElementType.Fire,element);Assert.AreEqual(1,hits);Assert.AreEqual(110,s.TrialTarget.CurrentHp);
            }
        }
        private static object Hit229(PlayerCharacter p,string method,params object[] args)=>typeof(PlayerCharacter).GetMethod(method,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(p,args);
        [Test] public void 無敵中の落下死亡から回復後は残無敵を解除して保存とackを完了できる()
        {
            using(var s=Sword161()){
                s.Player.SetInvincible(3000);Assert.Throws<ArgumentException>(()=>OutsidePlayerSaveData.Capture(s.Player));Hit229(s.Player,"TakeFallDamage",100);Assert.IsTrue(s.Player.IsDead);var recovered=OutsidePlayerSaveData.ForRecovery(s.Player);s.RecoverOutside(null);Assert.IsFalse(s.Player.IsInvincible);Assert.AreEqual(0,s.Player.InvincibleDurationMs);Assert.AreEqual(100,s.Player.CurrentHp);Assert.DoesNotThrow(()=>s.AcknowledgeRecovery(recovered));Assert.IsNull(OutsidePlayerSaveData.Capture(s.Player).HitState);
            }
        }
        public sealed class LegacyHitActor229 {public int Version;public string Id;public CheckpointPlayerDto Player;public int[] RawBaseElements;}
        [Test] public void 外界被弾ゼロ欄省略は旧Actorのbytesとkeyを維持する()
        {
            var actor=OutsidePlayerSaveData.Capture(new PlayerCharacter(100));var old=new LegacyHitActor229{Version=actor.Version,Id=actor.Id,Player=actor.Player,RawBaseElements=actor.RawBaseElements};var bytes=PortableCheckpointJson.Serialize(old);var loaded=PortableCheckpointJson.Deserialize<OutsidePlayerSaveData>(bytes);Assert.IsNull(loaded.HitState);CollectionAssert.AreEqual(bytes,PortableCheckpointJson.Serialize(loaded));Assert.AreEqual(actor.Key(),loaded.Key());
        }
        [TestCase(false)] [TestCase(true)] public void 強靭蓄積と怯みの端数unitを厳密復元して二重被害通知を起こさない(bool stagger)
        {
            var p=new PlayerCharacter(100,poise:30,staggerDurationFrames:18,poiseRecoveryDelayFrames:180);p.TakeDamage(stagger?30:10);Hit229(p,"TickPoiseRecovery",1,false);if(stagger)Hit229(p,"TickStagger",1,false);var actor=OutsidePlayerSaveData.Capture(p);Assert.NotNull(actor.HitState);Assert.AreEqual(8997,actor.HitState.RecoveryUnits);Assert.AreEqual(stagger?897:0,actor.HitState.StaggerUnits);var q=PortableCheckpointJson.Deserialize<OutsidePlayerSaveData>(PortableCheckpointJson.Serialize(actor)).Restore();Assert.AreEqual(p.CurrentHp,q.CurrentHp);Assert.AreEqual(p.AccumulatedDamage,q.AccumulatedDamage);Assert.AreEqual(p.StaggerRemainingFrames,q.StaggerRemainingFrames);int notifications=0;q.OnHpChanged+=(_,__)=>notifications++;q.OnStaggered+=()=>notifications++;Hit229(q,"RestoreHitState",actor.HitState);Assert.AreEqual(0,notifications);
            for(int i=0;i<180;i++){Hit229(p,"TickPoiseRecovery",0,true);Hit229(q,"TickPoiseRecovery",0,true);Hit229(p,"TickStagger",0,true);Hit229(q,"TickStagger",0,true);Assert.AreEqual(p.AccumulatedDamage,q.AccumulatedDamage);Assert.AreEqual(p.StaggerRemainingFrames,q.StaggerRemainingFrames);Assert.AreEqual(p.CurrentHp,q.CurrentHp);}Assert.AreEqual(0,q.AccumulatedDamage);
        }
        [Test] public void 不正被弾残時間と反映途中と無敵中は外界保存を拒否する()
        {
            var p=new PlayerCharacter(100);Hit229(p,"BeginHpFrame");Assert.Throws<ArgumentException>(()=>OutsidePlayerSaveData.Capture(p));Hit229(p,"CommitHpFrame");Hit229(p,"PublishHpFrame");p.SetInvincible(10);Assert.Throws<ArgumentException>(()=>OutsidePlayerSaveData.Capture(p));Hit229(p,"ClearInvincibility");var actor=OutsidePlayerSaveData.Capture(p);actor.HitState=new PlayerHitStateData{AccumulatedDamage=1,StaggerUnits=-1};Assert.Throws<ArgumentException>(()=>actor.Restore());actor.HitState.StaggerUnits=19*50;Assert.Throws<ArgumentException>(()=>actor.Validate());actor.HitState.StaggerUnits=0;actor.HitState.RecoveryUnits=1;Assert.Throws<ArgumentException>(()=>actor.Validate());actor.HitState.RecoveryUnits=0;actor.HitState.AccumulatedDamage=p.Poise;Assert.Throws<ArgumentException>(()=>actor.Validate());
        }
        [Test] public void 再挑戦の実Buildは入場前強靭を保持し初回帰還と回復個体は解除する()
        {
            var p=new PlayerCharacter(100);p.TakeDamage(10);var actor=OutsidePlayerSaveData.Capture(p);var retry=new OutsideRetryReturnData{EntryLevel=1,Entry=actor};var result=retry.Build(Guid.NewGuid().ToString("N"),1,new ClearReturnSettings());Assert.AreEqual(10,result.Restore().AccumulatedDamage);Assert.AreNotSame(actor.HitState,result.HitState);var first=new OutsideClearEndData{EntryLevel=1,Entry=actor,End=actor.Player.Copy()}.Build(Guid.NewGuid().ToString("N"),1,new ClearReturnSettings());Assert.IsNull(first.HitState);Assert.IsNull(OutsidePlayerSaveData.ForRecovery(p).HitState);Assert.NotNull(actor.HitState);
        }
        private static bool OutsideHit412(PlayerCharacter p,int damage=10,bool enabled=true)
        {return (bool)Hit229(p,"TryTakeOutsideHit",damage,ElementType.None,10,enabled?600:0);}
        private static void HpFrame412(PlayerCharacter p,Action hit)
        {Hit229(p,"BeginHpFrame");try{hit();p.TickInvincibleFrame();}finally{Hit229(p,"CommitHpFrame");Hit229(p,"PublishHpFrame");}}
        private static OutsidePlayerSaveData LegacyActor412(bool hit)
        {var p=new PlayerCharacter(100,staggerDurationFrames:18);if(hit)p.TakeDamage(10);var s=OutsidePlayerSaveData.Capture(p);s.Id="41200000000000000000000000000000";return s;}
        [Test] public void 探索被弾無敵412の旧保存無被弾は基準版の実JSONとキーに一致する()
        {var s=LegacyActor412(false);var bytes=Convert.FromBase64String("eyJJZCI6IjQxMjAwMDAwMDAwMDAwMDAwMDAwMDAwMDAwMDAwMDAwIiwiUGxheWVyIjp7IkFkZGl0aW9uYWxFbGVtZW50UmVzaXN0YW5jZXMiOm51bGwsIkF0dGFja0dyb3d0aCI6bnVsbCwiQXR0YWNrUG93ZXIiOjEwLCJCbGluZFJlc2lzdGFuY2UiOjAsIkNvbmZ1c2lvblJlc2lzdGFuY2UiOjAsIkN1c3RvbVNwZWVkIjoxLCJDdXN0b21pemF0aW9uQWJpbGl0aWVzIjpudWxsLCJFYXJ0aFJlc2lzdGFuY2UiOjAsIkZpcmVSZXNpc3RhbmNlIjowLCJHcmlkWCI6MCwiR3JpZFkiOjAsIkhwIjoxMDAsIk1heEhwIjoxMDAsIlBhcmFseXplUmVzaXN0YW5jZSI6MCwiUG9pc2UiOjMwLCJQb2lzZVJlY292ZXJ5RnJhbWVzIjpudWxsLCJQb2lzb25SZXNpc3RhbmNlIjowLCJQb2lzb25zIjpbXSwiUmF3QmFzZUVhcnRoUmVzaXN0YW5jZSI6bnVsbCwiUmF3QmFzZUZpcmVSZXNpc3RhbmNlIjpudWxsLCJSYXdCYXNlV2F0ZXJSZXNpc3RhbmNlIjpudWxsLCJSYXdCYXNlV2luZFJlc2lzdGFuY2UiOm51bGwsIlN0YWdnZXJGcmFtZXMiOjE4LCJTdHlsZSI6bnVsbCwiVGltZWRBaWxtZW50cyI6bnVsbCwiV2F0ZXJSZXNpc3RhbmNlIjowLCJXaW5kUmVzaXN0YW5jZSI6MH0sIlJhd0Jhc2VFbGVtZW50cyI6WzAsMCwwLDBdLCJWZXJzaW9uIjoxfQ==");CollectionAssert.AreEqual(bytes,PortableCheckpointJson.Serialize(s));Assert.AreEqual("4EA6179B4C31BEE603A3211644C6F512F9C7F62C454B1F35FF772B98C4B5262F",s.Key());var old=PortableCheckpointJson.Deserialize<OutsidePlayerSaveData>(bytes);Assert.IsNull(old.HitInvincibility);Assert.AreEqual(s.Key(),old.Key());Assert.IsFalse(old.Restore().IsInvincible);}
        [Test] public void 探索被弾無敵412の旧保存被弾済みは基準版の実JSONとキーに一致する()
        {var s=LegacyActor412(true);var bytes=Convert.FromBase64String("eyJIaXRTdGF0ZSI6eyJBY2N1bXVsYXRlZERhbWFnZSI6MTAsIlJlY292ZXJ5VW5pdHMiOjAsIlN0YWdnZXJVbml0cyI6MH0sIklkIjoiNDEyMDAwMDAwMDAwMDAwMDAwMDAwMDAwMDAwMDAwMDAiLCJQbGF5ZXIiOnsiQWRkaXRpb25hbEVsZW1lbnRSZXNpc3RhbmNlcyI6bnVsbCwiQXR0YWNrR3Jvd3RoIjpudWxsLCJBdHRhY2tQb3dlciI6MTAsIkJsaW5kUmVzaXN0YW5jZSI6MCwiQ29uZnVzaW9uUmVzaXN0YW5jZSI6MCwiQ3VzdG9tU3BlZWQiOjEsIkN1c3RvbWl6YXRpb25BYmlsaXRpZXMiOm51bGwsIkVhcnRoUmVzaXN0YW5jZSI6MCwiRmlyZVJlc2lzdGFuY2UiOjAsIkdyaWRYIjowLCJHcmlkWSI6MCwiSHAiOjkwLCJNYXhIcCI6MTAwLCJQYXJhbHl6ZVJlc2lzdGFuY2UiOjAsIlBvaXNlIjozMCwiUG9pc2VSZWNvdmVyeUZyYW1lcyI6bnVsbCwiUG9pc29uUmVzaXN0YW5jZSI6MCwiUG9pc29ucyI6W10sIlJhd0Jhc2VFYXJ0aFJlc2lzdGFuY2UiOm51bGwsIlJhd0Jhc2VGaXJlUmVzaXN0YW5jZSI6bnVsbCwiUmF3QmFzZVdhdGVyUmVzaXN0YW5jZSI6bnVsbCwiUmF3QmFzZVdpbmRSZXNpc3RhbmNlIjpudWxsLCJTdGFnZ2VyRnJhbWVzIjoxOCwiU3R5bGUiOm51bGwsIlRpbWVkQWlsbWVudHMiOm51bGwsIldhdGVyUmVzaXN0YW5jZSI6MCwiV2luZFJlc2lzdGFuY2UiOjB9LCJSYXdCYXNlRWxlbWVudHMiOlswLDAsMCwwXSwiVmVyc2lvbiI6MX0=");CollectionAssert.AreEqual(bytes,PortableCheckpointJson.Serialize(s));Assert.AreEqual("9B13FEEEF6EC0A23D6A63BA77C04FCFBF7D8E4A11B5EDC7733FB1BB585152B4A",s.Key());var old=PortableCheckpointJson.Deserialize<OutsidePlayerSaveData>(bytes);Assert.IsNull(old.HitInvincibility);Assert.AreEqual(s.Key(),old.Key());Assert.IsFalse(old.Restore().IsInvincible);}
        [Test] public void 探索被弾無敵412は同frame二打を受け翌frameから三十六frame防ぐ()
        {
            var p=new PlayerCharacter(100,staggerDurationFrames:18);int accepted=0;HpFrame412(p,()=>{if(OutsideHit412(p))accepted++;if(OutsideHit412(p))accepted++;Assert.IsFalse(p.IsInvincible);});Assert.AreEqual(2,accepted);Assert.AreEqual(80,p.CurrentHp);Assert.AreEqual(1800,OutsidePlayerSaveData.Capture(p).HitInvincibility.RemainingUnits);
            for(int n=1;n<=36;n++){HpFrame412(p,()=>Assert.IsFalse(OutsideHit412(p)));Assert.AreEqual(80,p.CurrentHp);if(n==1){Assert.AreEqual(584,p.InvincibleDurationMs);Assert.AreEqual(1750,OutsidePlayerSaveData.Capture(p).HitInvincibility.RemainingUnits);}}
            Assert.IsFalse(p.IsInvincible);Assert.IsNull(OutsidePlayerSaveData.Capture(p).HitInvincibility);HpFrame412(p,()=>Assert.IsTrue(OutsideHit412(p)));Assert.AreEqual(70,p.CurrentHp);
        }
        [TestCase(0,1,1797)][TestCase(35,16,2)][TestCase(34,33,1)]
        public void 探索被弾無敵412のms端数は切上げ表示へ戻さず厳密復元する(int frames,int ms,long units)
        {
            var p=new PlayerCharacter(100,staggerDurationFrames:18);HpFrame412(p,()=>OutsideHit412(p));for(int n=0;n<frames;n++)p.TickInvincibleFrame();p.TickInvincible(ms);var s=OutsidePlayerSaveData.Capture(p);Assert.AreEqual(units,s.HitInvincibility.RemainingUnits);var copy=s.Copy();Assert.AreNotSame(s.HitInvincibility,copy.HitInvincibility);Assert.AreEqual(s.Key(),copy.Key());var q=PortableCheckpointJson.Deserialize<OutsidePlayerSaveData>(PortableCheckpointJson.Serialize(s)).Restore();Assert.AreEqual(units,OutsidePlayerSaveData.Capture(q).HitInvincibility.RemainingUnits);p.TickInvincibleFrame();q.TickInvincibleFrame();Assert.AreEqual(p.IsInvincible,q.IsInvincible);Assert.AreEqual(p.InvincibleDurationMs,q.InvincibleDurationMs);
        }
        [TestCase(false)][TestCase(true)]
        public void 探索被弾無敵412と汎用の同frame混在は順序によらず汎用所有で退避を拒否する(bool genericFirst)
        {
            var p=new PlayerCharacter(100);HpFrame412(p,()=>{Assert.IsTrue(p.TryTakeDamage(10));if(genericFirst)p.SetInvincible(200);Hit229(p,"SetOutsideHitInvincible",600);if(!genericFirst)p.SetInvincible(200);});Assert.AreEqual(600,p.InvincibleDurationMs);Assert.Throws<ArgumentException>(()=>OutsidePlayerSaveData.Capture(p));
            p.TickInvincible(600);Assert.IsFalse(p.IsInvincible);Assert.IsNull(OutsidePlayerSaveData.Capture(p).HitInvincibility);
        }
        [Test] public void 探索被弾無敵412は既存汎用を所有し直さず零指定は従来noOpを保つ()
        {
            var p=new PlayerCharacter(100);p.SetInvincible(900);Hit229(p,"SetOutsideHitInvincible",600);Assert.AreEqual(900,p.InvincibleDurationMs);Assert.Throws<ArgumentException>(()=>OutsidePlayerSaveData.Capture(p));Hit229(p,"ClearInvincibility");HpFrame412(p,()=>OutsideHit412(p));p.SetInvincible(0);p.SetInvincible(-1);Assert.AreEqual(1800,OutsidePlayerSaveData.Capture(p).HitInvincibility.RemainingUnits);p.SetInvincible(1);Assert.Throws<ArgumentException>(()=>OutsidePlayerSaveData.Capture(p));
        }
        [TestCase(25,5,true)][TestCase(15,0,false)]
        public void 探索被弾無敵412は全HP確定後の生存だけを通知前に保護する(int hp,int final,bool alive)
        {
            var p=new PlayerCharacter(100);p.SetHp(hp);int accepted=0,notified=-1,deaths=0;p.OnHpChanged+=(h,m)=>{notified=p.InvincibleDurationMs;Assert.AreEqual(final,h);};p.OnDeath+=()=>{deaths++;Assert.IsFalse(p.IsInvincible);};HpFrame412(p,()=>{if(OutsideHit412(p))accepted++;if(OutsideHit412(p))accepted++;});Assert.AreEqual(2,accepted);Assert.AreEqual(final,p.CurrentHp);Assert.AreEqual(alive?600:0,notified);Assert.AreEqual(alive?0:1,deaths);Assert.AreEqual(alive,p.IsInvincible);
        }
        [TestCase(false)][TestCase(true)]
        public void 探索被弾無敵412は設定なしとバリア完全吸収で付与しない(bool barrier)
        {
            var p=new PlayerCharacter(100);if(barrier)p.SetBarrier(10);HpFrame412(p,()=>Assert.AreEqual(!barrier,OutsideHit412(p,enabled:barrier)));Assert.AreEqual(barrier?100:90,p.CurrentHp);Assert.IsFalse(p.IsInvincible);Assert.IsNull(OutsidePlayerSaveData.Capture(p).HitInvincibility);
        }
        [Test] public void 探索被弾無敵412は回復初回帰還で解除し再挑戦Entryだけを厳密copyする()
        {
            var p=new PlayerCharacter(100,staggerDurationFrames:18);HpFrame412(p,()=>OutsideHit412(p));p.TickInvincibleFrame();var actor=OutsidePlayerSaveData.Capture(p);Assert.IsNull(OutsidePlayerSaveData.ForRecovery(p).HitInvincibility);var end=new OutsideClearEndData{EntryLevel=1,Entry=actor,End=actor.Player.Copy()}.Build(Guid.NewGuid().ToString("N"),1,new ClearReturnSettings());Assert.IsNull(end.HitInvincibility);var retry=new OutsideRetryReturnData{EntryLevel=1,Entry=actor}.Build(Guid.NewGuid().ToString("N"),1,new ClearReturnSettings());Assert.AreEqual(1750,retry.HitInvincibility.RemainingUnits);Assert.AreNotSame(actor.HitInvincibility,retry.HitInvincibility);var fresh=new PlayerCharacter(100);new OutsideDepartureVitals{Hp=90,MaxHp=100,Template=actor,Poisons=Array.Empty<PlayerPoisonDto>()}.ApplyToStart(fresh);Assert.IsFalse(fresh.IsInvincible);Hit229(p,"ClearInvincibility");Assert.IsFalse(p.IsInvincible);Assert.IsNull(OutsidePlayerSaveData.Capture(p).HitInvincibility);
        }
        [TestCase(0)][TestCase(1801)]
        public void 探索被弾無敵412は未登録の残時間を復元前に拒否する(long units)
        {var s=LegacyActor412(false);s.HitInvincibility=new OutsideHitInvincibilityData{RemainingUnits=units};Assert.Throws<ArgumentException>(()=>s.Restore());s.HitInvincibility=new OutsideHitInvincibilityData{DefinitionId="unknown",RemainingUnits=50};Assert.Throws<ArgumentException>(()=>s.Restore());}

        private static long OutsideUnits412(PlayerCharacter p)=>OutsidePlayerSaveData.Capture(p).HitInvincibility?.RemainingUnits??0;
        private static int Hits412(PlayerCharacter p)=>Convert.ToInt32(typeof(PlayerCharacter).GetProperty("TotalHitsTaken",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(p));
        [TestCase(36,false)][TestCase(37,true)]
        public void 探索被弾無敵412は初接触の期限を独立した実frameの境界で判定する(int at,bool damage)
        {
            using(var s=Contact266(-58800)){
                long h;using(var lease=s.AttachPresentation()){
                    Assert.IsTrue(s.SetTrialEnemyAttack(true,true,true));for(int n=0;n<60;n++)s.TickTraversal(0);h=s.Core.Frame;Assert.AreEqual(90,s.Player.CurrentHp);Assert.AreEqual(1,Hits412(s.Player));Assert.AreEqual(1800,OutsideUnits412(s.Player));Assert.AreEqual(0,typeof(OutsideExplorationSession).GetField("trialContactNextFrame",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s));
                    for(int n=1;n<at;n++)s.TickTraversal(0);s.TickTraversal(1);Assert.AreEqual(h+at,s.Core.Frame);Assert.AreEqual(damage?80:90,s.Player.CurrentHp);Assert.AreEqual(damage?2:1,Hits412(s.Player));Assert.IsFalse(s.Player.IsInvincible);
                }
                var contact=s.CaptureRuntime(null).TrialContact;Assert.AreEqual(h+at+60,contact.NextFrame);Assert.AreEqual(0,contact.SecondNextFrame);
            }
        }
        [TestCase(25,5,true)][TestCase(15,0,false)]
        public void 探索被弾無敵412の実Session同frame攻撃接触は二打確定後の生死を通知する(int hp,int final,bool alive)
        {
            using(var s=Contact266(-58800))using(var lease=s.AttachPresentation()){
                s.Player.SetHp(hp);int hpEvents=0,deathEvents=0;s.Player.OnHpChanged+=(value,max)=>{hpEvents++;Assert.AreEqual(final,value);Assert.AreEqual(alive?600:0,s.Player.InvincibleDurationMs);if(alive)Assert.AreEqual(1800,OutsideUnits412(s.Player));};s.Player.OnDeath+=()=>{deathEvents++;Assert.AreEqual(0,s.Player.InvincibleDurationMs);Assert.IsFalse(s.Player.IsInvincible);};
                s.SetTrialEnemyAttack(true,true,true);for(int n=0;n<59;n++)s.TickTraversal(0);Assert.AreEqual(0,Hits412(s.Player));s.TickTraversal(1);Assert.AreEqual(60,s.Core.Frame);Assert.AreEqual(2,Hits412(s.Player));Assert.AreEqual(final,s.Player.CurrentHp);Assert.AreEqual(1,hpEvents);Assert.AreEqual(alive?0:1,deathEvents);
            }
        }
        [Test] public void 探索被弾無敵412のH翌frameアイテム失敗は実書込一回で全状態を保ち再操作だけ成功する()
        {
            using(var s=Contact266(-58800))using(var cold=new OutsideExplorationSession())using(var normal=new OutsideExplorationSession()){
                var item=OutsideRecoveryItemDefinition.Provisional;var store=new Style231Store{Fail=true,Value=new ClearReturnProfile{OutsideInventory=new OutsideInventoryData{Items=new[]{new OutsideItemCount{Id=item.Id,Count=2}}}}};var save=new ClearReturnSession(store);var before=PortableCheckpointJson.Serialize(store.Value);long h;
                using(var lease=s.AttachPresentation()){
                    s.SetTrialEnemyAttack(true,true,true);for(int n=0;n<60;n++)s.TickTraversal(0);h=s.Core.Frame;Assert.AreEqual(90,s.Player.CurrentHp);Assert.IsFalse(s.Player.IsStaggered);s.TickTraversal(0);Assert.AreEqual(h+1,s.Core.Frame);Assert.AreEqual(1750,OutsideUnits412(s.Player));Assert.AreEqual(584,s.Player.InvincibleDurationMs);int writes=store.Writes;long revision=store.Value.Revision;bool pending=save.HasPendingSave;
                    Assert.IsFalse(s.TryUseRecoveryItem(save,item,null,out _));Assert.AreEqual(writes+1,store.Writes);Assert.AreEqual(90,s.Player.CurrentHp);Assert.AreEqual(2,save.OutsideInventorySnapshot.Items.Single(v=>v.Id==item.Id).Count);Assert.AreEqual(0,s.ItemCooldownRemaining(item.Id));Assert.AreEqual(1750,OutsideUnits412(s.Player));Assert.AreEqual(revision,store.Value.Revision);Assert.AreEqual(pending,save.HasPendingSave);CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(store.Value));
                    store.Fail=false;Assert.IsTrue(s.TryUseRecoveryItem(save,item,null,out var error),error);Assert.AreEqual(writes+2,store.Writes);Assert.AreEqual(100,s.Player.CurrentHp);Assert.AreEqual(1,save.OutsideInventorySnapshot.Items.Single(v=>v.Id==item.Id).Count);Assert.AreEqual(item.CooldownFrames,s.ItemCooldownRemaining(item.Id));Assert.AreEqual(h+1,s.Core.Frame);Assert.AreEqual(1750,OutsideUnits412(s.Player));Assert.AreEqual(revision+1,store.Value.Revision);Assert.IsFalse(save.HasPendingSave);
                }
                var profile=store.Value.Copy();var actor=profile.OutsidePlayerSave;var runtime=profile.OutsideRuntimeSave;var items=profile.OutsideItemState;Assert.AreEqual(1750,actor.HitInvincibility.RemainingUnits);items.Validate(actor,runtime);Assert.IsTrue(cold.RestoreSavedState(actor,runtime,null));cold.RestoreItemCooldowns(items,actor,runtime);Assert.AreEqual(h+1,cold.Core.Frame);Assert.AreEqual(100,cold.Player.CurrentHp);Assert.AreEqual(1750,OutsideUnits412(cold.Player));Assert.AreEqual(item.CooldownFrames,cold.ItemCooldownRemaining(item.Id));
                var tampered=actor.Copy();tampered.HitInvincibility.RemainingUnits--;Assert.Throws<ArgumentException>(()=>items.Validate(tampered,runtime));Assert.Throws<ArgumentException>(()=>cold.RestoreItemCooldowns(items,tampered,runtime));Assert.AreEqual(1750,OutsideUnits412(cold.Player));Assert.AreEqual(item.CooldownFrames,cold.ItemCooldownRemaining(item.Id));
                normal.ClassifyStartupRestore(true);normal.RestoreForPresentation(actor,runtime,null,itemState:items);Assert.IsFalse(normal.Player.IsInvincible);Assert.IsNull(OutsidePlayerSaveData.Capture(normal.Player).HitInvincibility);Assert.AreEqual(item.CooldownFrames,normal.ItemCooldownRemaining(item.Id));
            }
        }
        [Test] public void 探索被弾無敵412の毒は別の実タイマーを刻み保護を貫通し更新しない()
        {
            using(var s=Contact266(-58800))using(var lease=s.AttachPresentation()){
                s.SetTrialEnemyAttack(true,true,true);for(int n=0;n<60;n++)s.TickTraversal(0);Assert.AreEqual(90,s.Player.CurrentHp);s.Player.ApplyPoison("poison412",new StatusEffect(StatusEffectType.Poison,1000,3),1);
                for(int n=1;n<=3;n++){s.TickTraversal(0);Assert.AreEqual(90-3*n,s.Player.CurrentHp);Assert.AreEqual(1800-50*n,OutsideUnits412(s.Player));}Hit229(s.Player,"TakeFallDamage",7);Assert.AreEqual(74,s.Player.CurrentHp);Assert.AreEqual(1650,OutsideUnits412(s.Player));
            }
        }
        [TestCase(1)][TestCase(2)][TestCase(3)]
        public void 探索被弾無敵412は新定義だけで発生し旧V1V2の厳密保存を読み替えない(int version)
        {
            using(var s=Contact266(-58800))using(var cold=new OutsideExplorationSession()){
                using(var lease=s.AttachPresentation()){Assert.IsTrue(s.SetTrialEnemyAttack(true,version>=2,version==3));for(int n=0;n<60;n++)s.TickTraversal(0);Assert.AreEqual(90,s.Player.CurrentHp);Assert.AreEqual(version==3,s.Player.IsInvincible);}
                var rt=s.CaptureRuntime(null);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=rt.Id;Assert.AreEqual("trial-shield-enemy-v"+version,rt.TrialEnemyAttack.DefinitionId);Assert.IsTrue(cold.RestoreSavedState(actor,rt,null));Assert.AreEqual(version==3,cold.Player.IsInvincible);Assert.AreEqual(rt.TrialEnemyAttack.DefinitionId,cold.CaptureRuntime(null).TrialEnemyAttack.DefinitionId);
            }
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)]
        public void 探索被弾無敵412はガード全吸収破壊オーラと耐性無効で付与しない(int mode)
        {
            var p=new PlayerCharacter(100);if(mode==0)p.Guard.Set(true,false);if(mode==1)p.SetBarrier(10);if(mode==2)p.SetAura(10);if(mode==3)p.SetElementResistances(new ElementResistances(fire:100));HpFrame412(p,()=>Assert.IsFalse((bool)Hit229(p,"TryTakeOutsideHit",10,ElementType.Fire,10,600)));Assert.AreEqual(100,p.CurrentHp);Assert.IsFalse(p.IsInvincible);Assert.AreEqual(0,p.AccumulatedDamage);
        }

        [Test] public void 探索被弾無敵412はHPframe外の新攻撃入口を通知前に拒否する()
        {var p=new PlayerCharacter(100);int notified=0;p.OnHpChanged+=(_,__)=>notified++;var error=Assert.Throws<System.Reflection.TargetInvocationException>(()=>Hit229(p,"TryTakeOutsideHit",10,ElementType.None,10,600));Assert.IsInstanceOf<InvalidOperationException>(error.InnerException);Assert.AreEqual(100,p.CurrentHp);Assert.AreEqual(0,notified);Assert.IsFalse(p.IsInvincible);}
        [Test] public void 探索被弾無敵412の毒は下限一を保ち落下致死では通知前に所有を消去する()
        {
            using(var s=Contact266(-58800))using(var lease=s.AttachPresentation()){
                s.SetTrialEnemyAttack(true,true,true);for(int n=0;n<60;n++)s.TickTraversal(0);s.Player.ApplyPoison("lethal412",new StatusEffect(StatusEffectType.Poison,1000,100),1);s.TickTraversal(0);Assert.AreEqual(1,s.Player.CurrentHp,"毒は既存のHP1下限を維持");Assert.AreEqual(1750,OutsideUnits412(s.Player));int died=0;s.Player.OnHpChanged+=(hp,max)=>{Assert.AreEqual(0,hp);Assert.AreEqual(0,s.Player.InvincibleDurationMs);};s.Player.OnDeath+=()=>{died++;Assert.IsFalse(s.Player.IsInvincible);};HpFrame412(s.Player,()=>Hit229(s.Player,"TakeFallDamage",100));Assert.AreEqual(1,died);Assert.AreEqual(0,s.Player.CurrentHp);
            }
        }
        [Test] public void 探索被弾無敵412を全回復計画へ混入すると検証で拒否する()
        {
            using(var s=new OutsideExplorationSession()){
                s.TryInitializePlayer(()=>new PlayerCharacter(100));s.RecoverOutside(null);var runtime=s.CaptureRuntime(null);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;var plan=new OutsideRecoveryData{PointId=null,SourcePlayerKey=new string('A',64),SourceRuntimeKey=new string('B',64),Player=actor,Runtime=runtime};Assert.DoesNotThrow(()=>plan.Validate());actor.HitInvincibility=new OutsideHitInvincibilityData{RemainingUnits=1};Assert.Throws<ArgumentException>(()=>plan.Validate());
            }
        }
        private static void Knockback411Ticks(OutsideExplorationSession s,int frames,float input=0)
        { for(int n=0;n<frames;n++)s.TickTraversal(input); }
        [TestCase(21,1,-1)][TestCase(23,-1,1)]
        public void 試用敵v2押戻しは非ブレイクで動かず確定後の六フレームだけ打撃元から離れる(int x,int facing,int away)
        {
            using(var s=AnnexSword346(x:x,facing:facing,stagger:18))using(var lease=s.AttachPresentation()){
                long start=s.Core.Position;Assert.IsTrue(s.SetTrialEnemyAttack(true,true));
                Knockback411Ticks(s,60);Assert.AreEqual(90,s.Player.CurrentHp);Assert.AreEqual(start,s.Core.Position);Assert.AreEqual(0,s.KnockbackFramesRemaining);
                Knockback411Ticks(s,90);Assert.AreEqual(80,s.Player.CurrentHp);Assert.AreEqual(start,s.Core.Position);Assert.AreEqual(0,s.KnockbackFramesRemaining);
                Knockback411Ticks(s,90);Assert.AreEqual(70,s.Player.CurrentHp);Assert.IsTrue(s.Player.IsStaggered);Assert.AreEqual(start,s.Core.Position);Assert.AreEqual(6,s.KnockbackFramesRemaining);
                for(int n=1;n<=6;n++){s.TickTraversal(-away);Assert.AreEqual(start+away*3000*n,s.Core.Position);Assert.AreEqual(6-n,s.KnockbackFramesRemaining);Assert.AreEqual(facing,s.Core.Facing);}
                s.TickTraversal(0);Assert.AreEqual(start+away*18000,s.Core.Position);
            }
        }
        [TestCase(1,0)][TestCase(-1,0)][TestCase(1,1)][TestCase(1,-1)][TestCase(-1,1)][TestCase(-1,-1)]
        public void 外界のけぞり復帰は待機先頭に戻り次の受付と向き直り反撃は維持する(int facing,int input)
        {
            using(var s=AnnexSword346(x:facing==1?21:23,facing:facing,stagger:18))using(var lease=s.AttachPresentation()){
                s.EnableTrialNormalKick();Assert.IsTrue(s.SetTrialEnemyAttack(true,true));Knockback411Ticks(s,240);
                Assert.AreEqual(70,s.Player.CurrentHp);Assert.AreEqual(18,s.Player.StaggerRemainingFrames);long frame=s.Core.Frame,x=s.Core.Position;
                for(int n=1;n<=17;n++){s.TickTraversal(input);Assert.AreEqual(18-n,s.Player.StaggerRemainingFrames);Assert.AreEqual(facing,s.Core.Facing);Assert.IsFalse(s.CanPerformAttack);Assert.IsTrue(s.IsMovementLockedForNextFrame);}
                Assert.AreEqual(x+(facing==1?-1:1)*18000,s.Core.Position);long pushed=s.Core.Position;
                s.TickTraversal(input);Assert.AreEqual(frame+18,s.Core.Frame);Assert.IsFalse(s.Player.IsStaggered);Assert.AreEqual(pushed,s.Core.Position);Assert.AreEqual(facing,s.Core.Facing);Assert.IsFalse(s.Core.IsMoving);Assert.IsFalse(s.IsMovementLockedForNextFrame);Assert.IsFalse(s.CanPerformAttack,"解除tick自体の既存受付抑止を維持");Assert.AreEqual(0,s.Core.IdleFrame,"表示がのけぞりから待機へ戻る境界");
                s.TickTraversal(input);Assert.AreEqual(frame+19,s.Core.Frame);Assert.AreEqual(input==0?facing:input,s.Core.Facing);Assert.AreEqual(input!=0,s.Core.IsMoving);Assert.AreEqual(input==0?1:0,s.Core.IdleFrame);Assert.IsTrue(s.CanPerformAttack);Assert.AreEqual(70,s.Player.CurrentHp);
                Assert.IsTrue(s.ProcessCardUseInput(false,false,true,0,s.Core.Frame,out _));Assert.AreEqual(input==0?facing:input,s.NormalKick.AttackFacing);Assert.AreEqual(AttackReservationKind.None,s.PendingAttack);
            }
        }
        [TestCase(false)][TestCase(true)]
        public void 試用敵v2押戻しは左右の壁を通常コリジョンで越えない(bool left)
        {
            long wall=left?1230000:1440000,start=left?1263000:1404000;
            using(var s=AnnexSword346(x:left?21:23,wallX:wall,stagger:18))using(var lease=s.AttachPresentation()){
                BombPosition289(s,start,left?1:-1);Assert.IsTrue(s.SetTrialEnemyAttack(true,true));Knockback411Ticks(s,246);
                Assert.AreEqual(70,s.Player.CurrentHp);Assert.AreEqual(left?wall+31200:wall-31200,s.Core.Position);Assert.AreEqual(0,s.KnockbackFramesRemaining);
            }
        }
        [TestCase(false)][TestCase(true)]
        public void 試用敵v2押戻しは旧攻撃と完全防御を変更しない(bool barrier)
        {
            using(var s=AnnexSword346(x:21,stagger:18))using(var lease=s.AttachPresentation()){
                long start=s.Core.Position;if(barrier)s.Player.SetBarrier(100);Assert.IsTrue(s.SetTrialEnemyAttack(true,barrier));Knockback411Ticks(s,246);
                Assert.AreEqual(start,s.Core.Position);Assert.AreEqual(0,s.KnockbackFramesRemaining);Assert.IsFalse(s.Player.IsStaggered);Assert.AreEqual(barrier?100:70,s.Player.CurrentHp);
            }
        }
        [TestCase(0)][TestCase(2)][TestCase(5)]
        public void 試用敵v2押戻し途中の保存復元は残り移動だけを再開する(int elapsed)
        {
            using(var s=AnnexSword346(x:21,stagger:18))using(var cold=new OutsideExplorationSession()){
                using(var lease=s.AttachPresentation()){s.SetTrialEnemyAttack(true,true);Knockback411Ticks(s,240+elapsed);}
                var defs=Kick214Definitions(s);var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                Assert.AreEqual(6-elapsed,runtime.Knockback.FramesRemaining);var copy=runtime.Copy();Assert.AreNotSame(runtime.Knockback,copy.Knockback);Assert.IsNull(runtime.ForRun(Guid.NewGuid().ToString("N")).Knockback);
                var bytes=PortableCheckpointJson.Serialize(runtime);
                Assert.IsTrue(cold.RestoreSavedState(actor,PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(bytes),OutsideTrialRoute.DoorAnnexPoint,defs,s.Core.TraversalProfile));Assert.IsFalse(cold.RestoreSavedState(actor,runtime,OutsideTrialRoute.DoorAnnexPoint,defs,s.Core.TraversalProfile));
                using(var a=s.AttachPresentation())using(var b=cold.AttachPresentation())for(int n=0;n<12;n++){s.TickTraversal(0);cold.TickTraversal(0);Assert.AreEqual(s.Core.Position,cold.Core.Position);Assert.AreEqual(s.KnockbackFramesRemaining,cold.KnockbackFramesRemaining);Assert.AreEqual(s.Player.CurrentHp,cold.Player.CurrentHp);}
                Assert.AreEqual(bytes,PortableCheckpointJson.Serialize(runtime));
            }
        }
        [Test] public void 試用敵v2押戻しはHP通知時点で確定し非表示中は進まない()
        {
            using(var s=AnnexSword346(x:21,stagger:18)){
                int observed=-1;var defs=Kick214Definitions(s);s.Player.OnHpChanged+=(hp,max)=>{if(hp==70){observed=s.KnockbackFramesRemaining;}};
                using(var lease=s.AttachPresentation()){s.SetTrialEnemyAttack(true,true);Knockback411Ticks(s,240);}Assert.AreEqual(6,observed);long x=s.Core.Position,frame=s.Core.Frame;Assert.Throws<InvalidOperationException>(()=>s.TickTraversal(1));Assert.AreEqual(frame,s.Core.Frame);Assert.AreEqual(x,s.Core.Position);Assert.AreEqual(6,s.KnockbackFramesRemaining);
            }
        }
        [TestCase(0,3000,6)][TestCase(1,0,6)][TestCase(1,60001,6)][TestCase(1,3001,6)][TestCase(1,3000,7)][TestCase(1,3000,0)][TestCase(-1,3000,61)]
        public void 試用敵v2押戻しの不正な保存値は拒否する(int direction,long units,int frames)
        {Assert.Throws<ArgumentException>(()=>new OutsideKnockbackStateData{Direction=direction,UnitsPerFrame=units,FramesRemaining=frames}.Validate());}
        [Test] public void 試用敵v2押戻しのない旧保存は余分なフィールドを持たない()
        {
            using(var s=AnnexSword346()){var runtime=s.CaptureRuntime(Kick214Definitions(s));Assert.IsNull(runtime.Knockback);var bytes=PortableCheckpointJson.Serialize(runtime);StringAssert.DoesNotContain("Knockback",System.Text.Encoding.UTF8.GetString(bytes));Assert.IsNull(PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(bytes).Knockback);}
        }

        [Test] public void 試用敵v2押戻しは停止した攻撃を発生させず状態解除で止まる()
        {
            using(var s=AnnexSword346(x:21,stagger:18))using(var lease=s.AttachPresentation()){
                s.SetTrialEnemyAttack(true,true);Knockback411Ticks(s,150);s.SetTrialEnemyAttack(false);Knockback411Ticks(s,90);Assert.AreEqual(80,s.Player.CurrentHp);Assert.AreEqual(0,s.KnockbackFramesRemaining);
                s.SetTrialEnemyAttack(true,true);Knockback411Ticks(s,60);Assert.AreEqual(6,s.KnockbackFramesRemaining);long x=s.Core.Position;Hit229(s.Player,"ClearStagger");s.TickTraversal(0);Assert.AreEqual(x,s.Core.Position);Assert.AreEqual(0,s.KnockbackFramesRemaining);
            }
        }
        [Test] public void 試用敵v2押戻しは個体交換へ持ち越さない()
        {
            using(var s=AnnexSword346(x:21,stagger:18)){
                using(var lease=s.AttachPresentation()){s.SetTrialEnemyAttack(true,true);Knockback411Ticks(s,240);}Assert.AreEqual(6,s.KnockbackFramesRemaining);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=Guid.NewGuid().ToString("N");Assert.IsTrue(s.RestoreSavedPlayer(actor,OutsideTrialRoute.DoorAnnexPoint));Assert.AreEqual(0,s.KnockbackFramesRemaining);long x=s.Core.Position;using(var lease=s.AttachPresentation())s.TickTraversal(0);Assert.AreEqual(x,s.Core.Position);
            }
        }
        [TestCase(-1)][TestCase(1)]
        public void 試用敵v2押戻しの地形経路は既存移動の穴と空中落下に従う(int side)
        {
            var profile=OutsideTraversalProfile.ValidationPit;
            var a=new OutsideExplorationCore(OutsideMovementDefinition.ValidationLandingTerrain,profile);var b=new OutsideExplorationCore(OutsideMovementDefinition.ValidationLandingTerrain,profile);
            var state=a.CaptureState();state.Position=side==1?222000:258000;state.Facing=side;
            var restore=typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);restore.Invoke(a,new object[]{state});restore.Invoke(b,new object[]{state});
            var tick=typeof(OutsideExplorationCore).GetMethod("TickKnockbackFrame",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            for(int n=0;n<4;n++){tick.Invoke(a,new object[]{side*6000L,false,false});b.TickFrame(side);var x=a.CaptureState();var y=b.CaptureState();Assert.AreEqual(y.Position,x.Position);Assert.AreEqual(y.Height,x.Height);Assert.AreEqual(y.Velocity,x.Velocity);Assert.AreEqual(y.SupportId,x.SupportId);}
        }
        [TestCase(0,-1)][TestCase(1800000,1)]
        public void 試用敵v2押戻しはマップ端から外へ出ない(long position,int side)
        {
            var core=new OutsideExplorationCore(OutsideMovementDefinition.ValidationLandingTerrain,OutsideTraversalProfile.ValidationDash);var state=core.CaptureState();state.Position=position==0?0:core.Definition.Width;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(core,new object[]{state});typeof(OutsideExplorationCore).GetMethod("TickKnockbackFrame",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(core,new object[]{side*3000L,false,false});Assert.AreEqual(state.Position,core.Position);
        }

        [Test] public void 試用敵v2の強靭被害は保存cold後の次撃で一度だけ怯みへ進む()
        {
            using(var s=Sword161(stagger:18)){
                var defs=Kick214Definitions(s);using(var l=s.AttachPresentation()){Assert.IsTrue(s.SetTrialEnemyAttack(true,true));for(int i=0;i<150;i++)s.TickTraversal(0);}Assert.AreEqual(80,s.Player.CurrentHp);Assert.AreEqual(20,s.Player.AccumulatedDamage);var rt=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=rt.Id;Assert.AreEqual("trial-shield-enemy-v2",rt.TrialEnemyAttack.DefinitionId);
                using(var q=new OutsideExplorationSession()){q.RestoreSavedState(actor,rt,null,defs);using(var a=s.AttachPresentation())using(var b=q.AttachPresentation()){for(int i=0;i<90;i++){s.TickTraversal(0);q.TickTraversal(0);}Assert.AreEqual(70,q.Player.CurrentHp);Assert.AreEqual(0,q.Player.AccumulatedDamage);Assert.IsTrue(q.Player.IsStaggered);Assert.AreEqual(s.Player.StaggerRemainingFrames,q.Player.StaggerRemainingFrames);}}
            }
        }


        [TestCase(0,true)] [TestCase(60000,true)] [TestCase(180000,false)]
        public void 任意試用敵の連続攻撃は地上と低空でバリアを削り破壊後にHPへ通す(long height,bool hit)
        {
            using(var s=Sword161())using(var lease=s.AttachPresentation()){
                var state=s.Core.CaptureState();state.Height=height;state.SupportId=height==0?"floor":null;state.Velocity=0;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{state});
                s.Player.SetBarrier(15);Assert.IsTrue(s.SetTrialEnemyAttack(true));long first=s.Core.Frame+OutsideExplorationSession.TrialEnemyInitialDelay;
                // 空中の射程境界を明示し、最初の着弾だけ高度を維持する。
                for(int i=0;i<60;i++){s.Core.TickFrame(0);var q=s.Core.CaptureState();q.Height=height;q.SupportId=height==0?"floor":null;q.Velocity=0;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{q});s.AdvancePlayerFrame();}
                Assert.AreEqual(first,s.Core.Frame);Assert.AreEqual(hit?5:15,s.Player.BarrierHp);Assert.AreEqual(100,s.Player.CurrentHp);
                if(!hit)return;
                for(int i=0;i<90;i++)s.TickTraversal(0);Assert.AreEqual(0,s.Player.BarrierHp);Assert.AreEqual(100,s.Player.CurrentHp);
                for(int i=0;i<90;i++)s.TickTraversal(0);Assert.AreEqual(90,s.Player.CurrentHp);
            }
        }
        [Test] public void 試用敵の本体被弾後も未保存の強靭状態を作らず厳密復元後の連続被弾が一致する()
        {
            using(var s=Sword161()){
                var defs=Kick214Definitions(s);using(var l=s.AttachPresentation()){s.Player.SetBarrier(15);Assert.IsTrue(s.SetTrialEnemyAttack(true));for(int i=0;i<240;i++)s.TickTraversal(0);}
                Assert.AreEqual(90,s.Player.CurrentHp);Assert.AreEqual(0,s.Player.BarrierHp);Assert.AreEqual(0,s.Player.AccumulatedDamage);Assert.AreEqual(0,s.Player.PoiseRecoveryRemainingFrames);Assert.IsFalse(s.Player.IsStaggered);Assert.IsFalse(s.Player.IsInvincible);
                var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                using(var cold=new OutsideExplorationSession()){
                    cold.RestoreSavedState(PortableCheckpointJson.Deserialize<OutsidePlayerSaveData>(PortableCheckpointJson.Serialize(actor)),PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(PortableCheckpointJson.Serialize(runtime)),null,defs);
                    Assert.AreEqual(90,cold.Player.CurrentHp);Assert.AreEqual(0,cold.Player.AccumulatedDamage);Assert.AreEqual(0,cold.Player.PoiseRecoveryRemainingFrames);Assert.IsFalse(cold.Player.IsStaggered);Assert.IsFalse(cold.Player.IsInvincible);
                    using(var a=s.AttachPresentation())using(var b=cold.AttachPresentation()){for(int i=0;i<90;i++){s.TickTraversal(0);cold.TickTraversal(0);}Assert.AreEqual(80,s.Player.CurrentHp);Assert.AreEqual(80,cold.Player.CurrentHp);Assert.AreEqual(0,cold.Player.AccumulatedDamage);Assert.IsFalse(cold.Player.IsStaggered);Assert.IsFalse(cold.Player.IsInvincible);}
                }
            }
        }
        [Test] public void 試用敵は任意OFFで旧標的動作を維持し敵撃破後に攻撃しない()
        {
            using(var s=Sword161())using(var lease=s.AttachPresentation()){
                for(int i=0;i<240;i++)s.TickTraversal(0);Assert.AreEqual(100,s.Player.CurrentHp);Assert.IsTrue(s.SetTrialEnemyAttack(true));s.TrialTarget.TakeDamage(120,ElementType.None);s.TickTraversal(0);Assert.IsFalse(lease.TrialEnemyAttackEnabled);for(int i=0;i<200;i++)s.TickTraversal(0);Assert.AreEqual(100,s.Player.CurrentHp);
            }
        }
        [Test] public void 試用敵の着弾予定とバリアを厳密保存し復元後に二重発動せず帰還と通常continueで解除する()
        {
            using(var s=Sword161()){
                var defs=Kick214Definitions(s);using(var lease=s.AttachPresentation()){s.Player.SetBarrier(15);Assert.IsTrue(s.SetTrialEnemyAttack(true));for(int i=0;i<30;i++)s.TickTraversal(0);}
                var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;var copy=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(PortableCheckpointJson.Serialize(runtime));Assert.AreEqual(runtime.Key(),copy.Key());
                using(var cold=new OutsideExplorationSession()){Assert.IsTrue(cold.RestoreSavedState(actor,copy,null,defs));using(var a=s.AttachPresentation())using(var b=cold.AttachPresentation()){for(int i=0;i<30;i++){s.TickTraversal(0);cold.TickTraversal(0);}Assert.AreEqual(5,s.Player.BarrierHp);Assert.AreEqual(5,cold.Player.BarrierHp);Assert.AreEqual(100,cold.Player.CurrentHp);}}
                var returned=runtime.ForRun(Guid.NewGuid().ToString("N"));Assert.IsNull(returned.TrialEnemyAttack);Assert.NotNull(runtime.TrialEnemyAttack);
                using(var normal=new OutsideExplorationSession()){normal.ClassifyStartupRestore(true);normal.RestoreForPresentation(actor,runtime,null,defs);using(var l=normal.AttachPresentation()){Assert.IsFalse(l.TrialEnemyAttackEnabled);Assert.AreEqual(0,normal.Player.BarrierHp);}}
            }
        }
        [Test] public void 不正な試用敵攻撃は旧個体を置換せず旧OFF保存には新欄を出力しない()
        {
            using(var s=Sword161()){
                var defs=Kick214Definitions(s);var old=s.Player;var data=s.CaptureRuntime(defs);Assert.IsFalse(System.Text.Encoding.UTF8.GetString(PortableCheckpointJson.Serialize(data)).Contains("TrialEnemyAttack"));var actor=OutsidePlayerSaveData.Capture(old);actor.Id=data.Id;data.TrialEnemyAttack=new OutsideTrialEnemyAttackData{DefinitionId="unknown",NextFrame=data.Core.Frame+1};Assert.Throws<ArgumentException>(()=>s.RestoreSavedState(actor,data,null,defs));Assert.AreSame(old,s.Player);data.TrialEnemyAttack.DefinitionId="trial-shield-enemy-v1";data.TrialEnemyAttack.NextFrame=data.Core.Frame;Assert.Throws<ArgumentException>(()=>data.Validate());data.TrialEnemyAttack.NextFrame=data.Core.Frame+91;Assert.Throws<ArgumentException>(()=>data.Validate());
            }
        }

        private static OutsideExplorationSession Shield227()
        {
            var s=Heal158();for(int n=0;n<100&&!s.Cards.Hand.Any(c=>c.Id=="shield");n++)s.Cards.Reload();Assert.IsTrue(s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="shield")));return s;
        }
        [TestCase(false)] [TestCase(true)] public void 試用外界シールドは地上空中で一度だけ消費し既存防御で耐久以上も本体へ通さない(bool air)
        {
            using(var s=Shield227())using(var l=s.AttachPresentation()){
                if(air)s.TickTraversal(0,true,true);var c=s.Cards.SelectedCard;long rev=s.Cards.HandRevision;long gauge=s.Core.CardGauge.CurrentUnits;
                Assert.IsTrue(s.TryUseSelectedCard(c,rev,out _));Assert.AreEqual(15,s.Player.BarrierHp);Assert.AreEqual(rev+1,s.Cards.HandRevision);Assert.AreEqual(gauge-c.GetFinalCost()*60,s.Core.CardGauge.CurrentUnits);Assert.IsFalse(s.TryUseSelectedCard(c,rev,out _));
                s.Player.TakeDamage(10,affectsPoise:false);Assert.AreEqual(100,s.Player.CurrentHp);Assert.AreEqual(5,s.Player.BarrierHp);s.Player.TakeDamage(50,affectsPoise:false);Assert.AreEqual(100,s.Player.CurrentHp);Assert.AreEqual(0,s.Player.BarrierHp);
            }
        }
        [Test] public void 試用バリアは残量をcold復元し帰還のForRunでは解除して元保存を変更しない()
        {
            using(var s=Shield227()){
                var defs=Kick214Definitions(s);using(var l=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));s.Player.TakeDamage(4,affectsPoise:false);}
                var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;Assert.AreEqual(11,runtime.TrialBarrierHp);
                var round=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(PortableCheckpointJson.Serialize(runtime));Assert.AreEqual(runtime.Key(),round.Key());using(var cold=new OutsideExplorationSession()){Assert.IsTrue(cold.RestoreSavedState(actor,round,null,defs));Assert.AreEqual(11,cold.Player.BarrierHp);Assert.IsFalse(cold.RestoreSavedState(actor,round,null,defs));}
                var returned=runtime.ForRun(Guid.NewGuid().ToString("N"));Assert.AreEqual(0,returned.TrialBarrierHp);Assert.AreEqual(11,runtime.TrialBarrierHp);Assert.AreEqual(0,actor.Restore().BarrierHp);
                round.TrialBarrierHp=16;Assert.Throws<ArgumentException>(()=>round.Validate());round.TrialBarrierHp=-1;Assert.Throws<ArgumentException>(()=>round.Validate());
            }
        }
        [Test] public void 旧Runtimeのバリア0は新欄を出力せず未反映フレームの保存は拒否する()
        {
            using(var s=Shield227()){
                var defs=Kick214Definitions(s);Assert.IsFalse(System.Text.Encoding.UTF8.GetString(PortableCheckpointJson.Serialize(s.CaptureRuntime(defs))).Contains("TrialBarrierHp"));s.Player.SetBarrier(15);
                typeof(PlayerCharacter).GetMethod("BeginHpFrame",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Player,null);Assert.Throws<ArgumentException>(()=>s.CaptureRuntime(defs));
            }
        }

        [Test] public void 試用バリアの通常continueは既存の回復地点契約で解除し厳密保存を変更しない()
        {
            using(var s=Shield227()){
                var defs=Kick214Definitions(s);s.Player.SetBarrier(15);var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                using(var cold=new OutsideExplorationSession()){cold.ClassifyStartupRestore(true);Assert.IsTrue(cold.RestoreForPresentation(actor,runtime,null,defs));Assert.AreEqual(0,cold.Player.BarrierHp);Assert.AreEqual(15,runtime.TrialBarrierHp);Assert.IsFalse(cold.RestoreForPresentation(actor,runtime,null,defs));}
            }
        }
        [Test] public void 試用バリアの再付与は加算せず時間停止と風剥離は既存防御に従う()
        {
            using(var s=Shield227()){
                using(var l=s.AttachPresentation()){s.Player.SetBarrier(4);Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));Assert.AreEqual(15,s.Player.BarrierHp);}
                for(int i=0;i<20;i++)s.Core.TickFrame(0);Assert.AreEqual(15,s.Player.BarrierHp);
                s.Player.TakeDamage(1,affectsPoise:false,attackProperties:AttackProperty.Wind);Assert.AreEqual(0,s.Player.BarrierHp);Assert.AreEqual(100,s.Player.CurrentHp);
            }
        }

        private static CheckpointDefinitions Kick214Definitions(OutsideExplorationSession s)
        {var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s.Cards);return DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),deck).Definitions;}
        private static void Kick214Tick(OutsideExplorationSession s,float horizontal=0){s.TickTraversal(horizontal);s.ProcessCardUseInput(false,false,false,0,0,out _);}
        [TestCase(false)][TestCase(true)] public void 地上蹴り終了はIdleだけ再開始し冷起動後も位置時計と命中を再適用しない(bool cold)
        {
            using(var model=Sword161()){
                model.EnableTrialNormalKick();var definitions=Kick214Definitions(model);long frame,position;OutsideRuntimeSaveData runtime;OutsidePlayerSaveData actor;
                using(var lease=model.AttachPresentation()){for(int n=0;n<25;n++)Kick214Tick(model);Assert.Greater(model.Core.IdleFrame,0);model.TickTraversal(0);frame=model.Core.Frame;position=model.Core.Position;Assert.IsTrue(model.ProcessCardUseInput(false,false,true,0,frame+1,out _));for(int n=0;n<21;n++)Kick214Tick(model);Assert.AreEqual(frame+21,model.Core.Frame);Assert.AreEqual(position,model.Core.Position);Assert.AreEqual(0,model.Core.IdleFrame);}
                runtime=model.CaptureRuntime(definitions);actor=OutsidePlayerSaveData.Capture(model.Player);actor.Id=runtime.Id;
                if(cold){using(var restored=new OutsideExplorationSession()){restored.RestoreSavedState(actor,runtime,null,definitions);Assert.AreEqual(0,restored.Core.IdleFrame);using(var l=restored.AttachPresentation()){int hp=restored.TrialTarget.CurrentHp;Kick214Tick(restored);Assert.AreEqual(1,restored.Core.IdleFrame);Assert.AreEqual(hp,restored.TrialTarget.CurrentHp);Assert.AreEqual(frame+22,restored.Core.Frame);Assert.AreEqual(position,restored.Core.Position);}}}
                else using(var l=model.AttachPresentation()){Kick214Tick(model);Assert.AreEqual(1,model.Core.IdleFrame);}
            }
        }
        [TestCase(0)] [TestCase(5)] [TestCase(6)] [TestCase(7)] [TestCase(9)] [TestCase(20)] [TestCase(21)] [TestCase(25)] [TestCase(38)]
        public void 試用蹴りは前隙と命中済みと後隙と継続猶予を同じ論理位置から復元する(int age)
        {
            using(var s=Sword161(175)){
                s.EnableTrialNormalKick();var defs=Kick214Definitions(s);using(var l=s.AttachPresentation()){Assert.IsTrue(s.ProcessCardUseInput(false,false,true,0,1,out _));for(int n=0;n<age;n++)Kick214Tick(s);}
                var runtime=s.CaptureRuntime(defs);Assert.NotNull(runtime.NormalKick);Assert.AreEqual(age<21,runtime.NormalKick.Active);Assert.AreEqual(age>=6&&age<21?2:0,runtime.NormalKick.HitTargets.Length);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                var round=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(PortableCheckpointJson.Serialize(runtime));Assert.AreEqual(runtime.Key(),round.Key());using(var cold=new OutsideExplorationSession()){
                    Assert.IsTrue(cold.RestoreSavedState(actor,round,null,defs));Assert.IsFalse(cold.RestoreSavedState(actor,round,null,defs));Assert.AreEqual(AttackReservationKind.None,cold.PendingAttack);
                    using(var a=s.AttachPresentation())using(var b=cold.AttachPresentation())for(int n=0;n<45;n++){Kick214Tick(s);Kick214Tick(cold);Assert.AreEqual(s.Core.Frame,cold.Core.Frame);Assert.AreEqual(s.Core.Position,cold.Core.Position);Assert.AreEqual(s.Core.Height,cold.Core.Height);Assert.AreEqual(s.TrialTarget.CurrentHp,cold.TrialTarget.CurrentHp);Assert.AreEqual(s.SecondTrialTarget.CurrentHp,cold.SecondTrialTarget.CurrentHp);Assert.AreEqual(s.NormalKick.IsActive,cold.NormalKick.IsActive);Assert.AreEqual(s.NormalKick.NextGroundStage,cold.NormalKick.NextGroundStage);}
                    Assert.AreEqual(110,cold.TrialTarget.CurrentHp);Assert.AreEqual(110,cold.SecondTrialTarget.CurrentHp);
                }
            }
        }
        [Test] public void 一体だけ命中済みの保存は対象IDを分離して復元し再命中しない()
        {
            using(var s=Sword161(182)){
                s.EnableTrialNormalKick();var defs=Kick214Definitions(s);using(var l=s.AttachPresentation()){s.ProcessCardUseInput(false,false,true,0,1,out _);for(int n=0;n<6;n++)Kick214Tick(s);}
                var runtime=s.CaptureRuntime(defs);CollectionAssert.AreEqual(new[]{1},runtime.NormalKick.HitTargets);var player=OutsidePlayerSaveData.Capture(s.Player);player.Id=runtime.Id;using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(player,runtime,null,defs);using(var l=cold.AttachPresentation())for(int n=0;n<10;n++)Kick214Tick(cold);Assert.AreEqual(120,cold.TrialTarget.CurrentHp);Assert.AreEqual(110,cold.SecondTrialTarget.CurrentHp);}
                var copy=runtime.Copy();copy.NormalKick.HitTargets[0]=0;CollectionAssert.AreEqual(new[]{1},runtime.NormalKick.HitTargets);
            }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)]
        public void 不正な蹴り保存は既存Sessionを一部変更せず拒否する(int fault)
        {
            using(var s=Sword161(175)){
                s.EnableTrialNormalKick();var defs=Kick214Definitions(s);using(var l=s.AttachPresentation()){s.ProcessCardUseInput(false,false,true,0,1,out _);for(int n=0;n<6;n++)Kick214Tick(s);}var runtime=s.CaptureRuntime(defs);var player=OutsidePlayerSaveData.Capture(s.Player);player.Id=runtime.Id;var state=runtime.NormalKick;long frame=s.Core.Frame;var actor=s.Player;var sequence=s.NormalKick;
                switch(fault){case 0:state.DefinitionKey=new string('a',64);break;case 1:state.Kind=(OutsideKickKind)99;break;case 2:state.EndsAt++;break;case 3:state.HitTargets=new[]{0,0};break;case 4:state.HitTargets=new[]{2};break;case 5:state.StartedAt=frame;state.EndsAt=frame+21;break;case 6:state.AttackFacing=-s.Core.Facing;break;case 7:runtime.SecondTrialTarget=null;break;}
                Assert.Throws<ArgumentException>(()=>s.RestoreSavedState(player,runtime,null,defs));Assert.AreSame(actor,s.Player);Assert.AreSame(sequence,s.NormalKick);Assert.AreEqual(frame,s.Core.Frame);Assert.IsTrue(s.NormalKick.IsActive);Assert.AreEqual(110,s.TrialTarget.CurrentHp);
            }
        }
        [Test] public void 空中蹴り保存は向きと横移動と落下を保ち着地で中断する()
        {
            using(var s=Sword161(175)){
                s.EnableTrialNormalKick();Position188(s,175*6000,60000);var defs=Kick214Definitions(s);using(var l=s.AttachPresentation()){s.ProcessCardUseInput(false,false,true,0,1,out _, -1);for(int n=0;n<6;n++)Kick214Tick(s,-1);}
                var runtime=s.CaptureRuntime(defs);Assert.AreEqual(OutsideKickKind.AirDown,runtime.NormalKick.Kind);Assert.AreEqual(1,runtime.NormalKick.AttackFacing);Assert.AreEqual(-1,runtime.Core.Facing);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(actor,runtime,null,defs);using(var a=s.AttachPresentation())using(var b=cold.AttachPresentation())for(int n=0;n<50;n++){Kick214Tick(s,-1);Kick214Tick(cold,-1);Assert.AreEqual(s.Core.Position,cold.Core.Position);Assert.AreEqual(s.Core.Height,cold.Core.Height);Assert.AreEqual(s.Core.VerticalVelocity,cold.Core.VerticalVelocity);Assert.AreEqual(s.SecondTrialTarget.CurrentHp,cold.SecondTrialTarget.CurrentHp);}Assert.IsTrue(cold.Core.IsGrounded);Assert.IsFalse(cold.IsAttacking);}
            }
        }
        [Test] public void 蹴り継続猶予は保存後も十八frame境界で失効し入力予約は復元しない()
        {
            using(var s=Sword161(175)){
                s.EnableTrialNormalKick();var defs=Kick214Definitions(s);using(var l=s.AttachPresentation()){s.ProcessCardUseInput(false,false,true,0,1,out _);for(int n=0;n<22;n++)Kick214Tick(s);}
                var runtime=s.CaptureRuntime(defs);var player=OutsidePlayerSaveData.Capture(s.Player);player.Id=runtime.Id;using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(player,runtime,null,defs);using(var l=cold.AttachPresentation()){Assert.IsFalse(cold.ProcessCardUseInput(false,false,true,0,2,out _));Assert.IsFalse(cold.IsAttacking);for(int n=0;n<17;n++)Kick214Tick(cold);Assert.AreEqual(1,cold.NormalKick.NextGroundStage);cold.TickTraversal(0);Assert.IsTrue(cold.ProcessCardUseInput(false,false,true,0,3,out _));Assert.AreEqual(OutsideKickKind.GroundFirst,cold.NormalKick.Kind);}}
            }
        }
        [Test] public void 試用登録外の地形へ蹴り保存を混入させても旧Sessionへ採用しない()
        {
            using(var source=Sword161(175))using(var foreign=new OutsideExplorationSession()){
                source.EnableTrialNormalKick();var defs=Kick214Definitions(source);using(var l=source.AttachPresentation())source.ProcessCardUseInput(false,false,true,0,1,out _);var runtime=source.CaptureRuntime(defs);var player=OutsidePlayerSaveData.Capture(source.Player);player.Id=runtime.Id;
                // 試験だけでreadonly地形を故障注入し、通常経路では作れない外国定義を検証する。
                var core=new OutsideExplorationCore(new OutsideMovementDefinition("unregistered-kick-map",32*60000,6*60000,6*60000));typeof(OutsideExplorationSession).GetField("<Core>k__BackingField",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(foreign,core);foreign.TryInitializePlayer(()=>new PlayerCharacter(100));var actor=foreign.Player;var sequence=foreign.NormalKick;
                runtime.Core=core.CaptureState();runtime.NormalKick.StartedAt=0;runtime.NormalKick.EndsAt=21;Assert.Throws<ArgumentException>(()=>foreign.RestoreSavedState(player,runtime,null,defs));Assert.AreSame(actor,foreign.Player);Assert.AreSame(core,foreign.Core);Assert.IsFalse(sequence.IsConfigured);
                sequence.Configure(OutsideKickTrialDefinition.Timings());using(var l=foreign.AttachPresentation())sequence.TryRequest(0,true,1);Assert.Throws<ArgumentException>(()=>foreign.CaptureRuntime());
            }
        }
        [Test] public void 命中済みの途中保存が失敗しても旧bytesを保ち同じ計画の再試行で二重命中しない()
        {
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"kick214-"+Guid.NewGuid().ToString("N"));try{using(var s=Sword161(175)){
                s.EnableTrialNormalKick();var defs=Kick214Definitions(s);var old=s.CaptureRuntime(defs);var oldPlayer=OutsidePlayerSaveData.Capture(s.Player);oldPlayer.Id=old.Id;var io=new Action159Io{Fail=false};var store=new Olca.Unity.ClearReturnFileStore(dir,io);
                var baseline=new ClearReturnProfile{Revision=1,CommitId=Guid.NewGuid().ToString("N"),OutsidePlayerSave=oldPlayer,OutsideRuntimeSave=old,OutsideItemState=new OutsideItemStateData{ActorKey=oldPlayer.Key(),RuntimeKey=old.Key()}};Assert.IsTrue(store.TryWrite(0,baseline,out var error),error);var bytes=System.IO.File.ReadAllBytes(store.ActivePath);
                using(var l=s.AttachPresentation()){s.ProcessCardUseInput(false,false,true,0,1,out _);for(int n=0;n<6;n++)Kick214Tick(s);}var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                var plan=new ClearReturnProfile{Revision=2,CommitId=Guid.NewGuid().ToString("N"),OutsidePlayerSave=actor,OutsideRuntimeSave=runtime,OutsideItemState=new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=runtime.Key()}};io.Fail=true;Assert.IsFalse(store.TryWrite(1,plan,out _));CollectionAssert.AreEqual(bytes,System.IO.File.ReadAllBytes(store.ActivePath));io.Fail=false;Assert.IsTrue(store.TryWrite(1,plan,out error),error);Assert.IsTrue(store.TryWrite(1,plan,out _));var loaded=store.Read(out error);Assert.IsTrue(loaded.OutsideRuntimeSave.NormalKick.Active);
                using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(loaded.OutsidePlayerSave,loaded.OutsideRuntimeSave,null,defs);using(var l=cold.AttachPresentation())for(int n=0;n<10;n++)Kick214Tick(cold);Assert.AreEqual(110,cold.TrialTarget.CurrentHp);Assert.AreEqual(110,cold.SecondTrialTarget.CurrentHp);}
            }}finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
        }
        [Test] public void 試用蹴り三段は範囲内の二体へ各段一度だけ命中し手札とゲージを消費しない()
        {
            using(var s=Sword161(175))using(var l=s.AttachPresentation()){
                s.EnableTrialNormalKick();long revision=s.Cards.HandRevision,gauge=s.Core.CardGauge.CurrentUnits;Assert.IsTrue(s.ProcessCardUseInput(false,false,true,0,1,out _));
                for(int n=1;n<=51;n++){s.TickTraversal(0);s.ProcessCardUseInput(false,false,n==11||n==26,0,n,out _);}
                Assert.AreEqual(90,s.TrialTarget.CurrentHp);Assert.AreEqual(90,s.SecondTrialTarget.CurrentHp);Assert.AreEqual(revision,s.Cards.HandRevision);Assert.GreaterOrEqual(s.Core.CardGauge.CurrentUnits,gauge);Assert.IsFalse(s.NormalKick.IsActive);
            }
        }
        [TestCase(140,1,120,120)] [TestCase(175,1,110,110)] [TestCase(215,-1,120,110)]
        public void 試用範囲は空振りと左右を分け範囲外や死亡した敵へ再命中しない(int position,int facing,int first,int second)
        {
            using(var s=Sword161(position,facing))using(var l=s.AttachPresentation()){
                s.EnableTrialNormalKick();s.ProcessCardUseInput(false,false,true,0,1,out _);for(int n=0;n<10;n++){s.TickTraversal(0);s.ProcessCardUseInput(false,false,false,0,0,out _);}Assert.AreEqual(first,s.TrialTarget.CurrentHp);Assert.AreEqual(second,s.SecondTrialTarget.CurrentHp);
            }
        }
        [TestCase(OutsideKickKind.AirUp,60000,false)] [TestCase(OutsideKickKind.AirDown,60000,true)] [TestCase(OutsideKickKind.AirForward,60000,true)]
        public void 空中試用範囲は方向別の縦区間で地上標的を選ぶ(OutsideKickKind kind,long height,bool expected)
        {Assert.AreEqual(expected,OutsideKickTrialDefinition.Contains(kind,17*60000,height,1,18*60000));Assert.IsFalse(OutsideKickTrialDefinition.Contains(kind,17*60000,height,1,16*60000));}
        [Test] public void 試用蹴りは着地で中断しその後の有効期間に敵へ命中しない()
        {
            using(var s=Sword161(175)){
                s.EnableTrialNormalKick();Position188(s,175*6000,3000);using(var l=s.AttachPresentation()){s.ProcessCardUseInput(false,false,true,0,1,out _,1);while(!s.Core.IsGrounded)s.TickTraversal(0);
                long hp=s.TrialTarget.CurrentHp;s.TickTraversal(0);Assert.AreEqual(120,hp);Assert.AreEqual(hp,s.TrialTarget.CurrentHp);Assert.IsFalse(s.NormalKick.IsActive);}
            }
        }
        [Test] public void カード取消成功前の蹴り命中とカード効果は別々で取消後の蹴りを再実行しない()
        {
            using(var s=Sword161(175))using(var l=s.AttachPresentation()){
                s.EnableTrialNormalKick();long rev=s.Cards.HandRevision;s.ProcessCardUseInput(false,false,true,0,1,out _);for(int n=1;n<=15;n++){s.TickTraversal(0);s.ProcessCardUseInput(n==11,false,false,2,0,out _);}Assert.AreEqual(80,s.TrialTarget.CurrentHp);Assert.AreEqual(110,s.SecondTrialTarget.CurrentHp);Assert.AreEqual(rev+1,s.Cards.HandRevision);Assert.IsFalse(s.NormalKick.IsActive);for(int n=0;n<20;n++)s.TickTraversal(0);Assert.AreEqual(110,s.SecondTrialTarget.CurrentHp);
            }
        }
        [Test] public void 試用二体のHP保存は旧省略欄を保ち終了後復元で命中を二重適用しない()
        {
            using(var s=Sword161(175)){
                s.EnableTrialNormalKick();var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s.Cards);var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),deck).Definitions;var old=s.CaptureRuntime(defs);Assert.IsNull(old.SecondTrialTarget);var oldJson=PortableCheckpointJson.Serialize(old);Assert.IsFalse(System.Text.Encoding.UTF8.GetString(oldJson).Contains("SecondTrialTarget"));Assert.AreEqual(old.Key(),PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(oldJson).Key());
                using(var l=s.AttachPresentation()){s.ProcessCardUseInput(false,false,true,0,1,out _);for(int n=0;n<40;n++){s.TickTraversal(0);s.ProcessCardUseInput(false,false,false,0,0,out _);}}
                var runtime=s.CaptureRuntime(defs);Assert.AreEqual(110,runtime.SecondTrialTarget.Hp);var player=OutsidePlayerSaveData.Capture(s.Player);player.Id=runtime.Id;var serialized=PortableCheckpointJson.Serialize(runtime);var round=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(serialized);Assert.AreEqual(runtime.Key(),round.Key());
                using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(player,round,null,defs);Assert.AreEqual(110,cold.TrialTarget.CurrentHp);Assert.AreEqual(110,cold.SecondTrialTarget.CurrentHp);using(var l=cold.AttachPresentation())for(int n=0;n<10;n++)cold.TickTraversal(0);Assert.AreEqual(110,cold.SecondTrialTarget.CurrentHp);}
                var dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"kick213-"+Guid.NewGuid().ToString("N"));try{
                    var io=new Action159Io{Fail=false};var store=new Olca.Unity.ClearReturnFileStore(dir,io);var oldPlayer=OutsidePlayerSaveData.Capture(s.Player);oldPlayer.Id=old.Id;
                    var baseline=new ClearReturnProfile{Revision=1,CommitId=Guid.NewGuid().ToString("N"),OutsidePlayerSave=oldPlayer,OutsideRuntimeSave=old,OutsideItemState=new OutsideItemStateData{ActorKey=oldPlayer.Key(),RuntimeKey=old.Key()}};Assert.IsTrue(store.TryWrite(0,baseline,out var error),error);var bytes=System.IO.File.ReadAllBytes(store.ActivePath);
                    var plan=new ClearReturnProfile{Revision=2,CommitId=Guid.NewGuid().ToString("N"),OutsidePlayerSave=player,OutsideRuntimeSave=round,OutsideItemState=new OutsideItemStateData{ActorKey=player.Key(),RuntimeKey=round.Key()}};io.Fail=true;Assert.IsFalse(store.TryWrite(1,plan,out _));CollectionAssert.AreEqual(bytes,System.IO.File.ReadAllBytes(store.ActivePath));io.Fail=false;Assert.IsTrue(store.TryWrite(1,plan,out error),error);var saved=store.Read(out error);Assert.AreEqual(110,saved.OutsideRuntimeSave.SecondTrialTarget.Hp);Assert.IsTrue(store.TryWrite(1,plan,out _));Assert.AreEqual(110,store.Read(out _).OutsideRuntimeSave.TrialTarget.Hp);
                }finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
                round.SecondTrialTarget.Id="unknown";Assert.Throws<ArgumentException>(()=>round.Validate());round.SecondTrialTarget.Id="trial-kick-target-v1";round.SecondTrialTarget.Hp=121;Assert.Throws<ArgumentException>(()=>round.Validate());
            }
        }
        [Test] public void ダッシュ中の後入力専用攻撃は古いカード予約を上書きし追加消費しない()
        {
            using(var s=Sword161(startup:3,recovery:6))using(var l=s.AttachPresentation()){
                s.EnableTrialNormalKick();s.TickTraversal(1,dashDown:true,dashHeld:true);Assert.IsTrue(s.Core.IsDashing);Assert.IsTrue(s.ProcessCardUseInput(true,false,false,1,0,out _));long rev=s.Cards.HandRevision;
                for(int n=1;n<=9;n++){s.TickTraversal(0);s.ProcessCardUseInput(n==8,false,n==9,2,3,out _);if(n==8)Assert.AreEqual(AttackReservationKind.Card,s.PendingAttack);}
                Assert.IsTrue(s.Core.IsDashing);Assert.IsTrue(s.NormalKick.IsDashAttack);Assert.AreEqual(AttackReservationKind.None,s.PendingAttack);
                for(int n=0;n<25;n++){s.TickTraversal(0);s.ProcessCardUseInput(false,false,false,0,0,out _);}Assert.AreEqual(rev,s.Cards.HandRevision);Assert.IsFalse(s.NormalKick.IsActive);
            }
        }
        [TestCase(false)] [TestCase(true)] public void 蹴り中のカード予約は六frame境界と取消可能化で一枚だけ消費する(bool late)
        {
            using(var s=Sword161())using(var l=s.AttachPresentation()){
                s.EnableTrialNormalKick();long at=s.Core.Frame;long revision=s.Cards.HandRevision;Assert.IsTrue(s.ProcessCardUseInput(false,false,true,0,1,out _));
                for(int n=1;n<=15;n++){s.TickTraversal(0);s.ProcessCardUseInput(n==(late?10:9),false,false,2,0,out _);}
                Assert.AreEqual(revision+(late?1:0),s.Cards.HandRevision);Assert.AreEqual(late?false:true,s.NormalKick.IsActive);Assert.AreEqual(AttackReservationKind.None,s.PendingAttack);
            }
        }
        [TestCase(false)] [TestCase(true)] public void 同frameのカードと蹴りは不明ならカードで後の蹴りだけ上書きする(bool basicLater)
        {
            using(var s=Sword161())using(var l=s.AttachPresentation()){
                s.EnableTrialNormalKick();long revision=s.Cards.HandRevision;Assert.IsTrue(s.ProcessCardUseInput(true,false,true,basicLater?1:0,basicLater?2:0,out _));Assert.AreEqual(basicLater?revision:revision+1,s.Cards.HandRevision);Assert.AreEqual(basicLater,s.NormalKick.IsActive);
            }
        }
        [Test] public void カード前隙中の蹴り予約は消費済みカードを巻き戻さず取消境界で発動する()
        {
            using(var s=Sword161(startup:3,recovery:8))using(var l=s.AttachPresentation()){
                s.EnableTrialNormalKick();Assert.IsTrue(s.ProcessCardUseInput(true,false,false,1,0,out _));long rev=s.Cards.HandRevision;
                for(int n=1;n<=11;n++){s.TickTraversal(0);s.ProcessCardUseInput(false,false,n==7,0,2,out _);}Assert.IsTrue(s.NormalKick.IsActive);Assert.IsNull(s.AttackState);Assert.AreEqual(rev,s.Cards.HandRevision);
            }
        }
        private static OutsideExplorationSession Deck188(out CheckpointDefinitions definitions)
        {
            var data=Deck155();definitions=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),new Deck(data.ToList())).Definitions;var session=new OutsideExplorationSession();session.TryInitializePlayer(()=>new PlayerCharacter(100));Assert.IsTrue(session.QueueSelectedDeck("reload188",data,Owned(data),new SeededBattleRandom(188),out _));Walk155(session,10*60000);session.Core.CardGauge.Configure(100,0);Assert.IsTrue(session.Cards.TryConsumeSelected(session.Cards.SelectedCard,session.Cards.HandRevision,session.Core.CardGauge,out _));return session;
        }
        private static void Position188(OutsideExplorationSession session,long x,long height)
        {
            var state=session.Core.CaptureState();state.Position=x;state.Height=height;state.Velocity=0;state.SupportId=height==0?"floor":null;state.Moving=false;state.MovementFrame=state.IdleFrame=0;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(session.Core,new object[]{state});using(var lease=session.AttachPresentation()){session.Core.TickFrame(0);session.AdvancePlayerFrame();}
        }
        private static void PointTick188(OutsideExplorationSession session,float direction=0,bool jump=false,bool held=false){session.Core.TickFrame(direction,jump,held);session.AdvancePlayerFrame();session.AdvanceDeckLocation();}
        [TestCase(-1)][TestCase(1)] public void 地上利用していない空中通過は手札乱数ゲージとHUD状態を変更しない(int direction)
        {
            using(var session=Deck188(out var defs)){
                long start=direction>0?214*6000:226*6000,end=direction>0?226*6000:214*6000;Position188(session,start,120000);string key=session.Cards.CaptureState(defs).Key();long gauge=session.Core.CardGauge.CurrentUnits,revision=session.Cards.HandRevision;bool seen=false;
                using(var lease=session.AttachPresentation()){for(int n=0;n<30&&(direction>0?session.Core.Position<end:session.Core.Position>end);n++){PointTick188(session,direction);if(OutsideTrialRoute.IsReloadZone(session.Core)){seen=true;Assert.IsFalse(session.Core.IsGrounded);Assert.IsFalse(session.IsDeckEditingLocation);Assert.IsFalse(lease.IsDeckEditingLocation);}}Assert.IsTrue(seen);Assert.IsFalse(session.Core.IsGrounded);}
                Assert.AreEqual(26,session.Cards.RemainingCount);Assert.AreEqual(revision,session.Cards.HandRevision);Assert.AreEqual(key,session.Cards.CaptureState(defs).Key());Assert.AreEqual(gauge,session.Core.CardGauge.CurrentUnits);
            }
        }
        [Test] public void 地上利用後のジャンプと再表示と空中退出では一度だけ再装填する()
        {
            using(var session=Deck188(out var defs)){
                Position188(session,22*60000,0);session.AdvanceDeckLocation();using(var lease=session.AttachPresentation()){PointTick188(session,0,true,true);Assert.IsFalse(session.Core.IsGrounded);Assert.IsTrue(session.IsDeckEditingLocation);Assert.AreEqual(26,session.Cards.RemainingCount);}
                using(var lease=session.AttachPresentation()){Assert.IsTrue(lease.IsDeckEditingLocation);for(int n=0;n<20&&session.Core.Position<226*6000;n++)PointTick188(session,1,false,true);Assert.IsFalse(session.Core.IsGrounded);Assert.AreEqual(27,session.Cards.RemainingCount);Assert.AreEqual(session.Core.CardGauge.MaximumUnits,session.Core.CardGauge.CurrentUnits);string key=session.Cards.CaptureState(defs).Key();for(int n=0;n<5;n++)PointTick188(session);Assert.AreEqual(key,session.Cards.CaptureState(defs).Key());}
            }
        }
        [Test] public void 地点内で地上へ着地した後だけ利用状態となり退出で補充する()
        {
            using(var session=Deck188(out _)){
                Position188(session,22*60000,1000);Assert.IsFalse(session.IsDeckEditingLocation);using(var lease=session.AttachPresentation()){for(int n=0;n<10&&!session.Core.IsGrounded;n++)PointTick188(session);Assert.IsTrue(session.Core.IsGrounded);Assert.IsTrue(session.IsDeckEditingLocation);Assert.AreEqual(26,session.Cards.RemainingCount);for(int n=0;n<20&&session.Core.Position<226*6000;n++)PointTick188(session,1);Assert.AreEqual(27,session.Cards.RemainingCount);}
            }
        }
        [Test] public void 初回の地点管理を空中で有効化しても無料のゲージ全回復を起こさない()
        {
            using(var session=new OutsideExplorationSession()){
                session.TryInitializePlayer(()=>new PlayerCharacter(100));var cards=CardFixture();Assert.IsTrue(session.TryInitializeCards(cards,Owned(cards),new SeededBattleRandom(188),out _));Position188(session,22*60000,120000);session.Core.CardGauge.Configure(100,0);session.Core.CardGauge.TrySpend(30);Assert.IsTrue(session.QueueSelectedDeck(null,null,null,null,out _));Assert.IsFalse(session.IsDeckEditingLocation);long gauge=session.Core.CardGauge.CurrentUnits;using(var lease=session.AttachPresentation())for(int n=0;n<20&&session.Core.Position<226*6000;n++)PointTick188(session,1);Assert.AreEqual(gauge,session.Core.CardGauge.CurrentUnits);Assert.AreEqual(20,session.Cards.TotalCount);
            }
        }
        [Test] public void 履歴のない空中Runtimeの地点推定は管理開始前から従来互換を保持する()
        {
            using(var source=Deck188(out var defs))using(var restored=new OutsideExplorationSession()){
                Position188(source,22*60000,120000);Assert.IsFalse(source.IsDeckEditingLocation);var runtime=source.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(source.Player);actor.Id=runtime.Id;restored.RestoreSavedState(actor,runtime,null,defs);Assert.IsFalse(restored.IsDeckEditingLocation);restored.QueueSelectedDeck(null,null,null,null,out _);Assert.IsTrue(restored.IsDeckEditingLocation,"保存に利用履歴がないため旧横範囲推定を残す");using(var lease=restored.AttachPresentation())for(int n=0;n<20&&restored.Core.Position<226*6000;n++)PointTick188(restored,1);Assert.AreEqual(27,restored.Cards.RemainingCount);
            }
        }
        [Test] public void 地点外Runtimeの復元は以前の利用ラッチを解除する()
        {
            using(var source=Deck188(out var defs))using(var target=Deck188(out _)){
                Position188(target,22*60000,0);target.AdvanceDeckLocation();Assert.IsTrue(target.IsDeckEditingLocation);Position188(source,23*60000,0);var runtime=source.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(source.Player);actor.Id=runtime.Id;target.RestoreSavedState(actor,runtime,null,defs);Position188(target,22*60000,120000);Assert.IsFalse(target.IsDeckEditingLocation);using(var lease=target.AttachPresentation())for(int n=0;n<20&&target.Core.Position<226*6000;n++)PointTick188(target,1);Assert.AreEqual(26,target.Cards.RemainingCount);
            }
        }
        [Test] public void 新規空中通過の範囲内でも許可済みカードと六フレーム予約は地点取消されない()
        {
            using(var session=Buffer160()){
                Position188(session,22*60000,120000);session.QueueSelectedDeck(null,null,null,null,out _);using(var lease=session.AttachPresentation()){Start160(session);Tick160(session,true);Assert.AreEqual(AttackReservationKind.Card,session.PendingAttack);session.AdvanceDeckLocation();Assert.IsTrue(session.IsAttacking);Assert.AreEqual(AttackReservationKind.Card,session.PendingAttack);Assert.IsFalse(session.IsDeckEditingLocation);}
            }
        }

        private static void Startup187(bool thirty,out OutsidePlayerSaveData actor,out OutsideRuntimeSaveData runtime,out CheckpointDefinitions definitions)
        {
            var data=thirty?Deck155():CardFixture();definitions=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),new Deck(data.ToList())).Definitions;
            using(var source=new OutsideExplorationSession()){
                source.TryConfigureTraversal(OutsideTraversalProfile.ValidationWater);source.TryInitializePlayer(()=>new PlayerCharacter(100));source.Player.SetHp(37);source.Player.ApplyPoison("startup187",new StatusEffect(StatusEffectType.Poison,60000,1),600);
                if(thirty){Assert.IsTrue(source.QueueSelectedDeck("startup187",data,Owned(data),new SeededBattleRandom(187),out _));Walk155(source,10*60000);}else Assert.IsTrue(source.TryInitializeCards(data,Owned(data),new SeededBattleRandom(187),out _));
                source.Core.CardGauge.Configure(140,7);source.Core.CardGauge.TrySpend(70);for(int n=0;n<2;n++)Assert.IsTrue(source.Cards.TryConsumeSelected(source.Cards.SelectedCard,source.Cards.HandRevision,source.Core.CardGauge,out _));
                using(var lease=source.AttachPresentation())source.AdvancePlayerFrame();runtime=source.CaptureRuntime(definitions);runtime.Core.Position=20*60000;runtime.Core.Moving=false;runtime.Core.MovementFrame=runtime.Core.IdleFrame=0;runtime.TrialTarget=new OutsideTrialTargetData{Hp=90,Hits=1};runtime.Validate();actor=OutsidePlayerSaveData.Capture(source.Player);actor.Id=runtime.Id;
            }
        }
        private static OutsideItemStateData StartupItems187(OutsidePlayerSaveData actor,OutsideRuntimeSaveData runtime)=>new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=runtime.Key(),Cooldowns=new[]{new OutsideItemCooldownData{Id="startup187",RemainingFrames=120}}};
        [TestCase(false)][TestCase(true)] public void 通常cold再開だけ復帰地点で全快再装填し元保存と再表示の個体乱数を保つ(bool thirty)
        {
            Startup187(thirty,out var actor,out var runtime,out var defs);var items=StartupItems187(actor,runtime);var bytes=PortableCheckpointJson.Serialize(runtime);using(var cold=new OutsideExplorationSession()){
                cold.ClassifyStartupRestore(true);Assert.IsTrue(cold.RestoreForPresentation(actor,runtime,OutsideTrialRoute.RecoveryPointId,defs,OutsideTraversalProfile.ValidationWater,items));Assert.AreEqual(100,cold.Player.CurrentHp);Assert.IsEmpty(cold.Player.CapturePoisons());Assert.AreEqual(OutsideTrialRoute.RecoveryX,cold.Core.Position);Assert.AreEqual(runtime.Core.Frame,cold.Core.Frame);Assert.AreEqual(140*OutsideCardGauge.UnitsPerPoint,cold.Core.CardGauge.CurrentUnits);Assert.AreEqual(thirty?30:20,cold.Cards.TotalCount);Assert.AreEqual(cold.Cards.TotalCount-3,cold.Cards.RemainingCount);Assert.AreEqual(0,cold.Cards.SelectedIndex);Assert.AreEqual(120,cold.TrialTarget.CurrentHp);Assert.AreEqual(120,cold.ItemCooldownRemaining("startup187"));
                var player=cold.Player;var cards=cold.Cards;string deck=cards.CaptureState(defs).Key();using(var lease=cold.AttachPresentation()){for(int n=0;n<10;n++){cold.Core.TickFrame(1);cold.AdvancePlayerFrame();}}cold.Player.SetHp(56);long x=cold.Core.Position;int cd=cold.ItemCooldownRemaining("startup187");cold.ClassifyStartupRestore(true);Assert.IsFalse(cold.RestoreForPresentation(actor,runtime,OutsideTrialRoute.RecoveryPointId,defs,null,items));Assert.AreSame(player,cold.Player);Assert.AreSame(cards,cold.Cards);Assert.AreEqual(56,player.CurrentHp);Assert.AreEqual(x,cold.Core.Position);Assert.AreEqual(deck,cards.CaptureState(defs).Key());Assert.AreEqual(cd,cold.ItemCooldownRemaining("startup187"));
                var changed=runtime.Copy();changed.Core.GaugeUnits--;Assert.Throws<ArgumentException>(()=>cold.RestoreForPresentation(actor,changed,OutsideTrialRoute.RecoveryPointId,defs));Assert.AreEqual(x,cold.Core.Position);CollectionAssert.AreEqual(bytes,PortableCheckpointJson.Serialize(runtime));
            }
        }
        [Test] public void 攻略再開や同プロセスの帰還は通常continueへ再分類せず厳密復元する()
        {
            Startup187(true,out var actor,out var runtime,out var defs);using(var session=new OutsideExplorationSession()){
                session.ClassifyStartupRestore(false);session.ClassifyStartupRestore(true);Assert.IsTrue(session.RestoreForPresentation(actor,runtime,OutsideTrialRoute.RecoveryPointId,defs,OutsideTraversalProfile.ValidationWater,StartupItems187(actor,runtime)));Assert.AreEqual(37,session.Player.CurrentHp);Assert.IsNotEmpty(session.Player.CapturePoisons());Assert.AreEqual(20*60000,session.Core.Position);Assert.AreEqual(25,session.Cards.RemainingCount);Assert.AreEqual(90,session.TrialTarget.CurrentHp);Assert.AreEqual(runtime.Cards.Key(),session.Cards.CaptureState(defs).Key());
            }
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)][TestCase(6)] public void 通常continueの候補不正はliveと分類と乱数を変えず修正後だけ採用する(int invalid)
        {
            Startup187(true,out var actor,out var runtime,out var defs);var bad=runtime.Copy();var person=actor.Copy();var items=StartupItems187(actor,runtime);string point=OutsideTrialRoute.RecoveryPointId;
            if(invalid==0)point="missing";if(invalid==1)bad.Core.DefinitionKey=new string('0',64);if(invalid==2)bad.Cards.Cards[0].ValueHash=new string('0',64);if(invalid==3)items.ActorKey=new string('0',64);if(invalid==4)bad.FixedCameraCenter=long.MaxValue;if(invalid==5)bad.TrialTarget.Id="missing";if(invalid==6)person.Player.Hp=0;
            using(var target=new OutsideExplorationSession()){
                target.ClassifyStartupRestore(true);string before=CoreKey141(target.Core);Assert.Catch<ArgumentException>(()=>target.RestoreForPresentation(person,bad,point,defs,OutsideTraversalProfile.ValidationWater,invalid==3?items:null));Assert.IsNull(target.Player);Assert.IsNull(target.Cards);Assert.AreEqual(before,CoreKey141(target.Core));Assert.IsTrue(target.RestoreForPresentation(actor,runtime,OutsideTrialRoute.RecoveryPointId,defs,OutsideTraversalProfile.ValidationWater,StartupItems187(actor,runtime)));Assert.AreEqual(100,target.Player.CurrentHp);Assert.AreEqual(27,target.Cards.RemainingCount);
            }
        }
        [Test] public void 旧Runtimeなしの通常continueも所持や形式を書き換えず保存個体を全回復する()
        {
            Startup187(false,out var actor,out _,out var defs);using(var target=new OutsideExplorationSession()){target.ClassifyStartupRestore(true);Assert.IsTrue(target.RestoreForPresentation(actor,null,OutsideTrialRoute.RecoveryPointId,defs,OutsideTraversalProfile.ValidationWater));Assert.AreEqual(100,target.Player.CurrentHp);Assert.IsEmpty(target.Player.CapturePoisons());Assert.AreEqual(OutsideTrialRoute.RecoveryX,target.Core.Position);Assert.IsNull(target.Cards);target.Player.SetHp(42);Assert.IsFalse(target.RestoreForPresentation(actor,null,OutsideTrialRoute.RecoveryPointId,defs));Assert.AreEqual(42,target.Player.CurrentHp);}
        }

        [TestCase(false)][TestCase(true)] public void 水中保存の通常continueは乾いた復帰地点で呼吸を全快し無制限設定を保つ(bool unlimited)
        {
            using(var source=Water167())using(var cold=new OutsideExplorationSession()){
                source.SetWaterBreathingUnlimited(unlimited);using(var lease=source.AttachPresentation())for(int n=0;n<10;n++)WaterTick167(source);Assert.AreEqual(unlimited?600:590,source.BreathFramesRemaining);source.Player.SetHp(37);var runtime=source.CaptureRuntime();var actor=OutsidePlayerSaveData.Capture(source.Player);actor.Id=runtime.Id;cold.ClassifyStartupRestore(true);Assert.IsTrue(cold.RestoreForPresentation(actor,runtime,OutsideTrialRoute.RecoveryPointId,null,OutsideTraversalProfile.ValidationWater));Assert.AreEqual(100,cold.Player.CurrentHp);Assert.IsFalse(cold.Core.IsInWater);Assert.AreEqual(600,cold.BreathFramesRemaining);Assert.AreEqual(unlimited,cold.CaptureRuntime().Water.Unlimited);
            }
        }

        private static OutsideExplorationSession Water167(long x=60000,long y=0,long velocity=0,OutsideTraversalProfile profile=null)
        {var s=new OutsideExplorationSession();s.TryConfigureTraversal(profile??OutsideTraversalProfile.ValidationWater);var data=s.Core.CaptureState();data.Position=x;data.Height=y;data.Velocity=velocity;data.SupportId=y==0?"floor":null;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{data});s.TryInitializePlayer(()=>new PlayerCharacter(100));return s;}
        private static void WaterTick167(OutsideExplorationSession s,float x=0,bool down=false,bool held=false,bool dash=false){s.Core.TickFrame(x,down,held,dash,dash,s.IsLandingLockedForNextFrame);s.AdvancePlayerFrame();}
        [Test] public void 空中ヒールの共有予約は期限内に同じ空中判定で二枚目を開始する()
        {
            using(var s=Buffer160())using(var lease=s.AttachPresentation()){
                s.Core.TickFrame(0,true,true);s.AdvancePlayerFrame();Start160(s);long revision=s.Cards.HandRevision;
                for(int i=1;i<=11;i++){int facing=s.Core.Facing;bool grounded=s.Core.IsGrounded;s.Core.TickFrame(0,false,true);s.ObserveAttackBoundary(facing,grounded);s.AdvancePlayerFrame();s.ProcessCardUseInput(i==6,false,false,0,0,out _);if(i==6)Assert.AreEqual(AttackReservationKind.Card,s.PendingAttack);}
                Assert.IsFalse(s.Core.IsGrounded);Assert.AreEqual(revision+1,s.Cards.HandRevision);Assert.AreEqual(s.Core.Frame,s.AttackState.StartedAt);Assert.AreEqual(AttackReservationKind.None,s.PendingAttack);for(int i=0;i<12;i++){s.Core.TickFrame(0);s.AdvancePlayerFrame();}Assert.AreEqual(50,s.Player.CurrentHp);
            }
        }
        [Test] public void 水中の空中ヒールは軌道と呼吸と水域境界を変更しない()
        {
            using(var s=Heal158())using(var control=Heal158()){
                foreach(var model in new[]{s,control}){Assert.IsTrue(model.TryConfigureTraversal(OutsideTraversalProfile.ValidationWater));var state=model.Core.CaptureState();state.Position=60000;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(model.Core,new object[]{state});}
                s.Player.SetHp(50);using(var a=s.AttachPresentation())using(var b=control.AttachPresentation())for(int i=0;i<100;i++){foreach(var model in new[]{s,control}){model.Core.TickFrame(0,i==0,i<8);model.AdvancePlayerFrame();}if(i==1){Assert.IsTrue(s.Core.IsInWater);Assert.IsFalse(s.Core.IsGrounded);Assert.IsTrue(s.TryUseSelectedHealingCard(s.Cards.SelectedCard,s.Cards.HandRevision,out var error),error);}Assert.AreEqual(control.Core.Height,s.Core.Height);Assert.AreEqual(control.Core.VerticalVelocity,s.Core.VerticalVelocity);Assert.AreEqual(control.Core.IsInWater,s.Core.IsInWater);Assert.AreEqual(control.BreathFramesRemaining,s.BreathFramesRemaining);}Assert.AreEqual(70,s.Player.CurrentHp);
            }
        }

        [Test] public void 外界空中使用は既存六種の許可を保ち未知を自動登録しない()
        {
            Assert.IsTrue(OutsideCardUseDefinition.AllowsAir(new Olca.Application.Battle.SimpleCardFactory().CreateStarterDeck().GetAllCards().First(c=>c.Id=="heal")));
            using(var s=Sword161(level:ExceedLevel.Lv1)){Assert.IsTrue(OutsideCardUseDefinition.AllowsAir(s.Cards.SelectedCard));}
            Assert.IsFalse(OutsideCardUseDefinition.AllowsAir(new Card("unknown","fixture",1,CardRarity.Normal,CardCategory.Defense,ElementType.None,CardSeries.None,1,"fixture")));Assert.IsFalse(OutsideCardUseDefinition.AllowsAir(null));Assert.IsTrue(OutsideCardUseDefinition.AllowsAir(new Olca.Application.Battle.SimpleCardFactory().CreateById("sword")));Assert.AreEqual(9,OutsideCardUseDefinition.TrialDefinitions.Count(d=>d.CanUseInAir&&!TrialInitialCardDefinitions.IsId(d.CardId)));Assert.IsTrue(OutsideCardUseDefinition.AllowsAir(new Olca.Application.Battle.SimpleCardFactory().CreateById("bomb")));
        }
        [TestCase(0,OutsideCardUseRestriction.None)][TestCase(1,OutsideCardUseRestriction.InsufficientGauge)][TestCase(2,OutsideCardUseRestriction.UnsupportedCard)][TestCase(3,OutsideCardUseRestriction.None)][TestCase(4,OutsideCardUseRestriction.None)]
        public void 選択カードの制限案内は既存登録と場所とコストを読み消費や予約を作らない(int mode,OutsideCardUseRestriction expected)
        {
            using(var s=Heal158())using(var lease=s.AttachPresentation()){
                if(mode==1)Assert.IsTrue(s.Core.CardGauge.TrySpend(100));
                if(mode==2){for(int n=0;n<100&&!s.Cards.Hand.Any(c=>c.Id=="tuning");n++)s.Cards.Reload();Assert.IsTrue(s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="tuning")));}
                // 登録済み別マップのボムとヒールは既存の場所・コスト条件を読み取る。
                if(mode==3){for(int n=0;n<100&&!s.Cards.Hand.Any(c=>c.Id=="bomb");n++)s.Cards.Reload();Assert.IsTrue(s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="bomb")));}
                if(mode==3||mode==4)typeof(OutsideExplorationCore).GetMethod("SetRecoveryMap",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{OutsideTrialRoute.DoorAnnexPoint});
                long frame=s.Core.Frame,gauge=s.Core.CardGauge.CurrentUnits,revision=s.Cards.HandRevision;int hp=s.Player.CurrentHp,selected=s.Cards.SelectedIndex,remaining=s.Cards.RemainingCount;var hand=s.Cards.Hand.ToArray();
                for(int n=0;n<100;n++){Assert.AreEqual(expected,s.SelectedCardRestriction);Assert.AreEqual(expected,lease.SelectedCardRestriction);}
                Assert.AreEqual(frame,s.Core.Frame);Assert.AreEqual(gauge,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(revision,s.Cards.HandRevision);Assert.AreEqual(hp,s.Player.CurrentHp);Assert.AreEqual(selected,s.Cards.SelectedIndex);Assert.AreEqual(remaining,s.Cards.RemainingCount);CollectionAssert.AreEqual(hand,s.Cards.Hand);Assert.AreEqual(Olca.Core.Logic.Battle.AttackReservationKind.None,s.PendingAttack);
                lease.Dispose();Assert.AreEqual(OutsideCardUseRestriction.None,lease.SelectedCardRestriction);
            }
        }
        [Test] public void 未登録デッキの案内と古いleaseは手札やSessionを生成しない()
        {
            using(var s=new OutsideExplorationSession()){var lease=s.AttachPresentation();Assert.AreEqual(OutsideCardUseRestriction.EmptyHand,lease.SelectedCardRestriction);Assert.IsNull(s.Cards);Assert.IsNull(s.Player);lease.Dispose();Assert.AreEqual(OutsideCardUseRestriction.None,lease.SelectedCardRestriction);Assert.IsNull(s.Cards);Assert.AreEqual(0,s.Core.Frame);}
        }
        [TestCase(50,70)] [TestCase(100,100)] public void 空中ヒールは一度だけ消費し未使用と同じ軌道と着地になる(int hp,int expected)
        {
            using(var s=Heal158())using(var control=Heal158())using(var view=s.AttachPresentation())using(var other=control.AttachPresentation()){
                s.Player.SetHp(hp);for(int i=0;i<120;i++){bool down=i==0,held=i<8;s.Core.TickFrame(0,down,held);s.AdvancePlayerFrame();control.Core.TickFrame(0,down,held);control.AdvancePlayerFrame();if(i==1){long revision=s.Cards.HandRevision;var card=s.Cards.SelectedCard;long gauge=s.Core.CardGauge.CurrentUnits;Assert.IsFalse(s.Core.IsGrounded);Assert.IsTrue(s.TryUseSelectedHealingCard(card,revision,out var error),error);Assert.AreEqual(expected,s.Player.CurrentHp);Assert.AreEqual(revision+1,s.Cards.HandRevision);Assert.AreEqual(gauge-card.GetFinalCost()*60,s.Core.CardGauge.CurrentUnits);Assert.IsFalse(s.TryUseSelectedHealingCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));}Assert.AreEqual(control.Core.Height,s.Core.Height);Assert.AreEqual(control.Core.VerticalVelocity,s.Core.VerticalVelocity);Assert.AreEqual(control.Core.IsGrounded,s.Core.IsGrounded);}Assert.IsTrue(s.Core.IsGrounded);Assert.AreEqual(expected,s.Player.CurrentHp);
            }
        }
        [TestCase(0)] [TestCase(2)] [TestCase(3)] [TestCase(6)] public void 空中開始したヒールは保存失敗再試行とcold復元でも二重回復消費しない(int saveAt)
        {
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"air170-"+Guid.NewGuid().ToString("N"));try{using(var s=Heal158(3,4)){var view=s.AttachPresentation();s.Core.TickFrame(0,true,true);s.AdvancePlayerFrame();s.Player.SetHp(50);long revision=s.Cards.HandRevision;Assert.IsTrue(s.TryUseSelectedHealingCard(s.Cards.SelectedCard,revision,out _));for(int i=0;i<saveAt;i++){s.Core.TickFrame(0);s.AdvancePlayerFrame();}Assert.IsFalse(s.Core.IsGrounded);view.Dispose();var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s.Cards);var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),deck).Definitions;var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;var plan=new ClearReturnProfile{Revision=1,CommitId=Guid.NewGuid().ToString("N"),OutsideRuntimeSave=runtime,OutsidePlayerSave=actor,OutsideItemState=new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=runtime.Key()}};var io=new Action159Io();var store=new Olca.Unity.ClearReturnFileStore(dir,io);Assert.IsFalse(store.TryWrite(0,plan,out _));Assert.IsFalse(System.IO.File.Exists(store.ActivePath));io.Fail=false;Assert.IsTrue(store.TryWrite(0,plan,out var error),error);var bytes=System.IO.File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryWrite(0,plan,out error),error);CollectionAssert.AreEqual(bytes,System.IO.File.ReadAllBytes(store.ActivePath));var saved=store.Read(out error);using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(saved.OutsidePlayerSave,saved.OutsideRuntimeSave,null,defs);Assert.AreEqual(revision+1,cold.Cards.HandRevision);using(var lease=cold.AttachPresentation())for(int i=0;i<10;i++){cold.Core.TickFrame(0);cold.AdvancePlayerFrame();}Assert.AreEqual(70,cold.Player.CurrentHp);Assert.AreEqual(revision+1,cold.Cards.HandRevision);Assert.IsNull(cold.AttackState);}}}finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
        }

        [Test] public void 外界名称は論理百二十と六十で消えView再生成と同じ保存の再適用では戻らない()
        {
            using(var s=new OutsideExplorationSession()){
                s.TryInitializePlayer(()=>new PlayerCharacter(100));Assert.AreEqual(0,s.MapNameOpacity);var view=s.AttachPresentation();Assert.AreEqual(1,view.MapNameOpacity);Assert.That(view.MapName,Does.Contain("カリ"));
                for(int i=0;i<119;i++)s.Core.TickFrame(0);Assert.AreEqual(1,view.MapNameOpacity);s.Core.TickFrame(0);Assert.AreEqual(1,view.MapNameOpacity);view.Dispose();using(var next=s.AttachPresentation()){Assert.AreEqual(1,next.MapNameOpacity);for(int i=0;i<59;i++)s.Core.TickFrame(0);Assert.AreEqual(1d/60,next.MapNameOpacity,.000001);s.Core.TickFrame(0);Assert.AreEqual(0,next.MapNameOpacity);}using(var next=s.AttachPresentation())Assert.AreEqual(0,next.MapNameOpacity);
                var runtime=s.CaptureRuntime();var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(actor,runtime,null);using(var attached=cold.AttachPresentation()){Assert.AreEqual(1,attached.MapNameOpacity);for(int i=0;i<181;i++)cold.Core.TickFrame(0);}Assert.IsFalse(cold.RestoreSavedState(actor,runtime,null));using(var attached=cold.AttachPresentation())Assert.AreEqual(0,attached.MapNameOpacity);}
            }
        }

        [Test] public void 外界移動制限照会は付与解除予約と残一frameを副作用なく判定する()
        {
            using(var s=new OutsideExplorationSession()){
                s.TryInitializePlayer(()=>new PlayerCharacter(100));using(var view=s.AttachPresentation()){var p=s.Player;p.ApplyParalysis(1);
                Assert.IsTrue(s.IsMovementLockedForNextFrame);Assert.IsTrue(s.IsMovementLockedForNextFrame);Assert.AreEqual(0,p.ParalysisRemainingFrames,"照会だけで予約をcommitしない");
                s.Core.TickFrame(1,movementLocked:s.IsMovementLockedForNextFrame);s.AdvancePlayerFrame();Assert.AreEqual(s.Core.Definition.Start,s.Core.Position);Assert.AreEqual(0,p.ParalysisRemainingFrames);Assert.IsFalse(s.IsMovementLockedForNextFrame);
                p.ApplyParalysis(30);Assert.IsTrue(s.IsMovementLockedForNextFrame);p.ClearParalysis();Assert.IsFalse(s.IsMovementLockedForNextFrame,"次frameの解除予約を優先する");
                s.Core.TickFrame(1,movementLocked:s.IsMovementLockedForNextFrame);s.AdvancePlayerFrame();Assert.Greater(s.Core.Position,s.Core.Definition.Start);Assert.IsFalse(p.IsParalyzed);
            }}
        }

        [Test] public void 水中呼吸は六百論理frameだけで死亡し非表示と同frameは減らさない()
        {
            using(var s=Water167()){Assert.AreEqual(600,s.BreathFramesRemaining);using(var view=s.AttachPresentation()){for(int n=0;n<599;n++)WaterTick167(s);Assert.AreEqual(1,s.BreathFramesRemaining);Assert.AreEqual(100,s.Player.CurrentHp);Assert.IsFalse(s.AdvancePlayerFrame());Assert.AreEqual(1,s.BreathFramesRemaining);int deaths=0;s.Player.OnDeath+=()=>deaths++;WaterTick167(s);Assert.IsTrue(s.Player.IsDead);Assert.AreEqual(1,deaths);}Assert.IsFalse(s.AdvancePlayerFrame());Assert.Throws<ArgumentException>(()=>s.CaptureRuntime());s.RecoverOutside(OutsideTrialRoute.RecoveryPointId);Assert.AreEqual(100,s.Player.CurrentHp);Assert.AreEqual(600,s.BreathFramesRemaining);Assert.IsFalse(s.ShouldShowBreath);}
        }
        [Test] public void 水中呼吸無制限は隠し解除の遷移時だけ満タンから再開する()
        {using(var s=Water167())using(var view=s.AttachPresentation()){Assert.IsTrue(s.SetWaterBreathingUnlimited(true));for(int n=0;n<700;n++)WaterTick167(s);Assert.IsFalse(s.ShouldShowBreath);Assert.AreEqual(600,s.BreathFramesRemaining);Assert.AreEqual(100,s.Player.CurrentHp);Assert.IsTrue(s.SetWaterBreathingUnlimited(false));Assert.AreEqual(600,s.BreathFramesRemaining);WaterTick167(s);Assert.AreEqual(599,s.BreathFramesRemaining);Assert.IsFalse(s.SetWaterBreathingUnlimited(false));Assert.AreEqual(599,s.BreathFramesRemaining);}}
        [Test] public void 水域から出た同frameに呼吸を全回復し表示を消す()
        {using(var s=Water167(149000))using(var view=s.AttachPresentation()){WaterTick167(s);Assert.AreEqual(599,s.BreathFramesRemaining);WaterTick167(s,1);Assert.IsFalse(s.Core.IsInWater);Assert.AreEqual(600,s.BreathFramesRemaining);Assert.IsFalse(s.ShouldShowBreath);}}
        [TestCase(false)] [TestCase(true)] public void 着水と水中着地は旧高所のダメージや追加硬直を発生させない(bool through)
        {var profile=through?OutsideTraversalProfile.ValidationDoubleJump.WithWater("thin-water",OutsideWaterProfile.Validation,new OutsideWaterArea("thin",30000,150000,60000,120000)):OutsideTraversalProfile.ValidationWater;using(var s=Water167(60000,240000,-240000,profile))using(var view=s.AttachPresentation()){WaterTick167(s);Assert.IsTrue(s.Core.IsGrounded);Assert.AreEqual(100,s.Player.CurrentHp);Assert.IsFalse(s.IsLandingLocked);Assert.IsTrue(s.Core.LastWaterContactHeight.HasValue);Assert.AreEqual(!through,s.Core.IsInWater);Assert.AreEqual(through?600:599,s.BreathFramesRemaining);}}
        [TestCase(false)] [TestCase(true)] public void 水中呼吸は保存復元やView再入だけで満タンへ戻らず余分に減らさない(bool unlimited)
        {using(var s=Water167()){s.SetWaterBreathingUnlimited(unlimited);using(var v=s.AttachPresentation())for(int n=0;n<50;n++)WaterTick167(s);var data=s.CaptureRuntime();data=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(PortableCheckpointJson.Serialize(data));var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(actor,data,null,null,OutsideTraversalProfile.ValidationWater);Assert.AreEqual(unlimited?600:550,cold.BreathFramesRemaining);Assert.AreEqual(unlimited,cold.IsWaterBreathingUnlimited);using(var v=cold.AttachPresentation()){Assert.AreEqual(unlimited?600:550,cold.BreathFramesRemaining);WaterTick167(cold);Assert.AreEqual(unlimited?600:549,cold.BreathFramesRemaining);}}}}
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] public void 水域と時計に矛盾した呼吸保存はliveを部分置換せず拒否する(int mode)
        {using(var s=Water167()){var data=s.CaptureRuntime();if(mode==0)data.Water=null;else if(mode==1)data.Water.RemainingFrames=601;else if(mode==2)data.Water.Frame++;else if(mode==3)data.Water.Submerged=false;else data.Water.RemainingFrames=0;var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;var player=s.Player;Assert.Throws<ArgumentException>(()=>s.RestoreSavedState(actor,data,null,null,OutsideTraversalProfile.ValidationWater));Assert.AreSame(player,s.Player);Assert.AreEqual(600,s.BreathFramesRemaining);Assert.AreEqual(0,s.Core.Frame);}}
        [Test] public void 水中の地上ダッシュと二段ジャンプは既存入力で補正し別操作を追加しない()
        {using(var s=Water167())using(var view=s.AttachPresentation()){long x=s.Core.Position;WaterTick167(s,1,dash:true);Assert.IsTrue(s.Core.IsDashing);Assert.AreEqual(x+6000,s.Core.Position);WaterTick167(s,0,true,true);Assert.AreEqual(8800,s.Core.VerticalVelocity);WaterTick167(s);WaterTick167(s,0,true,true);Assert.IsTrue(s.Core.AirJumpUsed);Assert.AreEqual(8800,s.Core.VerticalVelocity);}}
        [TestCase(1)] [TestCase(7)] [TestCase(120)] public void 水中移動と呼吸は描画分割で変わらず六十Hzに従う(int parts)
        {using(var s=Water167())using(var t=Water167())using(var a=s.AttachPresentation())using(var b=t.AttachPresentation()){void Step(OutsideExplorationSession v,long f)=>WaterTick167(v,0,f==1||f==12,f<25);for(int f=1;f<=120;f++)Step(s,f);var clock=new LogicalFrameClock();long consumed=0;for(int n=1;n<=parts;n++){long target=2*LogicalFrameClock.WallTicksPerSecond*n/parts;clock.Accumulate(target-consumed);consumed=target;clock.Drain((f,ms)=>Step(t,f));}Assert.AreEqual(s.Core.Height,t.Core.Height);Assert.AreEqual(s.Core.VerticalVelocity,t.Core.VerticalVelocity);Assert.AreEqual(s.Player.CurrentHp,t.Player.CurrentHp);Assert.AreEqual(s.BreathFramesRemaining,t.BreathFramesRemaining);}}
        private static OutsideExplorationSession Air166(){var s=new OutsideExplorationSession();s.TryConfigureTraversal(OutsideTraversalProfile.ValidationDoubleJump);s.TryInitializePlayer(()=>new PlayerCharacter(100));return s;}
        [TestCase(false)] [TestCase(true)] public void 二段ジャンプ使用済みは空中保存復元し再表示や冷起動で回数を戻さない(bool used)
        {
            using(var s=Air166()){
                using(var view=s.AttachPresentation()){s.Core.TickFrame(0,true,true);s.AdvancePlayerFrame();s.Core.TickFrame(0);s.AdvancePlayerFrame();if(used){s.Core.TickFrame(0,true,true);s.AdvancePlayerFrame();}}
                var data=s.CaptureRuntime();var bytes=PortableCheckpointJson.Serialize(data);data=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(bytes);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;
                using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(actor,data,null,null,OutsideTraversalProfile.ValidationDoubleJump);Assert.AreEqual(used,cold.Core.AirJumpUsed);using(var view=cold.AttachPresentation()){cold.Core.TickFrame(0,true,true);cold.AdvancePlayerFrame();Assert.AreEqual(!used,cold.Core.DidAirJumpThisFrame);}}
            }
        }
        [TestCase(-1L)] [TestCase(999999L)] public void 二段ジャンプの不正保存はliveを部分変更しない(long when)
        {
            using(var s=Air166()){var data=s.CaptureRuntime();data.Core.AirJumpAt=when;var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;long frame=s.Core.Frame;Assert.Throws<ArgumentException>(()=>s.RestoreSavedState(actor,data,null,null,OutsideTraversalProfile.ValidationDoubleJump));Assert.AreEqual(frame,s.Core.Frame);Assert.IsFalse(s.Core.AirJumpUsed);}
        }
        [Test] public void 二段ジャンプは前の落下頂点を捨てPause非表示は時計を進めず着地硬直で再発動しない()
        {
            using(var s=Air166()){
                using(var view=s.AttachPresentation()){
                    s.Core.TickFrame(0,true,true);s.AdvancePlayerFrame();s.Core.TickFrame(0);s.AdvancePlayerFrame();typeof(OutsideExplorationSession).GetField("fallPeak",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(s,20L*60000);
                    s.Core.TickFrame(0,true,true);s.AdvancePlayerFrame();Assert.AreEqual(s.Core.Height,(long)typeof(OutsideExplorationSession).GetField("fallPeak",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s));
                    long frame=s.Core.Frame;Assert.IsFalse(s.AdvancePlayerFrame());Assert.AreEqual(frame,s.Core.Frame);for(int n=0;n<200&&!s.Core.IsGrounded;n++){s.Core.TickFrame(0,jumpHeld:true);s.AdvancePlayerFrame();}Assert.AreEqual(100,s.Player.CurrentHp);Assert.IsFalse(s.IsLandingLocked);
                }
                long stopped=s.Core.Frame;Assert.IsFalse(s.AdvancePlayerFrame());Assert.AreEqual(stopped,s.Core.Frame);
            }
        }
        [Test] public void 穴のダッシュ残像の負高度も保存し旧地形では負残像を拒否する()
        {
            using(var s=Void165()){
                using(var v=s.AttachPresentation()){FallTick164(s,-1,false,true);for(int n=0;n<30&&!s.Core.Afterimages.Any(a=>a.Y<0);n++)FallTick164(s,-1);Assert.IsFalse(s.Player.IsDead);Assert.IsTrue(s.Core.Afterimages.Any(a=>a.Y<0));}
                var data=s.CaptureRuntime();var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(actor,data,null,null,OutsideTraversalProfile.ValidationPit);Assert.AreEqual(s.Core.Height,cold.Core.Height);CollectionAssert.AreEqual(s.Core.Afterimages.Select(a=>a.Y),cold.Core.Afterimages.Select(a=>a.Y));using(var v=cold.AttachPresentation()){for(int n=0;n<100&&!cold.Player.IsDead;n++)FallTick164(cold);Assert.IsTrue(cold.Player.IsDead);}}
            }
            using(var old=new OutsideExplorationSession()){old.TryInitializePlayer(()=>new PlayerCharacter(100));var data=old.CaptureRuntime();data.Core.Afterimages=new[]{new OutsideAfterimageStateData{Frame=0,X=old.Core.Position,Y=-1,Facing=1,Pose=OutsideAfterimagePose.JumpFall}};var actor=OutsidePlayerSaveData.Capture(old.Player);actor.Id=data.Id;Assert.Throws<ArgumentException>(()=>old.RestoreSavedState(actor,data,null));}
        }
        [Test] public void 死亡済みの穴下端を生存状態として保存復元しない()
        {
            using(var s=Void165()){var data=s.CaptureRuntime();var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;data.Core.Height=-60000;data.Core.Velocity=0;data.Core.SupportId=null;data.Fall=new OutsideFallStateData{Peak=0,Grounded=false};Assert.Throws<ArgumentException>(()=>s.RestoreSavedState(actor,data,null,null,OutsideTraversalProfile.ValidationPit));using(var v=s.AttachPresentation())for(int i=0;i<100&&!s.Player.IsDead;i++)FallTick164(s,-1);Assert.Throws<ArgumentException>(()=>s.CaptureRuntime());}
        }

        [TestCase(-1,258000L)] [TestCase(1,222000L)] public void 床交差後の終点が穴内なら架空の床を付けず同frame保存をcold復元できる(int direction,long x)
        {
            using(var s=Void165(x,1000,-4000)){
                using(var view=s.AttachPresentation()){FallTick164(s,direction);Assert.IsFalse(s.Core.IsGrounded);Assert.AreEqual(-3000,s.Core.Height);Assert.AreEqual(x+direction*6000,s.Core.Position);}
                var runtime=s.CaptureRuntime();var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;using(var cold=new OutsideExplorationSession()){Assert.IsTrue(cold.RestoreSavedState(actor,runtime,null,null,OutsideTraversalProfile.ValidationPit));Assert.AreEqual(s.Core.Height,cold.Core.Height);Assert.IsFalse(cold.Core.IsGrounded);}
            }
        }
        [TestCase(false)] [TestCase(true)] public void 壁滑りの距離resetは下端死亡を防がず壁蹴りで下端到達前なら脱出できる(bool kick)
        {
            var profile=OutsideTraversalProfile.ValidationWall(true).WithFloorGaps("explicit-wall-void-fixture",60000,new OutsideFloorGap("wall-gap",23*60000,25*60000));
            using(var s=new OutsideExplorationSession()){s.TryConfigureTraversal(profile);var data=s.Core.CaptureState();data.Position=24*60000-31200;data.SupportId=null;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{data});s.TryInitializePlayer(()=>new PlayerCharacter(100));using(var v=s.AttachPresentation()){
                for(int i=0;i<10;i++)FallTick164(s,1);Assert.IsTrue(s.Core.IsWallSliding);Assert.IsFalse(s.Core.HasFallenOut);
                if(kick){FallTick164(s,1,true);Assert.IsTrue(s.Core.IsWallKicking);for(int i=0;i<70;i++){s.Core.TickFrame(-1,false,true);s.AdvancePlayerFrame();}Assert.IsFalse(s.Player.IsDead);Assert.IsTrue(s.Core.IsGrounded);Assert.AreEqual(100,s.Player.CurrentHp);}else{for(int i=0;i<100&&!s.Player.IsDead;i++)FallTick164(s,1);Assert.IsTrue(s.Core.HasFallenOut);Assert.IsTrue(s.Player.IsDead);}
            }}
        }
        private static OutsideExplorationSession Void165(long x=300000,long height=0,long velocity=0)
        {
            var s=new OutsideExplorationSession();s.TryConfigureTraversal(OutsideTraversalProfile.ValidationPit);var state=s.Core.CaptureState();state.Position=x;state.Height=height;state.Velocity=velocity;if(height!=0)state.SupportId=null;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{state});s.TryInitializePlayer(()=>new PlayerCharacter(100));return s;
        }
        [TestCase(false)] [TestCase(true)] public void 下の足場がない試用穴は防御無敵毒と無関係に死亡し通常復帰で下端を解除する(bool invincible)
        {
            using(var s=Void165())using(var view=s.AttachPresentation()){
                int deaths=0;s.Player.OnDeath+=()=>deaths++;if(invincible)s.Player.SetInvincible(10000);s.Player.SetElementResistances(new ElementResistances(100,100,100,100));
                for(int i=0;i<100&&!s.Player.IsDead;i++)FallTick164(s,-1);
                Assert.IsTrue(s.Core.HasFallenOut);Assert.IsTrue(s.Player.IsDead);Assert.AreEqual(1,deaths);Assert.IsFalse(s.CanPerformAttack);s.RecoverOutside(OutsideTrialRoute.RecoveryPointId);Assert.IsFalse(s.Core.HasFallenOut);Assert.AreEqual(6*60000,s.Core.Position);Assert.AreEqual(100,s.Player.CurrentHp);Assert.IsTrue(s.Core.IsGrounded);
            }
        }
        [TestCase(false)] [TestCase(true)] public void 穴の下降途中は表示終了と冷起動で保存復元しPause相当の無更新では進行しない(bool cold)
        {
            using(var s=Void165()){
                using(var v=s.AttachPresentation()){while(s.Core.Height>=0)FallTick164(s,-1);long frame=s.Core.Frame,y=s.Core.Height;Assert.IsFalse(s.Core.HasFallenOut);Assert.IsFalse(s.AdvancePlayerFrame());Assert.AreEqual(y,s.Core.Height);Assert.AreEqual(frame,s.Core.Frame);}
                var runtime=s.CaptureRuntime();var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                if(cold){using(var next=new OutsideExplorationSession()){next.RestoreSavedState(actor,runtime,null,null,OutsideTraversalProfile.ValidationPit);using(var v=next.AttachPresentation()){for(int i=0;i<100&&!next.Player.IsDead;i++)FallTick164(next);Assert.IsTrue(next.Player.IsDead);}}}else using(var v=s.AttachPresentation()){for(int i=0;i<100&&!s.Player.IsDead;i++)FallTick164(s);Assert.IsTrue(s.Player.IsDead);}
            }
        }
        [Test] public void 穴の旧保存は旧床を維持し新規試走だけ穴を選ぶ()
        {
            using(var s=new OutsideExplorationSession()){s.TryConfigureTraversal(OutsideTraversalProfile.ValidationWall(true));s.TryInitializePlayer(()=>new PlayerCharacter(100));var old=s.CaptureRuntime();Assert.AreEqual(0,OutsideTrialRoute.ResolveTraversal(old).FloorGaps.Count);Assert.AreEqual(1,OutsideTrialRoute.ResolveTraversal(null).FloorGaps.Count);Assert.AreEqual(0,s.Core.TraversalProfile.FloorGaps.Count);Assert.AreEqual("28459110E8810EF3EE319D2B63AD770D4E867109CDE631DB865656B0BB069DFB",s.Core.StateDefinitionKey());}
        }
        [Test] public void 試用穴の境界は床を保持しジャンプで越えれば死亡しない()
        {
            using(var s=Void165())using(var v=s.AttachPresentation()){
                for(int i=0;i<5;i++)FallTick164(s,-1);Assert.AreEqual(270000,s.Core.Position);Assert.IsTrue(s.Core.IsGrounded);FallTick164(s,-1,true);for(int i=0;i<80;i++)FallTick164(s,-1);Assert.IsTrue(s.Core.IsGrounded);Assert.IsFalse(s.Core.HasFallenOut);Assert.AreEqual(100,s.Player.CurrentHp);
            }
        }
        [Test] public void 穴を横切って床の下へ入っても上面へ吸着せず下端で停止する()
        {
            using(var s=Void165())using(var v=s.AttachPresentation()){for(int i=0;i<100&&!s.Player.IsDead;i++)FallTick164(s,-1,false,i==0);Assert.IsTrue(s.Core.HasFallenOut);long x=s.Core.Position;for(int i=0;i<10;i++)s.Core.TickFrame(1,true,true,true,true);Assert.AreEqual(x,s.Core.Position);Assert.IsFalse(s.Core.IsGrounded);Assert.AreEqual(-60000,s.Core.Height);}
        }


        [TestCase(false)] [TestCase(true)] public void 外界落下は通常無敵と防御を迂回し追加無敵を発生させない(bool invincible)
        {
            using(var s=Fall164())using(var view=s.AttachPresentation()){s.Player.SetElementResistances(new ElementResistances(100,100,100,100));if(invincible)s.Player.SetInvincible(10000);Land164(s);Assert.AreEqual(95,s.Player.CurrentHp);Assert.AreEqual(invincible,s.Player.IsInvincible);}
        }
        [Test] public void 外界の致死落下は同frame毒があってもHP一で生存させず死亡を一度だけ通知する()
        {
            using(var s=Fall164())using(var view=s.AttachPresentation()){s.Player.SetHp(5);int deaths=0;s.Player.OnDeath+=()=>deaths++;while(s.Core.Height>10000)FallTick164(s);s.Player.ApplyPoison("fixture",new StatusEffect(StatusEffectType.Poison,2000,2,poisonKind:"fixture",poisonIntervalFrames:1),1);Land164(s);Assert.IsTrue(s.Player.IsDead);Assert.AreEqual(0,s.Player.CurrentHp);Assert.AreEqual(1,deaths);}
        }
        [TestCase(false)] [TestCase(true)] public void 外界の壁滑りと壁蹴りはそれまでの落下距離をリセットする(bool kick)
        {
            using(var s=Fall164(420000,true))using(var view=s.AttachPresentation()){
                typeof(OutsideExplorationSession).GetField("fallPeak",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(s,20L*60000);
                if(kick){FallTick164(s,1,true);Assert.IsTrue(s.Core.IsWallKicking);}else{FallTick164(s,1);FallTick164(s,1);Assert.IsTrue(s.Core.IsWallSliding);for(int n=0;n<40;n++)FallTick164(s,1);}
                // 蹴り後は次frameにボタンを離す。新頂点7.56worldは安全高度10world以下。旧20world分は加算しない。
                Land164(s);Assert.AreEqual(100,s.Player.CurrentHp);Assert.IsFalse(s.IsLandingLocked);
            }
        }
        [Test] public void 外界硬直は表示閉鎖中に進まず回復地点でのみ初期化する()
        {
            using(var s=Fall164()){using(var view=s.AttachPresentation())Land164(s);long frame=s.Core.Frame;Assert.IsFalse(s.AdvancePlayerFrame());Assert.AreEqual(frame,s.Core.Frame);Assert.AreEqual(12,s.LandingFramesRemaining);using(var v=s.AttachPresentation()){FallTick164(s);Assert.AreEqual(11,s.LandingFramesRemaining);}s.RecoverOutside(OutsideTrialRoute.RecoveryPointId);Assert.IsFalse(s.IsLandingLocked);Assert.AreEqual(100,s.Player.CurrentHp);Assert.IsTrue(s.Core.IsGrounded);}
        }

        [TestCase(false)] [TestCase(true)] public void 外界落下の保存失敗は現個体を変えず同じ計画の再試行と冷起動で二重ダメージを生まない(bool landed)
        {
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"fall164-"+Guid.NewGuid().ToString("N"));try{using(var s=Fall164()){
                using(var v=s.AttachPresentation()){if(landed)Land164(s);else for(int i=0;i<10;i++)FallTick164(s);}
                var runtime=s.CaptureRuntime();var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;var plan=new ClearReturnProfile{Revision=1,CommitId=Guid.NewGuid().ToString("N"),OutsidePlayerSave=actor,OutsideRuntimeSave=runtime,OutsideItemState=new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=runtime.Key()}};int hp=s.Player.CurrentHp;long frame=s.Core.Frame;var io=new Action159Io();var store=new Olca.Unity.ClearReturnFileStore(dir,io);Assert.IsFalse(store.TryWrite(0,plan,out _));Assert.IsFalse(System.IO.File.Exists(store.ActivePath));Assert.AreEqual(hp,s.Player.CurrentHp);Assert.AreEqual(frame,s.Core.Frame);io.Fail=false;Assert.IsTrue(store.TryWrite(0,plan,out var error),error);var bytes=System.IO.File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryWrite(0,plan,out _));CollectionAssert.AreEqual(bytes,System.IO.File.ReadAllBytes(store.ActivePath));var loaded=store.Read(out error);using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(loaded.OutsidePlayerSave,loaded.OutsideRuntimeSave,null,null,s.Core.TraversalProfile);using(var v=cold.AttachPresentation()){if(!landed)Land164(cold);else FallTick164(cold);Assert.AreEqual(95,cold.Player.CurrentHp);}}
            }}finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
        }
        [TestCase(0)] [TestCase(1)] public void 外界落下の頂点上限と硬直期限の不正保存を拒否する(int mode)
        {
            using(var s=Fall164()){var data=s.CaptureRuntime();var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;if(mode==0)data.Fall.Peak=long.MaxValue;else data.Fall.LockedUntil=100;var old=s.Player;Assert.Throws<ArgumentException>(()=>s.RestoreSavedState(actor,data,null,null,s.Core.TraversalProfile));Assert.AreSame(old,s.Player);}
        }
        [TestCase(390000L,100,0)] [TestCase(450000L,100,0)] [TestCase(600000L,100,0)]
        [TestCase(605999L,100,0)] [TestCase(606000L,100,1)]
        [TestCase(630000L,100,5)] [TestCase(660000L,101,10)] [TestCase(long.MaxValue,int.MaxValue,int.MaxValue)]
        public void 外界落下は安全高度超過分を最大HP比で切り捨て最低一補正しない(long distance,int hp,int expected)
        {Assert.AreEqual(expected,OutsideFallRules.Damage(distance,hp));}
        [TestCase(1)] [TestCase(15)] [TestCase(29)] [TestCase(40)]
        public void 平地の通常二段ジャンプは押し直す時点によらず落下ダメージと硬直を発生させない(int secondAt)
        {
            using(var s=new OutsideExplorationSession()){
                Assert.IsTrue(s.TryConfigureTraversal(OutsideTraversalProfile.ValidationDoubleJump));s.TryInitializePlayer(()=>new PlayerCharacter(100));
                using(var lease=s.AttachPresentation()){
                    s.Core.TickFrame(0,true,true);s.AdvancePlayerFrame();
                    for(int n=0;n<secondAt;n++){s.Core.TickFrame(0,jumpHeld:true);s.AdvancePlayerFrame();}
                    s.Core.TickFrame(0);s.AdvancePlayerFrame();s.Core.TickFrame(0,true,true);s.AdvancePlayerFrame();Assert.IsTrue(s.Core.AirJumpUsed);
                    long peak=s.Core.Height;for(int n=0;n<200&&!s.Core.IsGrounded;n++){s.Core.TickFrame(0,jumpHeld:true);s.AdvancePlayerFrame();peak=Math.Max(peak,s.Core.Height);}
                    Assert.IsTrue(s.Core.IsGrounded);Assert.AreEqual(100,s.Player.CurrentHp);Assert.IsFalse(s.IsLandingLocked);Assert.LessOrEqual(peak,372000L);
                }
            }
        }
        private static OutsideExplorationSession Fall164(long height=630000,bool wall=false)
        {
            var s=new OutsideExplorationSession();s.TryConfigureTraversal(OutsideTraversalProfile.ValidationWall(wall));var state=s.Core.CaptureState();if(wall)state.Position=24*60000-31200;state.Height=height;state.SupportId=null;state.Velocity=0;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{state});s.TryInitializePlayer(()=>new PlayerCharacter(100));return s;
        }
        private static void FallTick164(OutsideExplorationSession s,float horizontal=0,bool jump=false,bool dash=false)
        {s.Core.TickFrame(horizontal,jump,jump,dash,dash,s.IsLandingLockedForNextFrame);s.AdvancePlayerFrame();}
        private static void Land164(OutsideExplorationSession s)
        {for(int i=0;i<200&&!s.Core.IsGrounded;i++)FallTick164(s);Assert.IsTrue(s.Core.IsGrounded);}
        [TestCase(420000L,100,0)] [TestCase(600000L,100,0)] [TestCase(605999L,100,0)] [TestCase(630000L,95,12)]
        public void 外界落下は接地で一度だけ集計し正ダメージだけ十二フレーム拘束する(long height,int hp,int locked)
        {
            using(var s=Fall164(height))using(var view=s.AttachPresentation()){
                Land164(s);Assert.AreEqual(hp,s.Player.CurrentHp);Assert.AreEqual(locked,s.LandingFramesRemaining);
                long x=s.Core.Position;if(locked==0)return;for(int i=1;i<12;i++){FallTick164(s,1,true,true);Assert.AreEqual(x,s.Core.Position);Assert.IsTrue(s.Core.IsGrounded);Assert.IsFalse(s.Core.IsDashing);Assert.AreEqual(hp,s.Player.CurrentHp);if(locked>0)Assert.IsFalse(s.CanPerformAttack);else break;}
                if(locked>0){FallTick164(s,1,true,true);Assert.Greater(s.Core.Position,x);Assert.IsTrue(s.Core.IsGrounded);Assert.IsFalse(s.Core.IsDashing);Assert.IsTrue(s.CanPerformAttack);}
            }
        }
        [TestCase(false)] [TestCase(true)] public void 外界落下の空中履歴と着地硬直は保存復元し同じダメージを再適用しない(bool landed)
        {
            using(var s=Fall164()){
                using(var view=s.AttachPresentation()){if(landed)Land164(s);else for(int i=0;i<10;i++)FallTick164(s);}
                var runtime=s.CaptureRuntime();var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                var json=PortableCheckpointJson.Serialize(runtime);var copy=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(json);Assert.AreEqual(runtime.Key(),copy.Key());
                using(var cold=new OutsideExplorationSession()){Assert.IsTrue(cold.RestoreSavedState(actor,copy,null,null,s.Core.TraversalProfile));using(var view=cold.AttachPresentation()){
                    Assert.AreEqual(s.LandingFramesRemaining,cold.LandingFramesRemaining);if(!landed)Land164(cold);else FallTick164(cold);Assert.AreEqual(95,cold.Player.CurrentHp);
                }}
            }
        }
        [Test] public void 外界の旧空中保存は未知の頂点を創作せず復元高度から追跡し地上旧hashを変えない()
        {
            using(var s=Fall164()){
                using(var v=s.AttachPresentation())for(int i=0;i<25;i++)FallTick164(s);
                var data=s.CaptureRuntime();data.Fall=null;var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;
                using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(actor,data,null,null,s.Core.TraversalProfile);using(var v=cold.AttachPresentation()){Land164(cold);Assert.AreEqual(100,cold.Player.CurrentHp);}}
            }
            using(var s=new OutsideExplorationSession()){s.TryInitializePlayer(()=>new PlayerCharacter(100));var data=s.CaptureRuntime();Assert.IsNull(data.Fall);Assert.IsFalse(System.Text.Encoding.UTF8.GetString(PortableCheckpointJson.Serialize(data)).Contains("Fall"));Assert.AreEqual(s.Core.StateDefinitionKey(),data.Core.DefinitionKey);}
        }
        [Test] public void 外界の不正落下保存は旧個体と時計を部分置換しない()
        {
            using(var s=Fall164()){var data=s.CaptureRuntime();var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=data.Id;data.Fall.Peak=-1;var old=s.Player;Assert.Throws<ArgumentException>(()=>s.RestoreSavedState(actor,data,null,null,s.Core.TraversalProfile));Assert.AreSame(old,s.Player);Assert.AreEqual(0,s.Core.Frame);}
        }


        [TestCase(ExceedLevel.Lv1,170,1,45)] [TestCase(ExceedLevel.Lv1,190,-1,45)] [TestCase(ExceedLevel.Lv2,170,1,60)] [TestCase(ExceedLevel.Lv2,190,-1,60)] public void 登録済み上位ソードは元定義の威力と個体を保って一度だけ命中する(ExceedLevel level,int x,int facing,int power){using(var s=Sword161(x,facing,level:level))using(var lease=s.AttachPresentation()){var c=s.Cards.SelectedCard;string hash=CollectionDisplay.DefinitionHash(c);long rev=s.Cards.HandRevision;Assert.AreEqual(power,c.GetFinalPower());Assert.IsTrue(s.TryUseSelectedCard(c,rev,out _));Assert.AreEqual(120-power,s.TrialTarget.CurrentHp);Assert.AreEqual(hash,CollectionDisplay.DefinitionHash(c));Assert.AreEqual(rev+1,s.Cards.HandRevision);Assert.IsFalse(s.TryUseSelectedCard(c,rev,out _));for(int n=0;n<20;n++)Tick160(s,false);Assert.AreEqual(120-power,s.TrialTarget.CurrentHp);}}
        [TestCase(ExceedLevel.Lv1)] [TestCase(ExceedLevel.Lv2)] public void 上位ソードの空中と不足コストと背面は既存の試用契約を維持する(ExceedLevel level){using(var s=Sword161(190,1,level:level))using(var lease=s.AttachPresentation()){var c=s.Cards.SelectedCard;Assert.IsTrue(s.TryUseSelectedCard(c,s.Cards.HandRevision,out _));Assert.AreEqual(120,s.TrialTarget.CurrentHp);}using(var s=Sword161(level:level))using(var lease=s.AttachPresentation()){s.Core.TickFrame(0,true,true);long rev=s.Cards.HandRevision;int power=s.Cards.SelectedCard.GetFinalPower();Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,rev,out _));Assert.AreEqual(rev+1,s.Cards.HandRevision);Assert.AreEqual(120-power,s.TrialTarget.CurrentHp);}using(var s=Sword161(level:level))using(var lease=s.AttachPresentation()){Assert.IsTrue(s.Core.CardGauge.TrySpend(100));long rev=s.Cards.HandRevision;Assert.IsFalse(s.TryUseSelectedCard(s.Cards.SelectedCard,rev,out _));Assert.AreEqual(rev,s.Cards.HandRevision);}}
        [TestCase(ExceedLevel.Lv1,0)] [TestCase(ExceedLevel.Lv1,3)] [TestCase(ExceedLevel.Lv2,0)] [TestCase(ExceedLevel.Lv2,3)] public void 上位ソードの途中保存と失敗再試行と復元は再消費再命中しない(ExceedLevel level,int at){string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"sword163-"+Guid.NewGuid().ToString("N"));try{using(var s=Sword161(startup:3,recovery:8,level:level)){var c=s.Cards.SelectedCard;int power=c.GetFinalPower();long rev=s.Cards.HandRevision;using(var lease=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(c,rev,out _));for(int n=0;n<at;n++)Tick160(s,false);}var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s.Cards);var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),deck).Definitions;var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;var p=new ClearReturnProfile{Revision=1,CommitId=Guid.NewGuid().ToString("N"),OutsidePlayerSave=actor,OutsideRuntimeSave=runtime,OutsideItemState=new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=runtime.Key()}};var io=new Action159Io();var store=new Olca.Unity.ClearReturnFileStore(dir,io);Assert.IsFalse(store.TryWrite(0,p,out _));io.Fail=false;Assert.IsTrue(store.TryWrite(0,p,out _));var bytes=System.IO.File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryWrite(0,p,out _));CollectionAssert.AreEqual(bytes,System.IO.File.ReadAllBytes(store.ActivePath));var read=store.Read(out _);using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(read.OutsidePlayerSave,read.OutsideRuntimeSave,null,defs);using(var lease=cold.AttachPresentation())for(int n=at;n<20;n++)Tick160(cold,false);Assert.AreEqual(120-power,cold.TrialTarget.CurrentHp);Assert.AreEqual(rev+1,cold.Cards.HandRevision);Assert.AreEqual(1,cold.CaptureRuntime(defs).TrialTarget.Hits);}}}finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}}
        [TestCase(ExceedLevel.Lv1)] [TestCase(ExceedLevel.Lv2)] public void 上位ソードも共通六frame予約で通常ソードへ一度だけ繋がる(ExceedLevel level){using(var s=Sword161(startup:3,recovery:8,level:level))using(var lease=s.AttachPresentation()){int power=s.Cards.SelectedCard.GetFinalPower();Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="sword"&&c.ExceedLevel==ExceedLevel.Normal));for(int n=1;n<=20;n++)Tick160(s,n==6);Assert.AreEqual(120-power-30,s.TrialTarget.CurrentHp);Assert.AreEqual(AttackReservationKind.None,s.PendingAttack);}}
        [Test] public void 試用ソードはコスト不足を拒否して標的も手札も変更しない()
        {
            using(var s=Sword161())using(var view=s.AttachPresentation()){var card=s.Cards.SelectedCard;long rev=s.Cards.HandRevision;Assert.IsTrue(s.Core.CardGauge.TrySpend(100));long units=s.Core.CardGauge.CurrentUnits;int remaining=s.Cards.RemainingCount;Assert.IsFalse(s.TryUseSelectedCard(card,rev,out _));Assert.AreEqual(120,s.TrialTarget.CurrentHp);Assert.AreEqual(rev,s.Cards.HandRevision);Assert.AreEqual(remaining,s.Cards.RemainingCount);Assert.AreEqual(units,s.Core.CardGauge.CurrentUnits);Assert.IsNull(s.TrialStrike);}
        }
        [Test] public void 試用ソードは未対応の命中無敵時間を無消費で拒否する()
        {
            using(var s=Sword161())using(var lease=s.AttachPresentation()){var prior=s.Cards.SelectedCard;var card=new Card("sword","ソード",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,30,"明示検証定義",hitInvincibilityMs:100);var deck=new Olca.Application.Battle.SimpleCardFactory().CreateStarterDeck().GetAllCards().Select(c=>c.Id=="sword"?card.Clone():c).ToArray();var blocked=new OutsideExplorationSession();try{blocked.TryInitializePlayer(()=>new PlayerCharacter(100));Assert.IsTrue(blocked.TryInitializeCards(deck,Owned(deck),new SeededBattleRandom(161),out _));for(int n=0;n<100&&!blocked.Cards.Hand.Any(c=>c.Id=="sword");n++)blocked.Cards.Reload();blocked.Cards.TrySelect(blocked.Cards.Hand.ToList().FindIndex(c=>c.Id=="sword"));using(var view=blocked.AttachPresentation()){long revision=blocked.Cards.HandRevision;long gauge=blocked.Core.CardGauge.CurrentUnits;Assert.IsFalse(blocked.TryUseSelectedCard(blocked.Cards.SelectedCard,revision,out _));Assert.AreEqual(revision,blocked.Cards.HandRevision);Assert.AreEqual(gauge,blocked.Core.CardGauge.CurrentUnits);Assert.AreEqual(120,blocked.TrialTarget.CurrentHp);Assert.IsFalse(blocked.TrialTarget.IsInvincible);}}finally{blocked.Dispose();}Assert.AreEqual(0,prior.HitInvincibilityMs);}
        }
        private static OutsideExplorationSession Air237(int kind,int x=170,int facing=1)
        {var s=kind==0?Fire180(x,facing):Sword161(x,facing,startup:3,recovery:8,level:kind==1?ExceedLevel.Lv1:ExceedLevel.Lv2);if(kind==0){for(int i=0;i<1000&&(!s.Cards.Hand.Any(c=>c.Id=="fire_sword")||!s.Cards.Hand.Any(c=>c.Id=="sword"&&c.ExceedLevel==ExceedLevel.Normal));i++)s.Cards.Reload();Assert.IsTrue(s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="fire_sword")));}return s;}
        private static System.Collections.Generic.IEnumerable<TestCaseData> Air237Cases(){for(int kind=0;kind<3;kind++)foreach(var row in new[]{(X:170,Facing:1,Height:0L,Hit:true,Second:false),(X:170,Facing:1,Height:90000L,Hit:true,Second:false),(X:170,Facing:1,Height:90001L,Hit:false,Second:false),(X:190,Facing:-1,Height:90000L,Hit:true,Second:false),(X:190,Facing:1,Height:0L,Hit:false,Second:true)})yield return new TestCaseData(kind,row.X,row.Facing,row.Height,row.Hit,row.Second);}
        [TestCaseSource(nameof(Air237Cases))] public void 明示空中ソード三種は発動frameの高さと向きで判定し一度だけ消費命中する(int kind,int x,int facing,long height,bool hit,bool secondHit)
        {
            using(var s=Air237(kind,x,facing))using(var lease=s.AttachPresentation()){s.Core.TickFrame(0,true,true);s.AdvancePlayerFrame();var c=s.Cards.SelectedCard;int power=c.GetFinalPower();ElementType? observed=null;s.TrialTarget.OnDamageObserved+=notice=>observed=notice.Element;string hash=CollectionDisplay.DefinitionHash(c);long revision=s.Cards.HandRevision,gauge=s.Core.CardGauge.CurrentUnits;Assert.IsTrue(s.TryUseSelectedCard(c,revision,out var error),error);Assert.AreEqual(gauge-c.GetFinalCost()*60,s.Core.CardGauge.CurrentUnits);for(int i=0;i<2;i++)Tick160(s,false);Assert.AreEqual(120,s.TrialTarget.CurrentHp);s.Core.TickFrame(0);var state=s.Core.CaptureState();state.Height=height;state.SupportId=height==0?"floor":null;state.Velocity=0;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{state});s.AdvancePlayerFrame();Assert.AreEqual(hit?120-power:120,s.TrialTarget.CurrentHp);Assert.AreEqual(secondHit?120-power:120,s.SecondTrialTarget.CurrentHp);Assert.AreEqual(hit||secondHit,s.TrialStrike.Hit);Assert.AreEqual(hit?(ElementType?)c.GetFinalElement():null,observed);Assert.AreEqual(height,s.TrialStrike.Y);for(int i=0;i<10;i++)s.AdvancePlayerFrame();Assert.AreEqual(hit?120-power:120,s.TrialTarget.CurrentHp);Assert.AreEqual(revision+1,s.Cards.HandRevision);Assert.AreEqual(hash,CollectionDisplay.DefinitionHash(c));}
        }
        [TestCase(0)][TestCase(1)][TestCase(2)] public void 明示空中ソード三種は停止中に進まず未使用と同じ落下と着地を保つ(int kind)
        {
            using(var s=Air237(kind))using(var control=Air237(kind))using(var a=s.AttachPresentation())using(var b=control.AttachPresentation()){int power=s.Cards.SelectedCard.GetFinalPower();for(int i=0;i<120;i++){foreach(var model in new[]{s,control}){model.Core.TickFrame(0,i==0,i<8);model.AdvancePlayerFrame();}if(i==1){Assert.IsFalse(s.Core.IsGrounded);Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out var error),error);long frame=s.Core.Frame;for(int j=0;j<20;j++)s.AdvancePlayerFrame();Assert.AreEqual(frame,s.Core.Frame);Assert.AreEqual(120,s.TrialTarget.CurrentHp);}Assert.AreEqual(control.Core.Height,s.Core.Height);Assert.AreEqual(control.Core.VerticalVelocity,s.Core.VerticalVelocity);}Assert.IsTrue(s.Core.IsGrounded);Assert.AreEqual(120-power,s.TrialTarget.CurrentHp);}
        }
        [TestCase(0,0)][TestCase(0,3)][TestCase(1,0)][TestCase(1,3)][TestCase(2,0)][TestCase(2,3)] public void 明示空中ソード三種は前隙と発動済みの失敗再試行coldで再消費再命中しない(int kind,int at)
        {
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"air237-"+Guid.NewGuid().ToString("N"));try{using(var s=Air237(kind)){long revision=s.Cards.HandRevision;int power=s.Cards.SelectedCard.GetFinalPower();using(var lease=s.AttachPresentation()){s.Core.TickFrame(0,true,true);s.AdvancePlayerFrame();Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,revision,out _));for(int i=0;i<at;i++)Tick160(s,false);}var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s.Cards);var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),deck).Definitions;var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;var profile=new ClearReturnProfile{Revision=1,CommitId=Guid.NewGuid().ToString("N"),OutsidePlayerSave=actor,OutsideRuntimeSave=runtime,OutsideItemState=new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=runtime.Key()}};var io=new Action159Io();var store=new Olca.Unity.ClearReturnFileStore(dir,io);Assert.IsFalse(store.TryWrite(0,profile,out _));io.Fail=false;Assert.IsTrue(store.TryWrite(0,profile,out _));var bytes=System.IO.File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryWrite(0,profile,out _));CollectionAssert.AreEqual(bytes,System.IO.File.ReadAllBytes(store.ActivePath));var read=store.Read(out _);using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(read.OutsidePlayerSave,read.OutsideRuntimeSave,null,defs);using(var lease=cold.AttachPresentation())for(int i=at;i<25;i++)Tick160(cold,false);Assert.AreEqual(120-power,cold.TrialTarget.CurrentHp);Assert.AreEqual(revision+1,cold.Cards.HandRevision);Assert.AreEqual(1,cold.CaptureRuntime(defs).TrialTarget.Hits);}}}finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
        }
        [TestCase(0)][TestCase(1)][TestCase(2)] public void 明示空中ソード三種も六frame予約で通常ソードへ一度だけ繋がる(int kind)
        {using(var s=Air237(kind))using(var lease=s.AttachPresentation()){s.Core.TickFrame(0,true,true);s.AdvancePlayerFrame();int power=s.Cards.SelectedCard.GetFinalPower();Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="sword"&&c.ExceedLevel==ExceedLevel.Normal));for(int i=1;i<=25;i++)Tick160(s,i==6);Assert.AreEqual(120-power-30,s.TrialTarget.CurrentHp);Assert.AreEqual(AttackReservationKind.None,s.PendingAttack);}}
        private static OutsideExplorationSession Fire180(int tenths=170,int facing=1)
        {
            var s=new OutsideExplorationSession();s.TryInitializePlayer(()=>new PlayerCharacter(100));var f=new Olca.Application.Battle.SimpleCardFactory(cardTimings:new System.Collections.Generic.Dictionary<string,PlayerAttackTiming>{{"fire_sword",new PlayerAttackTiming(3,8)}});var cards=f.CreateStarterDeck().GetAllCards().ToArray();cards[Array.FindIndex(cards,c=>c.Id=="sword")]=f.CreateById("fire_sword");Assert.IsTrue(s.TryInitializeCards(cards,Owned(cards),new SeededBattleRandom(180),out _));for(int n=0;n<1000&&!s.Cards.Hand.Any(c=>c.Id=="fire_sword");n++)s.Cards.Reload();s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="fire_sword"));long x=tenths*6000L+(facing<0?6000:0);while(s.Core.Position<x)s.Core.TickFrame(1);if(facing<0)s.Core.TickFrame(-1);return s;
        }
        [TestCase(164,1,false)] [TestCase(165,1,true)] [TestCase(170,1,true)] [TestCase(190,-1,true)] [TestCase(190,1,false)]
        public void ファイアソードは実定義と暫定範囲と前隙を保ち一度だけ命中する(int x,int facing,bool hit)
        {using(var s=Fire180(x,facing))using(var lease=s.AttachPresentation()){var c=s.Cards.SelectedCard;string hash=CollectionDisplay.DefinitionHash(c);long rev=s.Cards.HandRevision,gauge=s.Core.CardGauge.CurrentUnits;int remain=s.Cards.RemainingCount;ElementType? observed=null;s.TrialTarget.OnDamageObserved+=notice=>observed=notice.Element;Assert.AreEqual(ElementType.Fire,c.GetFinalElement());Assert.AreEqual(60,c.GetFinalPower());Assert.AreEqual(2,c.GetFinalCost());Assert.IsTrue(s.TryUseSelectedCard(c,rev,out _));Assert.AreEqual(gauge-120,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(rev+1,s.Cards.HandRevision);Assert.AreEqual(remain-1,s.Cards.RemainingCount);for(int paused=0;paused<20;paused++)s.AdvancePlayerFrame();Assert.AreEqual(120,s.TrialTarget.CurrentHp);for(int i=0;i<2;i++)Tick160(s,false);Assert.AreEqual(120,s.TrialTarget.CurrentHp);Tick160(s,false);Assert.AreEqual(hit?60:120,s.TrialTarget.CurrentHp);Assert.AreEqual(hit?(ElementType?)ElementType.Fire:null,observed);for(int i=0;i<20;i++)Tick160(s,false);Assert.AreEqual(hit?60:120,s.TrialTarget.CurrentHp);Assert.AreEqual(hash,CollectionDisplay.DefinitionHash(c));}}
        [TestCase(false)] public void ファイアソードのコスト不足は無消費で拒否する(bool air)
        {using(var s=Fire180())using(var lease=s.AttachPresentation()){if(air)s.Core.TickFrame(0,true,true);else s.Core.CardGauge.TrySpend(100);long rev=s.Cards.HandRevision,gauge=s.Core.CardGauge.CurrentUnits;Assert.IsFalse(s.TryUseSelectedCard(s.Cards.SelectedCard,rev,out _));Assert.AreEqual(rev,s.Cards.HandRevision);Assert.AreEqual(gauge,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(120,s.TrialTarget.CurrentHp);}}
        [TestCase(0)] [TestCase(3)] public void ファイアソードの前隙と命中済みを復元して二重消費と再命中を防ぐ(int at)
        {using(var s=Fire180()){using(var lease=s.AttachPresentation()){Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));for(int i=0;i<at;i++)Tick160(s,false);}var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s.Cards);var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),deck).Definitions;var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(actor,runtime,null,defs);using(var lease=cold.AttachPresentation()){long rev=cold.Cards.HandRevision;for(int i=at;i<20;i++)Tick160(cold,false);Assert.AreEqual(rev,cold.Cards.HandRevision);Assert.AreEqual(60,cold.TrialTarget.CurrentHp);lease.Dispose();Assert.AreEqual(1,cold.CaptureRuntime(defs).TrialTarget.Hits);}}}}

        [TestCase(170,1,1,true)] [TestCase(190,-1,1,true)] [TestCase(170,1,90000,true)] [TestCase(190,-1,90000,true)] [TestCase(170,1,90001,false)] [TestCase(190,-1,90001,false)]
        public void 空中通常ソードは試用縦境界と左右を守り一度だけ命中する(int x,int facing,long height,bool hit)
        {using(var s=Sword161(x,facing))using(var view=s.AttachPresentation()){var state=s.Core.CaptureState();state.Height=height;state.SupportId=null;state.Velocity=0;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{state});long rev=s.Cards.HandRevision;Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,rev,out _));Assert.AreEqual(hit?90:120,s.TrialTarget.CurrentHp);Assert.AreEqual(hit,s.TrialStrike.Hit);Assert.AreEqual(height,s.TrialStrike.Y);Assert.AreEqual(rev+1,s.Cards.HandRevision);Assert.IsFalse(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));Assert.AreEqual(hit?90:120,s.TrialTarget.CurrentHp);}}
        [Test] public void 空中通常ソードは落下を停止せず未使用と同じ軌道で着地する()
        {using(var s=Sword161())using(var control=Sword161())using(var a=s.AttachPresentation())using(var b=control.AttachPresentation()){for(int i=0;i<120;i++){foreach(var model in new[]{s,control}){model.Core.TickFrame(0,i==0,i<8);model.AdvancePlayerFrame();}if(i==1){Assert.IsFalse(s.Core.IsGrounded);Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));}Assert.AreEqual(control.Core.Height,s.Core.Height);Assert.AreEqual(control.Core.VerticalVelocity,s.Core.VerticalVelocity);}Assert.IsTrue(s.Core.IsGrounded);Assert.AreEqual(90,s.TrialTarget.CurrentHp);}}
        [TestCase(1,0)] [TestCase(-1,0)] [TestCase(1,3)] [TestCase(-1,3)]
        public void 壁ずりからの通常ソードは壁と反対を向いて開始する(int side,int startup)
        {
            using(var s=new OutsideExplorationSession()){
                Assert.IsTrue(s.TryConfigureTraversal(OutsideTraversalProfile.ValidationWall(true)));
                s.TryInitializePlayer(()=>new PlayerCharacter(100));
                var f=new Olca.Application.Battle.SimpleCardFactory(cardTimings:new System.Collections.Generic.Dictionary<string,PlayerAttackTiming>{{"sword",new PlayerAttackTiming(startup,8)}});
                var cards=f.CreateStarterDeck().GetAllCards().ToArray();Assert.IsTrue(s.TryInitializeCards(cards,Owned(cards),new SeededBattleRandom(191),out _));
                while(!s.Cards.Hand.Any(c=>c.Id=="sword"))s.Cards.Reload();s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="sword"));
                var state=s.Core.CaptureState();state.Position=24*60000-side*31200;state.Height=60000;state.Velocity=-1800;state.SupportId=null;state.Frame=100;state.Facing=side;typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s.Core,new object[]{state});
                using(var lease=s.AttachPresentation()){
                    s.Core.TickFrame(side);s.AdvancePlayerFrame();Assert.IsTrue(s.Core.IsWallSliding);Assert.AreEqual(side,s.Core.WallContactDirection);
                    long x=s.Core.Position,revision=s.Cards.HandRevision;
                    Assert.IsFalse(s.TryUseSelectedCard(null,revision,out _));Assert.AreEqual(side,s.Core.Facing);Assert.AreEqual(revision,s.Cards.HandRevision);
                    s.Core.TickFrame(side);s.AdvancePlayerFrame();Assert.IsTrue(s.Core.CardGauge.TrySpend(100));
                    Assert.IsFalse(s.TryUseSelectedCard(s.Cards.SelectedCard,revision,out _));Assert.AreEqual(side,s.Core.Facing);Assert.AreEqual(revision,s.Cards.HandRevision);
                    s.Core.CardGauge.RestoreFull();s.Core.TickFrame(side);s.AdvancePlayerFrame();
                    Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,revision,out var error),error);
                    Assert.AreEqual(-side,s.Core.Facing);Assert.AreEqual(x,s.Core.Position);Assert.AreEqual(revision+1,s.Cards.HandRevision);
                    if(startup>0){
                        var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s.Cards);
                        var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),deck).Definitions;
                        lease.Dispose();var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                        var bytes=PortableCheckpointJson.Serialize(runtime);var restored=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(bytes);Assert.AreEqual(runtime.Key(),restored.Key());
                        using(var cold=new OutsideExplorationSession()){
                            Assert.IsTrue(cold.RestoreSavedState(actor,restored,null,defs,OutsideTraversalProfile.ValidationWall(true)));
                            using(var coldLease=cold.AttachPresentation()){
                                Assert.AreEqual(-side,cold.Core.Facing);Assert.AreEqual(revision+1,cold.Cards.HandRevision);
                                for(int n=0;n<startup;n++){cold.Core.TickFrame(0);cold.AdvancePlayerFrame();}
                                Assert.AreEqual(-side,cold.TrialStrike.Facing);Assert.AreEqual(revision+1,cold.Cards.HandRevision);
                            }
                        }
                    }
                    var resumed=startup>0?s.AttachPresentation():null;
                    try{
                        for(int n=0;n<startup+8;n++){s.Core.TickFrame(0);s.AdvancePlayerFrame();}
                        Assert.AreEqual(-side,s.TrialStrike.Facing);Assert.IsFalse(s.IsAttacking);
                        s.Core.TickFrame(side);Assert.AreEqual(side,s.Core.Facing);
                    }finally{resumed?.Dispose();}
                }
            }
        }

        private static OutsideExplorationSession Sword161(int tenths=170,int facing=1,int startup=0,int recovery=0,ExceedLevel level=ExceedLevel.Normal,int stagger=0)
        {
            var s=new OutsideExplorationSession();s.TryInitializePlayer(()=>new PlayerCharacter(100,staggerDurationFrames:stagger));var factory=new Olca.Application.Battle.SimpleCardFactory(cardTimings:new System.Collections.Generic.Dictionary<string,PlayerAttackTiming>{{"sword",new PlayerAttackTiming(startup,recovery)}});var source=factory.CreateStarterDeck().GetAllCards().ToArray();if(level!=ExceedLevel.Normal){int index=Array.FindIndex(source,c=>c.Id=="sword");source[index]=factory.CreateExceeded(source[index],level);}Assert.IsTrue(s.TryInitializeCards(source,Owned(source),new SeededBattleRandom(161),out _));for(int n=0;n<1000&&(s.Cards.Hand.Count(c=>c.Id=="sword")<2||!s.Cards.Hand.Any(c=>c.Id=="sword"&&c.ExceedLevel==level));n++)s.Cards.Reload();Assert.GreaterOrEqual(s.Cards.Hand.Count(c=>c.Id=="sword"),2);s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="sword"&&c.ExceedLevel==level));long x=tenths*6000L+(facing<0?6000:0);while(s.Core.Position<x)s.Core.TickFrame(1);if(facing<0)s.Core.TickFrame(-1);Assert.AreEqual(tenths*6000L,s.Core.Position);return s;
        }
        [TestCase(164,1,false,false)] [TestCase(165,1,true,false)] [TestCase(170,1,true,false)] [TestCase(180,1,true,false)] [TestCase(185,1,false,true)] [TestCase(190,-1,true,false)] [TestCase(196,-1,false,true)] public void 試用ソードは向きと暫定一点範囲を判定し実カード威力を一度だけ与える(int x,int facing,bool hit,bool secondHit)
        {
            using(var s=Sword161(x,facing))using(var view=s.AttachPresentation()){var card=s.Cards.SelectedCard;long rev=s.Cards.HandRevision;int count=0;s.TrialTarget.OnCombatFeedback+=e=>{if(e.Kind==CombatFeedbackKind.Damage)count++;};Assert.IsTrue(s.TryUseSelectedCard(card,rev,out _));Assert.AreEqual(hit?90:120,s.TrialTarget.CurrentHp);Assert.AreEqual(secondHit?90:120,s.SecondTrialTarget.CurrentHp);Assert.AreEqual(hit||secondHit,s.TrialStrike.Hit);Assert.AreEqual(rev+1,s.Cards.HandRevision);Assert.IsFalse(s.TryUseSelectedCard(card,rev,out _));for(int n=0;n<20;n++){s.Core.TickFrame(0);s.AdvancePlayerFrame();}Assert.AreEqual(hit?90:120,s.TrialTarget.CurrentHp);Assert.AreEqual(hit?1:0,count);Assert.AreEqual(100,s.Player.CurrentHp);}
        }
        [TestCase(0,false)] [TestCase(3,false)] [TestCase(6,false)] [TestCase(0,true)] [TestCase(3,true)] [TestCase(6,true)] public void 試用ソードの前隙と命中済みは保存失敗再試行と冷起動で再命中しない(int at,bool air)
        {
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"sword161-"+Guid.NewGuid().ToString("N"));try{using(var s=Sword161(startup:3,recovery:8)){var view=s.AttachPresentation();if(air){s.Core.TickFrame(0,true,true);s.AdvancePlayerFrame();}Assert.IsTrue(s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));for(int n=0;n<at;n++){s.Core.TickFrame(0);s.AdvancePlayerFrame();}view.Dispose();var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s.Cards);var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),deck).Definitions;var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;Assert.AreEqual(at<3?null:(int?)90,runtime.TrialTarget?.Hp);var plan=new ClearReturnProfile{Revision=1,CommitId=Guid.NewGuid().ToString("N"),OutsidePlayerSave=actor,OutsideRuntimeSave=runtime,OutsideItemState=new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=runtime.Key()}};var io=new Action159Io();var store=new Olca.Unity.ClearReturnFileStore(dir,io);Assert.IsFalse(store.TryWrite(0,plan,out _));Assert.IsFalse(System.IO.File.Exists(store.ActivePath));io.Fail=false;Assert.IsTrue(store.TryWrite(0,plan,out var error),error);var bytes=System.IO.File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryWrite(0,plan,out _));CollectionAssert.AreEqual(bytes,System.IO.File.ReadAllBytes(store.ActivePath));var loaded=store.Read(out error);using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(loaded.OutsidePlayerSave,loaded.OutsideRuntimeSave,null,defs);using(var lease=cold.AttachPresentation()){for(int n=at;n<20;n++){cold.Core.TickFrame(0);cold.AdvancePlayerFrame();cold.ProcessCardUseInput(false,false,false,0,0,out _);}Assert.AreEqual(90,cold.TrialTarget.CurrentHp);}Assert.AreEqual(1,cold.CaptureRuntime(defs).TrialTarget.Hits);}}}finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
        }
        [Test] public void 試用ソードは既存六frame予約で二枚だけ発動し撃破後は報酬や自動保存を作らない()
        {
            using(var s=Sword161(startup:3,recovery:8))using(var lease=s.AttachPresentation()){s.TryUseSelectedCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _);s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="sword"));long rev=s.Cards.HandRevision;for(int n=1;n<=20;n++)Tick160(s,n==6);Assert.AreEqual(60,s.TrialTarget.CurrentHp);Assert.AreEqual(rev+1,s.Cards.HandRevision);Assert.AreEqual(AttackReservationKind.None,s.PendingAttack);}
        }
        [Test] public void 試用標的は撃破を保持し回復地点で再生するが新規保存へ強制追加しない()
        {
            using(var s=Sword161()){var view=s.AttachPresentation();var before=s.TrialTarget;Assert.AreEqual(120,before.CurrentHp);before.TakeDamage(120,ElementType.None);view.Dispose();var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s.Cards);var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),deck).Definitions;var runtime=s.CaptureRuntime(defs);Assert.AreEqual(0,runtime.TrialTarget.Hp);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(actor,runtime,null,defs);Assert.IsTrue(cold.TrialTarget.IsDead);}var recovery=OutsideTrialRoute.RecoveryPointId; s.RecoverOutside(recovery);Assert.AreEqual(120,s.TrialTarget.CurrentHp);Assert.AreNotSame(before,s.TrialTarget);Assert.IsNull(s.CaptureRuntime(defs).TrialTarget);}
        }
        [TestCase(-1)] [TestCase(121)] public void 不正な試用標的保存は旧個体とHPを変更せず拒否する(int hp)
        {
            using(var s=Sword161()){var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s.Cards);var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),deck).Definitions;var runtime=s.CaptureRuntime(defs);runtime.TrialTarget=new OutsideTrialTargetData{Hp=hp};var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;var before=s.TrialTarget;Assert.Throws<ArgumentException>(()=>s.RestoreSavedState(actor,runtime,null,defs));Assert.AreSame(before,s.TrialTarget);Assert.AreEqual(120,before.CurrentHp);}
        }
        [TestCase(2)] [TestCase(6)] public void 探索の予約入力は保存せず失敗再試行と冷起動で二枚目を重複消費しない(int at)
        {
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"buffer160-"+Guid.NewGuid().ToString("N"));try{using(var s=Buffer160()){var lease=s.AttachPresentation();Start160(s);long rev=s.Cards.HandRevision;for(int n=1;n<=at;n++)Tick160(s,n==at);Assert.AreEqual(AttackReservationKind.Card,s.PendingAttack);lease.Dispose();Assert.AreEqual(AttackReservationKind.None,s.PendingAttack);var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s.Cards);var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),deck).Definitions;var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;var plan=new ClearReturnProfile{Revision=1,CommitId=Guid.NewGuid().ToString("N"),OutsideRuntimeSave=runtime,OutsidePlayerSave=actor,OutsideItemState=new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=runtime.Key()}};var io=new Action159Io();var store=new Olca.Unity.ClearReturnFileStore(dir,io);Assert.IsFalse(store.TryWrite(0,plan,out _));Assert.IsFalse(System.IO.File.Exists(store.ActivePath));io.Fail=false;Assert.IsTrue(store.TryWrite(0,plan,out var error),error);var bytes=System.IO.File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryWrite(0,plan,out _));CollectionAssert.AreEqual(bytes,System.IO.File.ReadAllBytes(store.ActivePath));var loaded=store.Read(out error);using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(loaded.OutsidePlayerSave,loaded.OutsideRuntimeSave,null,defs);using(var view=cold.AttachPresentation()){Assert.AreEqual(AttackReservationKind.None,cold.PendingAttack);for(int n=at;n<20;n++)Tick160(cold);Assert.AreEqual(30,cold.Player.CurrentHp);Assert.AreEqual(rev,cold.Cards.HandRevision);}}}}finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
        }
        [TestCase(false)] [TestCase(true)] public void 探索の後隙キャンセルで次カード消費を拒否しても旧後隙を消さない(bool pending)
        {
            using(var s=Buffer160(2))using(var view=s.AttachPresentation()){Start160(s);typeof(OutsideExplorationCards).GetProperty("HandRevision").SetValue(s.Cards,long.MaxValue);for(int n=1;n<=5;n++)Tick160(s,pending?n==1:n==5);Assert.IsTrue(s.IsAttacking);Assert.AreEqual(0,s.AttackState.StartedAt);Assert.AreEqual(8,s.AttackState.RecoveryFrames);Assert.AreEqual(long.MaxValue,s.Cards.HandRevision);for(int n=6;n<11;n++){Tick160(s);Assert.IsTrue(s.IsAttacking);}Tick160(s);Assert.IsFalse(s.IsAttacking);Assert.AreEqual(30,s.Player.CurrentHp);}
        }
        private static OutsideExplorationSession Buffer160(int? cancel=null)
        {
            var s=new OutsideExplorationSession();s.TryInitializePlayer(()=>new PlayerCharacter(100,staggerDurationFrames:2));var source=new Olca.Application.Battle.SimpleCardFactory(cardTimings:new System.Collections.Generic.Dictionary<string,PlayerAttackTiming>{{"heal",new PlayerAttackTiming(3,8,cancel)}}).CreateStarterDeck().GetAllCards().ToArray();Assert.IsTrue(s.TryInitializeCards(source,Owned(source),new SeededBattleRandom(160),out _));for(int n=0;n<1000&&s.Cards.Hand.Count(c=>c.Id=="heal")<2;n++)s.Cards.Reload();Assert.GreaterOrEqual(s.Cards.Hand.Count(c=>c.Id=="heal"),2);s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="heal"));s.Player.SetHp(10);return s;
        }
        private static void Start160(OutsideExplorationSession s){Assert.IsTrue(s.TryUseSelectedHealingCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="heal"));}
        private static void Tick160(OutsideExplorationSession s,bool press=false,bool selection=false,bool basic=false,long cardAt=0,long basicAt=0){s.Core.TickFrame(0);s.AdvancePlayerFrame();s.ProcessCardUseInput(press,selection,basic,cardAt,basicAt,out _);}
        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)] public void 探索カード予約は六フレーム目の開始で失効し予約時に消費しない(int at)
        {
            using(var s=Buffer160())using(var view=s.AttachPresentation()){Start160(s);long rev=s.Cards.HandRevision;for(int n=1;n<=15;n++){Tick160(s,n==at);if(n==at)Assert.AreEqual(rev,s.Cards.HandRevision);}Assert.AreEqual(at>=6?50:30,s.Player.CurrentHp);Assert.AreEqual(rev+(at>=6?1:0),s.Cards.HandRevision);Assert.AreEqual(AttackReservationKind.None,s.PendingAttack);}
        }
        [TestCase(false)] [TestCase(true)] public void 探索カード予約の押し直しだけが期限を更新し同frameの多重呼出は延長しない(bool refresh)
        {
            using(var s=Buffer160())using(var view=s.AttachPresentation()){Start160(s);long rev=s.Cards.HandRevision;for(int n=1;n<=15;n++){Tick160(s,n==5||refresh&&n==8);if(n==5)for(int i=0;i<10;i++)s.ProcessCardUseInput(true,false,false,0,0,out _);}Assert.AreEqual(refresh?50:30,s.Player.CurrentHp);Assert.AreEqual(rev+(refresh?1:0),s.Cards.HandRevision);}
        }
        [TestCase(false)] [TestCase(true)] public void 探索カード予約は入力時と発動時の不足コストを拒否して後で自動復活しない(bool atExecution)
        {
            using(var s=Buffer160())using(var view=s.AttachPresentation()){Start160(s);long rev=s.Cards.HandRevision;for(int n=1;n<=20;n++){if(n==(atExecution?11:6))Assert.IsTrue(s.Core.CardGauge.TrySpend((int)(s.Core.CardGauge.CurrentUnits/60)));Tick160(s,n==6);}Assert.AreEqual(30,s.Player.CurrentHp);Assert.AreEqual(rev,s.Cards.HandRevision);Assert.AreEqual(AttackReservationKind.None,s.PendingAttack);}
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] public void 探索カード予約は選択と場面身体状態の変化で取り消す(int mode)
        {
            using(var s=Buffer160()){var view=s.AttachPresentation();try{Start160(s);long rev=s.Cards.HandRevision;for(int n=1;n<=6;n++)Tick160(s,n==6);Assert.AreEqual(AttackReservationKind.Card,s.PendingAttack);
                if(mode==0){s.Core.TickFrame(0);s.AdvancePlayerFrame();s.ProcessCardUseInput(false,true,false,0,0,out _);}if(mode==1){int facing=s.Core.Facing;bool grounded=s.Core.IsGrounded;s.Core.TickFrame(-1);s.ObserveAttackBoundary(facing,grounded);}if(mode==2){int facing=s.Core.Facing;bool grounded=s.Core.IsGrounded;s.Core.TickFrame(0,true,true);s.ObserveAttackBoundary(facing,grounded);}if(mode==3){s.Player.TakeDamage(0,forceStagger:true);Tick160(s);}if(mode==4){s.Player.ApplyParalysis(2);Tick160(s);}if(mode==5){view.Dispose();view=s.AttachPresentation();}if(mode==6)s.CancelAttackReservation();Assert.AreEqual(AttackReservationKind.None,s.PendingAttack);for(int n=0;n<20;n++)Tick160(s);Assert.AreEqual(30,s.Player.CurrentHp);Assert.AreEqual(rev,s.Cards.HandRevision);
            }finally{view.Dispose();}}
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] public void 探索の同frame優先は選択が最優先で前後不明はカードを優先し未実装キックを実行しない(int mode)
        {
            using(var s=Buffer160())using(var view=s.AttachPresentation()){Start160(s);for(int n=1;n<6;n++)Tick160(s);Tick160(s,true,mode==3,true,mode==0?10:mode==1?20:0,mode==0?20:mode==1?10:0);Assert.AreEqual(mode==0||mode==3?AttackReservationKind.None:AttackReservationKind.Card,s.PendingAttack);for(int n=7;n<=15;n++)Tick160(s);Assert.AreEqual(mode==0||mode==3?30:50,s.Player.CurrentHp);}
        }
        [TestCase(0)] [TestCase(2)] [TestCase(8)] public void 探索カード予約は既存の後隙キャンセル開始か終了の最速で発動する(int cancel)
        {
            using(var s=Buffer160(cancel))using(var view=s.AttachPresentation()){Start160(s);long rev=s.Cards.HandRevision;Tick160(s,true);long expected=3+cancel;for(int n=2;n<=Math.Max(11,expected);n++){Tick160(s);if(n<expected)Assert.AreEqual(rev,s.Cards.HandRevision);}Assert.AreEqual(rev+(expected<7?1:0),s.Cards.HandRevision);}
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] public void 探索の開始済ヒールは前隙と発動済を保存し復元後一度だけ適用する(int saveAt)
        {
            using(var s=Heal158(3,4)){var lease=s.AttachPresentation();s.Player.SetHp(50);var card=s.Cards.SelectedCard;Assert.IsTrue(s.TryUseSelectedHealingCard(card,s.Cards.HandRevision,out _));Assert.AreEqual(50,s.Player.CurrentHp);Assert.IsFalse(s.CanPerformAttack);
                for(int i=0;i<saveAt;i++){s.Core.TickFrame(0);s.AdvancePlayerFrame();}lease.Dispose();var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s.Cards);var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),deck).Definitions;var runtime=s.CaptureRuntime(defs);var player=OutsidePlayerSaveData.Capture(s.Player);player.Id=runtime.Id;
                var bytes=PortableCheckpointJson.Serialize(runtime);var loaded=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(bytes);using(var restored=new OutsideExplorationSession()){Assert.IsTrue(restored.RestoreSavedState(player,loaded,null,defs));using(var view=restored.AttachPresentation()){Assert.IsFalse(restored.AdvancePlayerFrame());Assert.AreEqual(saveAt<3?50:70,restored.Player.CurrentHp);for(int n=saveAt;n<7;n++){restored.Core.TickFrame(0);restored.AdvancePlayerFrame();}Assert.AreEqual(70,restored.Player.CurrentHp);Assert.IsNull(restored.AttackState);for(int n=0;n<8;n++){restored.Core.TickFrame(0);restored.AdvancePlayerFrame();}Assert.AreEqual(70,restored.Player.CurrentHp);}}}
        }
        [TestCase(0)] [TestCase(2)] [TestCase(3)] [TestCase(4)] public void 探索ヒールは開始後の中断で消費を戻さず発動後の効果を消さない(int interruptAt)
        {
            using(var s=Heal158(3,4))using(var view=s.AttachPresentation()){s.Player.SetHp(50);long rev=s.Cards.HandRevision;Assert.IsTrue(s.TryUseSelectedHealingCard(s.Cards.SelectedCard,rev,out _));for(int i=0;i<interruptAt;i++){s.Core.TickFrame(0);s.AdvancePlayerFrame();}s.Player.TakeDamage(0,forceStagger:true);s.Core.TickFrame(0);s.AdvancePlayerFrame();Assert.IsNull(s.AttackState);Assert.AreEqual(interruptAt<3?50:70,s.Player.CurrentHp);Assert.AreEqual(rev+1,s.Cards.HandRevision);for(int i=0;i<10;i++){s.Core.TickFrame(0);s.AdvancePlayerFrame();}Assert.AreEqual(interruptAt<3?50:70,s.Player.CurrentHp);}
        }
        private sealed class Action159Io:Olca.Unity.CheckpointFileIo{public bool Fail=true;public override void WriteAndFlush(string path,byte[] bytes){if(Fail)throw new System.IO.IOException("action159 explicit fault");base.WriteAndFlush(path,bytes);}}
        [TestCase(2)] [TestCase(4)] public void 探索行動の保存失敗再試行は前隙と発動済を同じ計画で復元し二重適用しない(int saveAt)
        {
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"action159-"+Guid.NewGuid().ToString("N"));try{using(var s=Heal158(3,4)){var lease=s.AttachPresentation();s.Player.SetHp(50);Assert.IsTrue(s.TryUseSelectedHealingCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _));for(int i=0;i<saveAt;i++){s.Core.TickFrame(0);s.AdvancePlayerFrame();}lease.Dispose();var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s.Cards);var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),deck).Definitions;var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;var p=new ClearReturnProfile{Revision=1,CommitId=Guid.NewGuid().ToString("N"),OutsideRuntimeSave=runtime,OutsidePlayerSave=actor,OutsideItemState=new OutsideItemStateData{ActorKey=actor.Key(),RuntimeKey=runtime.Key()}};var io=new Action159Io();var store=new Olca.Unity.ClearReturnFileStore(dir,io);Assert.IsFalse(store.TryWrite(0,p,out _));Assert.IsFalse(System.IO.File.Exists(store.ActivePath));Assert.AreEqual(saveAt<3?50:70,s.Player.CurrentHp);io.Fail=false;Assert.IsTrue(store.TryWrite(0,p,out var error),error);var bytes=System.IO.File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryWrite(0,p,out error),error);CollectionAssert.AreEqual(bytes,System.IO.File.ReadAllBytes(store.ActivePath));var loaded=store.Read(out error);Assert.IsNotNull(loaded,error);using(var cold=new OutsideExplorationSession()){cold.RestoreSavedState(loaded.OutsidePlayerSave,loaded.OutsideRuntimeSave,null,defs);using(var view=cold.AttachPresentation()){for(int i=saveAt;i<10;i++){cold.Core.TickFrame(0);cold.AdvancePlayerFrame();}Assert.AreEqual(70,cold.Player.CurrentHp);Assert.IsNull(cold.AttackState);}}}}finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
        }
        [TestCase(false)] [TestCase(true)] public void 探索行動の不正な時間と発動済改変は旧Sessionを変更せず拒否する(bool applied)
        {
            using(var s=Heal158(3,4)){var lease=s.AttachPresentation();s.Player.SetHp(50);s.TryUseSelectedHealingCard(s.Cards.SelectedCard,s.Cards.HandRevision,out _);lease.Dispose();var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s.Cards);var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),deck).Definitions;var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;if(applied)runtime.Attack.EffectApplied=true;else runtime.Attack.StartupFrames++;using(var target=new OutsideExplorationSession()){target.TryInitializePlayer(()=>new PlayerCharacter(123));var before=target.Player;Assert.Throws<ArgumentException>(()=>target.RestoreSavedState(actor,runtime,null,defs));Assert.AreSame(before,target.Player);Assert.AreEqual(123,target.Player.CurrentHp);Assert.AreEqual(0,target.Core.Frame);Assert.IsNull(target.Cards);}}
        }
        [TestCase(false)] [TestCase(true)]
        public void 行動不能の最終フレームは移動と同様カードも禁止し次フレームから受け付ける(bool stagger)
        {
            using(var s=stagger?Heal158():Sword161())using(var lease=s.AttachPresentation()){
                var card=s.Cards.SelectedCard;long revision=s.Cards.HandRevision,gauge=s.Core.CardGauge.CurrentUnits;
                if(stagger)s.Player.TakeDamage(0,forceStagger:true);else s.Player.ApplyParalysis(1);
                int frames=stagger?2:1;
                for(int n=0;n<frames;n++){
                    s.Core.TickFrame(0);s.AdvancePlayerFrame(out var allowed);Assert.IsFalse(allowed);
                    Assert.IsFalse(s.CanPerformAttack,"同じフレームの入力段階でも禁止を保持する");
                    Assert.IsFalse(s.ProcessCardUseInput(true,false,false,0,0,out _));Assert.IsNull(s.AttackState);
                    Assert.AreEqual(revision,s.Cards.HandRevision);Assert.AreEqual(gauge,s.Core.CardGauge.CurrentUnits);
                }
                Assert.IsFalse(s.AdvancePlayerFrame());Assert.IsFalse(s.CanPerformAttack);
                Assert.IsFalse(s.TryUseSelectedCard(card,revision,out _));Assert.AreEqual(revision,s.Cards.HandRevision);
                lease.Dispose();
                var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s.Cards);
                var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),deck).Definitions;
                var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;
                using(var cold=new OutsideExplorationSession()){
                    Assert.IsTrue(cold.RestoreSavedState(actor,PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(PortableCheckpointJson.Serialize(runtime)),null,defs));
                    using(var coldLease=cold.AttachPresentation()){
                        cold.Core.TickFrame(0);cold.AdvancePlayerFrame(out var available);Assert.IsTrue(available);
                        Assert.IsTrue(cold.ProcessCardUseInput(true,false,false,0,0,out _));Assert.AreEqual(revision+1,cold.Cards.HandRevision);
                    }
                }
                using(var replacement=s.AttachPresentation()){
                    Assert.IsFalse(s.CanPerformAttack,"再表示は当該フレームの禁止を解除しない");
                    s.Core.TickFrame(0);s.AdvancePlayerFrame(out var resumed);Assert.IsTrue(resumed);Assert.IsTrue(s.CanPerformAttack);
                    Assert.IsTrue(s.ProcessCardUseInput(true,false,false,0,0,out var error),error);Assert.AreEqual(revision+1,s.Cards.HandRevision);
                }
            }
        }

        private static OutsideExplorationSession Heal158(int timing=0,int recovery=0)
        {
            var s=new OutsideExplorationSession();s.TryInitializePlayer(()=>new PlayerCharacter(100,staggerDurationFrames:2));var f=timing==0&&recovery==0?new Olca.Application.Battle.SimpleCardFactory():new Olca.Application.Battle.SimpleCardFactory(cardTimings:new System.Collections.Generic.Dictionary<string,PlayerAttackTiming>{{"heal",new PlayerAttackTiming(timing,recovery)}});var source=f.CreateStarterDeck().GetAllCards().ToArray();Assert.IsTrue(s.TryInitializeCards(source,Owned(source),new SeededBattleRandom(158),out _));for(int n=0;n<100&&!s.Cards.Hand.Any(c=>c.Id=="heal");n++)s.Cards.Reload();Assert.IsTrue(s.Cards.Hand.Any(c=>c.Id=="heal"));s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="heal"));return s;
        }
        [TestCase(50,70)] [TestCase(100,100)] public void 外界ヒールは既存二十回復と同じコストを開始時に一度だけ消費する(int hp,int expected)
        {
            using(var s=Heal158())using(var lease=s.AttachPresentation()){s.Player.SetHp(hp);var c=s.Cards;var selected=c.SelectedCard;var old=c.Hand.ToArray();long rev=c.HandRevision;Assert.IsTrue(s.TryUseSelectedHealingCard(selected,rev,out var error),error);Assert.AreEqual(expected,s.Player.CurrentHp);Assert.AreEqual(6000-selected.GetFinalCost()*60,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(rev+1,c.HandRevision);Assert.IsFalse(c.Hand.Contains(selected));CollectionAssert.AreEqual(old.Where(x=>!ReferenceEquals(x,selected)).ToArray(),c.Hand.Take(2));Assert.IsFalse(s.TryUseSelectedHealingCard(c.SelectedCard,c.HandRevision,out _));Assert.AreEqual(rev+1,c.HandRevision);Assert.AreEqual(0,s.Core.Frame);}
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(8)] [TestCase(9)]
        public void 外界ヒールの不許可はHP手札ゲージと乱数を変更せず予約を作らない(int mode)
        {
            using(var s=Heal158(mode==7?1:0)){var lease=s.AttachPresentation();try{s.Player.SetHp(50);var c=s.Cards;var expected=mode==0?c.SelectedCard.Clone():c.SelectedCard;long rev=c.HandRevision+(mode==1?1:0);if(mode==2)s.Core.CardGauge.TrySpend(100);if(mode==3){s.Player.ApplyParalysis(2);s.Core.TickFrame(0);s.AdvancePlayerFrame();Assert.IsTrue(s.Player.IsParalyzed);}if(mode==4)s.Player.TakeDamage(0,forceStagger:true);if(mode==5){int i=c.Hand.ToList().FindIndex(x=>x.Id!="heal");Assert.GreaterOrEqual(i,0);c.TrySelect(i);expected=c.SelectedCard;}if(mode==6)s.Core.TickFrame(0,true,true);if(mode==8)lease.Dispose();if(mode==9){var data=Deck155();Assert.IsTrue(s.QueueSelectedDeck("edit158",data,Owned(data),new SeededBattleRandom(158),out _));}
                var hand=c.Hand;long units=s.Core.CardGauge.CurrentUnits;var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(c);var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),deck).Definitions;var random=PortableCheckpointJson.Serialize(c.CaptureState(defs));Assert.IsFalse(s.TryUseSelectedHealingCard(expected,rev,out _));Assert.AreSame(hand,c.Hand);Assert.AreEqual(50,s.Player.CurrentHp);Assert.AreEqual(units,s.Core.CardGauge.CurrentUnits);CollectionAssert.AreEqual(random,PortableCheckpointJson.Serialize(c.CaptureState(defs)));Assert.AreEqual(rev-(mode==1?1:0),c.HandRevision);
            }finally{lease.Dispose();}}
        }

        [TestCase(false)] [TestCase(true)] public void 枯渇した空の使用枠からは前後の実在手札へ巡回する(bool previous)
        {
            var source=Deck155();using(var s=new OutsideExplorationSession()){Assert.IsTrue(s.QueueSelectedDeck("cycle157",source,Owned(source),new SeededBattleRandom(157),out _));Walk155(s,10*60000);var c=s.Cards;c.TrySelect(2);for(int i=0;i<28;i++)Assert.IsTrue(c.TryConsumeSelected(c.SelectedCard,c.HandRevision,s.Core.CardGauge,out _));Assert.AreEqual(2,c.Hand.Count);Assert.AreEqual(2,c.SelectedIndex);Assert.IsNull(c.SelectedCard);var repeat=new OutsideSelectionRepeat();repeat.Queue(0,false,false,false,false,false,false,0,0);repeat.Queue(1,previous,!previous,previous,!previous,false,true,0,0);repeat.AdvanceFrame(c);Assert.AreEqual(previous?1:0,c.SelectedIndex);}
        }
        [Test] public void 未知乱数の消費は未変更で拒否して保存可能な専用乱数の境界を維持する()
        {
            var data=CardFixture();Assert.IsTrue(OutsideExplorationCards.TryCreate(data,Owned(data),new Olca.Tests.Mocks.MockRandomProvider(),out var c,out _));var hand=c.Hand;var gauge=OutsideCardGauge.ValidationDefault;Assert.IsFalse(c.TryConsumeSelected(c.SelectedCard,c.HandRevision,gauge,out _));Assert.AreSame(hand,c.Hand);Assert.AreEqual(0,c.HandRevision);Assert.AreEqual(100*60,gauge.CurrentUnits);
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void 探索一枚使用は選択個体だけを左詰め末尾補充し使用枠と定義を保つ(int slot)
        {
            var source=Deck155();using(var s=new OutsideExplorationSession()){Assert.IsTrue(s.QueueSelectedDeck("use157",source,Owned(source),new SeededBattleRandom(157),out _));Walk155(s,10*60000);var cards=s.Cards;cards.TrySelect(slot);var hand=cards.Hand.ToArray();long revision=cards.HandRevision,units=s.Core.CardGauge.CurrentUnits;var expected=cards.SelectedCard;Assert.IsTrue(cards.TryConsumeSelected(expected,revision,s.Core.CardGauge,out var used));Assert.AreSame(expected,used);Assert.AreEqual(slot,cards.SelectedIndex);Assert.AreEqual(revision+1,cards.HandRevision);Assert.AreEqual(3,cards.Hand.Count);Assert.AreEqual(26,cards.RemainingCount);CollectionAssert.AreEqual(hand.Where(c=>!ReferenceEquals(c,expected)).ToArray(),cards.Hand.Take(2));Assert.IsFalse(cards.Hand.Contains(expected));Assert.AreEqual(units-expected.GetFinalCost()*60,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(30,cards.TotalCount);}
        }
        [Test] public void 探索一枚使用は三十回で枯渇し自動循環せず空の使用枠と再装填を保つ()
        {
            var source=Deck155();using(var s=new OutsideExplorationSession()){Assert.IsTrue(s.QueueSelectedDeck("empty157",source,Owned(source),new SeededBattleRandom(157),out _));Walk155(s,10*60000);var c=s.Cards;var used=new System.Collections.Generic.List<Card>();c.TrySelect(2);for(int i=0;i<30;i++){if(c.SelectedCard==null)c.TrySelect(c.Hand.Count-1);var expected=c.SelectedCard;int slot=c.SelectedIndex;Assert.IsTrue(c.TryConsumeSelected(expected,c.HandRevision,s.Core.CardGauge,out var taken));used.Add(taken);Assert.AreEqual(slot,c.SelectedIndex);Assert.AreEqual(Math.Min(3,29-i),c.Hand.Count);Assert.AreEqual(Math.Max(0,26-i),c.RemainingCount);}Assert.AreEqual(30,used.Distinct().Count());Assert.IsNull(c.SelectedCard);long units=s.Core.CardGauge.CurrentUnits,rev=c.HandRevision;Assert.IsFalse(c.TryConsumeSelected(null,rev,s.Core.CardGauge,out _));var repeat=new OutsideSelectionRepeat();repeat.Queue(0,false,false,false,false,false,false,0,0);repeat.Queue(1,false,true,false,true,false,true,0,0);repeat.AdvanceFrame(c);Assert.AreEqual(0,c.SelectedIndex);Assert.AreEqual(units,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(rev,c.HandRevision);c.Reload();Assert.AreEqual(3,c.Hand.Count);Assert.AreEqual(27,c.RemainingCount);Assert.AreEqual(0,c.SelectedIndex);}
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void 探索一枚使用の拒否は乱数履歴ゲージ手札世代を変えない(int mode)
        {
            var source=Deck155();using(var s=new OutsideExplorationSession()){Assert.IsTrue(s.QueueSelectedDeck("reject157",source,Owned(source),new SeededBattleRandom(157),out _));Walk155(s,10*60000);var c=s.Cards;var definitions=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),new Deck(source.ToList())).Definitions;var expected=mode==0?c.SelectedCard.Clone():c.SelectedCard;long revision=c.HandRevision-(mode==1?1:0);if(mode==2)Assert.IsTrue(s.Core.CardGauge.TrySpend(100));var before=PortableCheckpointJson.Serialize(c.CaptureState(definitions));long gauge=s.Core.CardGauge.CurrentUnits;Assert.IsFalse(c.TryConsumeSelected(expected,revision,s.Core.CardGauge,out _));CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(c.CaptureState(definitions)));Assert.AreEqual(gauge,s.Core.CardGauge.CurrentUnits);}
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(10)]
        public void 探索使用後の手札は枯渇までcold復元し次抽選と使用済みを維持する(int count)
        {
            var source=Deck155();using(var s=new OutsideExplorationSession()){Assert.IsTrue(s.QueueSelectedDeck("cold157",source,Owned(source),new SeededBattleRandom(157),out _));Walk155(s,10*60000);var c=s.Cards;c.TrySelect(2);for(int i=0;i<30-count;i++){if(c.SelectedCard==null)c.TrySelect(c.Hand.Count-1);Assert.IsTrue(c.TryConsumeSelected(c.SelectedCard,c.HandRevision,s.Core.CardGauge,out _));}var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),new Deck(source.ToList())).Definitions;var state=c.CaptureState(defs);var restored=OutsideExplorationCards.RestoreState(state,defs);Assert.AreEqual(state.Key(),restored.CaptureState(defs).Key());Assert.AreEqual(Math.Min(3,count),restored.Hand.Count);if(count>0){c.TrySelect(0);restored.TrySelect(0);Assert.IsTrue(c.TryConsumeSelected(c.SelectedCard,c.HandRevision,s.Core.CardGauge,out _));var gauge=OutsideCardGauge.ValidationDefault;Assert.IsTrue(restored.TryConsumeSelected(restored.SelectedCard,restored.HandRevision,gauge,out _));Assert.AreEqual(c.CaptureState(defs).Key(),restored.CaptureState(defs).Key());}else Assert.IsNull(restored.SelectedCard);}
        }

        [TestCase(9,false)] [TestCase(9.5,true)] [TestCase(10,true)] [TestCase(10.5,true)] [TestCase(11,false)] [TestCase(12,false)] [TestCase(6,false)]
        public void 試用カード箱は半径と接地を守り既存操作地点と競合しない(double x,bool expected)
        {
            using(var s=new OutsideExplorationSession()){Walk155(s,(long)(x*60000));Assert.AreEqual(expected,OutsideTrialRoute.CanClaimCardSupply(s.Core));if(expected){Assert.IsFalse(OutsideTrialRoute.CanRecover(s.Core));Assert.IsFalse(OutsideTrialRoute.CanClaimSupply(s.Core));Assert.IsFalse(OutsideTrialRoute.CanTryPoison(s.Core));s.Core.TickFrame(0,true,true);Assert.IsFalse(OutsideTrialRoute.CanClaimCardSupply(s.Core));}}
        }

        [TestCase(214,false)] [TestCase(215,true)] [TestCase(220,true)] [TestCase(225,true)] [TestCase(226,false)] public void 試用リロード専用地点は独立した閉範囲と地上編成を使う(int x,bool inside)
        {using(var model=new OutsideExplorationSession()){Walk155(model,x*6000L);Assert.AreEqual(inside,OutsideTrialRoute.IsReloadZone(model.Core));Assert.AreEqual(inside,OutsideTrialRoute.CanEditDeck(model.Core));if(inside){Assert.IsFalse(OutsideTrialRoute.CanRecover(model.Core));Assert.IsFalse(OutsideTrialRoute.CanInspect(model.Core));Assert.IsFalse(OutsideTrialRoute.CanClaimSupply(model.Core));model.Core.TickFrame(0,true,true);Assert.IsFalse(OutsideTrialRoute.CanEditDeck(model.Core));Assert.IsTrue(OutsideTrialRoute.IsReloadZone(model.Core));}}}
        [TestCase(164,false)][TestCase(165,true)][TestCase(170,true)][TestCase(175,true)][TestCase(176,false)][TestCase(60,false)][TestCase(80,false)][TestCase(220,false)]
        public void 別マップリロードは専用閉範囲だけ編成でき回復や入口にはならない(int x,bool inside)
        {
            using(var s=new OutsideExplorationSession()){
                s.TryInitializePlayer(()=>new PlayerCharacter(100));s.RecoverOutside(OutsideTrialRoute.DoorAnnexPoint);Walk155(s,x*6000L);
                Assert.AreEqual(1020000,OutsideTrialRoute.ReloadPosition(s.Core));Assert.AreEqual(inside,OutsideTrialRoute.IsReloadZone(s.Core));Assert.AreEqual(inside,OutsideTrialRoute.CanEditDeck(s.Core));Assert.IsFalse(OutsideTrialRoute.CanRecover(s.Core));Assert.IsFalse(OutsideTrialRoute.CanInspect(s.Core));
                if(inside){s.Core.TickFrame(0,true,true);Assert.IsFalse(OutsideTrialRoute.CanEditDeck(s.Core));Assert.IsTrue(OutsideTrialRoute.IsReloadZone(s.Core));}
            }
        }
        private static OutsideExplorationSession AnnexReload391()
        {
            var s=new OutsideExplorationSession();s.TryInitializePlayer(()=>new PlayerCharacter(100));var cards=Deck155();Assert.IsTrue(s.QueueSelectedDeck("annex391",cards,Owned(cards),new SeededBattleRandom(391),out var error),error);Walk155(s,600000);s.RecoverOutside(OutsideTrialRoute.DoorAnnexPoint);
            s.Core.CardGauge.Configure(100,0);for(int i=0;i<4;i++)Assert.IsTrue(s.Cards.TryConsumeSelected(s.Cards.SelectedCard,s.Cards.HandRevision,s.Core.CardGauge,out _));s.Core.CardGauge.TrySpend(60);s.Player.SetHp(37);s.Player.ApplyPoison("annex391",new StatusEffect(StatusEffectType.Poison,60000,1),600);s.TrialTarget.TakeDamage(30,ElementType.None);return s;
        }
        [Test] public void 別マップリロード退出は手札三十枚とゲージだけ再装填しHP毒標的を維持する()
        {
            using(var s=AnnexReload391()){
                var cards=s.Cards;var target=s.TrialTarget;long units=s.Core.CardGauge.CurrentUnits;Assert.AreEqual(23,cards.RemainingCount);Walk155(s,1020000);Assert.IsTrue(s.IsDeckEditingLocation);string key=s.Cards.CaptureState(Door239Definitions(s)).Key();
                for(int n=0;n<30;n++)Assert.IsFalse(s.AdvanceDeckLocation());Assert.AreEqual(key,s.Cards.CaptureState(Door239Definitions(s)).Key());Assert.AreEqual(units,s.Core.CardGauge.CurrentUnits);
                Walk155(s,1080000);Assert.IsFalse(s.IsDeckEditingLocation);Assert.AreSame(cards,s.Cards);Assert.AreEqual(27,s.Cards.RemainingCount);Assert.AreEqual(3,s.Cards.Hand.Count);Assert.AreEqual(6000,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(37,s.Player.CurrentHp);Assert.IsNotEmpty(s.Player.CapturePoisons());Assert.AreSame(target,s.TrialTarget);Assert.AreEqual(90,s.TrialTarget.CurrentHp);
                string after=s.Cards.CaptureState(Door239Definitions(s)).Key();s.Core.CardGauge.TrySpend(1);Assert.IsFalse(s.AdvanceDeckLocation());Assert.AreEqual(after,s.Cards.CaptureState(Door239Definitions(s)).Key());Assert.AreEqual(5940,s.Core.CardGauge.CurrentUnits);
            }
        }
        [Test] public void 別マップリロード途中の保存復元は再表示で再抽選せず退出でwarmとcoldが一致する()
        {
            using(var warm=AnnexReload391())using(var cold=new OutsideExplorationSession()){
                Walk155(warm,1020000);var defs=Door239Definitions(warm);var runtime=warm.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(warm.Player);actor.Id=runtime.Id;var bytes=PortableCheckpointJson.Serialize(runtime);var decoded=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(bytes);Assert.AreEqual(runtime.Key(),decoded.Key());Assert.IsTrue(cold.RestoreSavedState(actor,decoded,OutsideTrialRoute.DoorAnnexPoint,defs));cold.QueueSelectedDeck(null,null,null,null,out _);
                Assert.AreEqual(warm.Cards.CaptureState(defs).Key(),cold.Cards.CaptureState(defs).Key());using(var lease=cold.AttachPresentation())Assert.IsFalse(cold.AdvanceDeckLocation());Assert.AreEqual(warm.Cards.CaptureState(defs).Key(),cold.Cards.CaptureState(defs).Key());Walk155(warm,1080000);Walk155(cold,1080000);Assert.AreEqual(warm.Cards.CaptureState(defs).Key(),cold.Cards.CaptureState(defs).Key());Assert.AreEqual(37,cold.Player.CurrentHp);Assert.IsNotEmpty(cold.Player.CapturePoisons());Assert.AreEqual(90,cold.TrialTarget.CurrentHp);Assert.AreEqual(6000,cold.Core.CardGauge.CurrentUnits);
            }
        }
        [Test] public void 別マップリロード退出は撃破済み二標的を復活させない()
        {
            using(var s=AnnexReload391()){
                var first=s.TrialTarget;var second=s.SecondTrialTarget;first.TakeDamage(999,ElementType.None);second.TakeDamage(999,ElementType.None);
                Walk155(s,1020000);Walk155(s,1080000);
                Assert.AreSame(first,s.TrialTarget);Assert.AreSame(second,s.SecondTrialTarget);Assert.AreEqual(0,first.CurrentHp);Assert.AreEqual(0,second.CurrentHp);
                Assert.AreEqual(3,s.Cards.Hand.Count);Assert.AreEqual(27,s.Cards.RemainingCount);Assert.AreEqual(6000,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(37,s.Player.CurrentHp);Assert.IsNotEmpty(s.Player.CapturePoisons());
            }
        }
        private static OutsideExplorationSession Reload182()
        {var s=new OutsideExplorationSession();s.TryInitializePlayer(()=>new PlayerCharacter(100));var data=Deck155();Assert.IsTrue(s.QueueSelectedDeck("reload182",data,Owned(data),new SeededBattleRandom(182),out _));Walk155(s,10*60000);s.Player.SetHp(37);s.Player.ApplyPoison("reload182",new StatusEffect(StatusEffectType.Poison,60000,1),600);s.TrialTarget.TakeDamage(30,ElementType.None);s.Core.CardGauge.Configure(100,0);for(int i=0;i<4;i++)Assert.IsTrue(s.Cards.TryConsumeSelected(s.Cards.SelectedCard,s.Cards.HandRevision,s.Core.CardGauge,out _));s.Core.CardGauge.TrySpend(60);return s;}
        [Test] public void 専用地点退出は三十枚とゲージだけを一度再装填しHP状態標的を維持する()
        {using(var s=Reload182()){var target=s.TrialTarget;var cards=s.Cards;var rng=(SeededBattleRandom)typeof(OutsideExplorationCards).GetField("random",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(cards);long gauge=s.Core.CardGauge.CurrentUnits;Assert.Less(gauge,6000);Walk155(s,22*60000);long draws=rng.Draws;Assert.IsTrue(s.IsDeckEditingLocation);for(int i=0;i<65;i++){s.Core.TickFrame(0,i==0,true);Assert.IsFalse(s.AdvanceDeckLocation());}using(var lease=s.AttachPresentation())Assert.IsFalse(s.AdvanceDeckLocation());Assert.AreEqual(draws,rng.Draws);Assert.AreEqual(gauge,s.Core.CardGauge.CurrentUnits);Walk155(s,23*60000);Assert.AreEqual(27,s.Cards.RemainingCount);Assert.AreEqual(3,s.Cards.Hand.Count);Assert.AreEqual(0,s.Cards.SelectedIndex);Assert.AreEqual(6000,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(37,s.Player.CurrentHp);Assert.Greater(s.Player.CapturePoisons().Length,0);Assert.AreSame(target,s.TrialTarget);Assert.AreEqual(90,target.CurrentHp);long after=rng.Draws;s.Core.CardGauge.TrySpend(1);using(var lease=s.AttachPresentation())Assert.IsFalse(s.AdvanceDeckLocation());Assert.AreEqual(after,rng.Draws);Assert.AreEqual(5940,s.Core.CardGauge.CurrentUnits);}}
        [Test] public void 専用地点で保存済み別デッキを準備して退出時だけ交換する()
        {using(var s=Reload182()){var old=s.Cards;var data=Deck155().Reverse().ToArray();Walk155(s,22*60000);Assert.IsTrue(s.QueueSelectedDeck("replacement182",data,Owned(data),new SeededBattleRandom(999),out _));Assert.AreSame(old,s.Cards);Assert.Less(s.Core.CardGauge.CurrentUnits,6000);Walk155(s,23*60000);Assert.AreNotSame(old,s.Cards);Assert.AreEqual(30,s.Cards.TotalCount);Assert.AreEqual(27,s.Cards.RemainingCount);Assert.AreEqual(6000,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(37,s.Player.CurrentHp);Assert.Greater(s.Player.CapturePoisons().Length,0);Assert.AreEqual(90,s.TrialTarget.CurrentHp);}}
        [Test] public void 専用地点内coldとView再生成は再抽選せず退出で一度だけ全回復する()
        {using(var s=Reload182())using(var cold=new OutsideExplorationSession()){Walk155(s,22*60000);var data=Deck155();var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),new Deck(data.ToList())).Definitions;var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;cold.QueueSelectedDeck("reload182",data,Owned(data),new SeededBattleRandom(999),out _);cold.RestoreSavedState(actor,runtime,null,defs);Assert.IsTrue(cold.QueueSelectedDeck("reload182",data,Owned(data),new SeededBattleRandom(999),out _));Assert.AreEqual(runtime.Cards.Key(),cold.Cards.CaptureState(defs).Key());using(var a=cold.AttachPresentation())Assert.IsFalse(cold.AdvanceDeckLocation());Assert.AreEqual(runtime.Cards.Key(),cold.Cards.CaptureState(defs).Key());Assert.AreEqual(runtime.Core.GaugeUnits,cold.Core.CardGauge.CurrentUnits);Walk155(s,23*60000);Walk155(cold,23*60000);Assert.AreEqual(s.Cards.CaptureState(defs).Key(),cold.Cards.CaptureState(defs).Key());Assert.AreEqual(6000,cold.Core.CardGauge.CurrentUnits);Assert.AreEqual(37,cold.Player.CurrentHp);Assert.Greater(cold.Player.CapturePoisons().Length,0);Assert.AreEqual(90,cold.TrialTarget.CurrentHp);}}
        [TestCase(6)] [TestCase(8)] public void 既存編成地点の退出ゲージ規則は変更しない(int x)
        {using(var s=Reload182()){long before=s.Core.CardGauge.CurrentUnits;Walk155(s,x*60000);Walk155(s,10*60000);Assert.AreEqual(before,s.Core.CardGauge.CurrentUnits);Assert.AreEqual(27,s.Cards.RemainingCount);}}
        [TestCase(false)] [TestCase(true)] public void 専用地点は未登録と旧二十枚を三十枚へ自動変換しない(bool legacy)
        {using(var s=new OutsideExplorationSession()){s.TryInitializePlayer(()=>new PlayerCharacter(100));if(legacy){var data=new Olca.Application.Battle.SimpleCardFactory().CreateStarterDeck().GetAllCards().ToArray();Assert.IsTrue(s.TryInitializeCards(data,Owned(data),new SeededBattleRandom(182),out _));}s.QueueSelectedDeck(null,null,null,null,out _);s.Core.CardGauge.Configure(100,0);s.Core.CardGauge.TrySpend(60);Walk155(s,22*60000);Walk155(s,23*60000);Assert.AreEqual(6000,s.Core.CardGauge.CurrentUnits);if(legacy)Assert.AreEqual(20,s.Cards.TotalCount);else Assert.IsNull(s.Cards);}}
        private static Card[] Deck155()=>Enumerable.Range(0,30).Select(i=>new Card("selected155-"+i,"fixture",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.None,0,"")).ToArray();
        private static void Walk155(OutsideExplorationSession s,long target){for(int i=0;i<400&&s.Core.Position!=target;i++){s.Core.TickFrame(Math.Sign(target-s.Core.Position));s.AdvanceDeckLocation();}Assert.AreEqual(target,s.Core.Position);}
        [Test] public void 選択30枚は保存準備だけで抽選せず地点退出で一度だけ適用する()
        {
            var data=Deck155();var rng=new SeededBattleRandom(155);using(var s=new OutsideExplorationSession()){Assert.IsTrue(s.QueueSelectedDeck("one",data,Owned(data),rng,out _));Assert.IsTrue(s.IsDeckEditingLocation);Assert.IsNull(s.Cards);Assert.AreEqual(0,rng.Draws);using(var lease=s.AttachPresentation()){for(int i=0;i<4;i++)Assert.IsFalse(s.AdvanceDeckLocation());}Assert.IsTrue(s.QueueSelectedDeck("one",data,Owned(data),rng,out _));Assert.AreEqual(0,rng.Draws);Walk155(s,10*60000);var cards=s.Cards;Assert.AreEqual(30,cards.TotalCount);Assert.AreEqual(27,cards.RemainingCount);Assert.AreEqual(0,cards.SelectedIndex);long draws=rng.Draws;Assert.Greater(draws,0);Assert.IsFalse(s.AdvanceDeckLocation());using(var lease=s.AttachPresentation())Assert.IsFalse(s.AdvanceDeckLocation());Assert.AreSame(cards,s.Cards);Assert.AreEqual(draws,rng.Draws);
                Walk155(s,8*60000);Assert.IsTrue(s.IsDeckEditingLocation);Assert.IsTrue(s.QueueSelectedDeck("one",data.Reverse().ToArray(),Owned(data),rng,out _));Assert.AreSame(cards,s.Cards);Assert.AreEqual(draws,rng.Draws);Walk155(s,10*60000);Assert.AreNotSame(cards,s.Cards);Assert.AreEqual(30,s.Cards.TotalCount);Assert.Greater(rng.Draws,draws);}
        }
        [Test] public void 地点内のジャンプや無効選択では再装填も乱数進行もない()
        {
            var data=Deck155();var rng=new SeededBattleRandom(156);using(var s=new OutsideExplorationSession()){Assert.IsFalse(s.QueueSelectedDeck("bad",data.Take(20).ToArray(),Owned(data),rng,out _));Assert.IsFalse(s.IsDeckEditingLocation);Assert.IsTrue(s.QueueSelectedDeck("one",data,Owned(data),rng,out _));for(int i=0;i<65;i++){s.Core.TickFrame(0,i==0,true);Assert.IsFalse(s.AdvanceDeckLocation());}Assert.IsTrue(s.Core.IsGrounded);Assert.IsNull(s.Cards);Assert.AreEqual(0,rng.Draws);Assert.IsTrue(OutsideTrialRoute.CanEditDeck(s.Core));Walk155(s,10*60000);Assert.IsFalse(OutsideTrialRoute.CanEditDeck(s.Core));}
        }
        [Test] public void 三十枚Runtimeはcold復元と通常再入で個体順序と乱数を保持する()
        {
            var data=Deck155();var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),new Deck(data.ToList())).Definitions;using(var s=new OutsideExplorationSession())using(var cold=new OutsideExplorationSession()){s.TryInitializePlayer(()=>new PlayerCharacter(100));s.QueueSelectedDeck("one",data,Owned(data),new SeededBattleRandom(157),out _);Walk155(s,10*60000);s.Cards.TrySelect(2);var runtime=s.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(s.Player);actor.Id=runtime.Id;Assert.AreEqual(30,runtime.Cards.Cards.Length);Assert.IsTrue(cold.RestoreSavedState(actor,runtime,null,defs));var before=cold.Cards.CaptureState(defs).Key();Assert.IsTrue(cold.QueueSelectedDeck("one",data,Owned(data),new SeededBattleRandom(999),out _));Assert.IsFalse(cold.AdvanceDeckLocation());Assert.AreEqual(before,cold.Cards.CaptureState(defs).Key());using(var lease=cold.AttachPresentation())Assert.IsFalse(cold.AdvanceDeckLocation());Assert.AreEqual(before,cold.Cards.CaptureState(defs).Key());}
        }
        [Test] public void 回復操作と地点退出は別々に一回ずつ再装填し再表示では増えない()
        {
            var data=Deck155();var rng=new SeededBattleRandom(158);using(var s=new OutsideExplorationSession()){s.TryInitializePlayer(()=>new PlayerCharacter(100));s.QueueSelectedDeck("one",data,Owned(data),rng,out _);Walk155(s,10*60000);Walk155(s,6*60000);long before=rng.Draws;s.RecoverOutside(OutsideTrialRoute.RecoveryPointId);Assert.Greater(rng.Draws,before);long recovered=rng.Draws;using(var lease=s.AttachPresentation())s.AdvanceDeckLocation();Assert.AreEqual(recovered,rng.Draws);Walk155(s,10*60000);Assert.Greater(rng.Draws,recovered);long exited=rng.Draws;Assert.IsFalse(s.AdvanceDeckLocation());Assert.AreEqual(exited,rng.Draws);}
        }
        [Test] public void pending選択の前にRuntimeが復元されても最新乱数を使いwarmとcoldで一致する()
        {
            var data=Deck155();var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),new Deck(data.ToList())).Definitions;using(var warm=new OutsideExplorationSession())using(var recovered=new OutsideExplorationSession())using(var cold=new OutsideExplorationSession()){
                warm.TryInitializePlayer(()=>new PlayerCharacter(100));warm.QueueSelectedDeck("a",data,Owned(data),new SeededBattleRandom(159),out _);Walk155(warm,10*60000);var original=warm.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(warm.Player);actor.Id=original.Id;recovered.RestoreSavedState(actor,original,null,defs);warm.QueueSelectedDeck("b",data.Reverse().ToArray(),Owned(data),new SeededBattleRandom(160),out _);recovered.RecoverOutside(OutsideTrialRoute.RecoveryPointId);var restored=recovered.CaptureRuntime(defs);var next=OutsidePlayerSaveData.Capture(recovered.Player);next.Id=restored.Id;warm.RestoreSavedState(next,restored,OutsideTrialRoute.RecoveryPointId,defs);cold.RestoreSavedState(next,restored,OutsideTrialRoute.RecoveryPointId,defs);cold.QueueSelectedDeck("b",data.Reverse().ToArray(),Owned(data),new SeededBattleRandom(999),out _);Walk155(warm,10*60000);Walk155(cold,10*60000);Assert.AreEqual(warm.Cards.CaptureState(defs).Key(),cold.Cards.CaptureState(defs).Key());
            }
        }
        [Test] public void 同じ選択の回復保存から再開してもwarmとcoldの退出抽選が一致する()
        {
            var data=Deck155();var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),new Deck(data.ToList())).Definitions;using(var warm=new OutsideExplorationSession())using(var cold=new OutsideExplorationSession()){
                warm.TryInitializePlayer(()=>new PlayerCharacter(100));var rng=new SeededBattleRandom(160);warm.QueueSelectedDeck("same",data,Owned(data),rng,out _);Walk155(warm,10*60000);Assert.AreEqual(32,rng.Draws,"新planも全30枚Shuffle29回とDraw3回");Walk155(warm,6*60000);warm.RecoverOutside(OutsideTrialRoute.RecoveryPointId);var runtime=warm.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(warm.Player);actor.Id=runtime.Id;var bytes=PortableCheckpointJson.Serialize(runtime);var decoded=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(bytes);Assert.AreEqual(runtime.Key(),decoded.Key());cold.RestoreSavedState(actor,decoded,OutsideTrialRoute.RecoveryPointId,defs);warm.QueueSelectedDeck("same",data,Owned(data),new SeededBattleRandom(888),out _);cold.QueueSelectedDeck("same",data,Owned(data),new SeededBattleRandom(999),out _);Walk155(warm,10*60000);Walk155(cold,10*60000);Assert.AreEqual(warm.Cards.CaptureState(defs).Key(),cold.Cards.CaptureState(defs).Key());
            }
        }
        [TestCase("bad")] [TestCase("ZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZ")]
        public void 三十枚の選択識別が不正なら復元せず既存状態を保持する(string key)
        {
            var data=Deck155();var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),new Deck(data.ToList())).Definitions;using(var s=new OutsideExplorationSession()){s.QueueSelectedDeck("a",data,Owned(data),new SeededBattleRandom(161),out _);Walk155(s,10*60000);var value=s.Cards.CaptureState(defs);var before=value.Key();value.SourceKey=key;Assert.Throws<ArgumentException>(()=>OutsideExplorationCards.RestoreState(value,defs));Assert.AreEqual(before,s.Cards.CaptureState(defs).Key());}
        }
        [Test] public void A適用後にBを復元してもA再選択のpendingを作りwarmとcoldの退出で一致する()
        {
            var data=Deck155();var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),new Deck(data.ToList())).Definitions;using(var warm=new OutsideExplorationSession())using(var replacement=new OutsideExplorationSession())using(var cold=new OutsideExplorationSession()){
                warm.TryInitializePlayer(()=>new PlayerCharacter(100));warm.QueueSelectedDeck("a",data,Owned(data),new SeededBattleRandom(162),out _);Walk155(warm,10*60000);replacement.TryInitializePlayer(()=>new PlayerCharacter(100));replacement.QueueSelectedDeck("b",data.Reverse().ToArray(),Owned(data),new SeededBattleRandom(163),out _);Walk155(replacement,10*60000);var runtime=replacement.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(replacement.Player);actor.Id=runtime.Id;warm.RestoreSavedState(actor,runtime,null,defs);cold.RestoreSavedState(actor,runtime,null,defs);warm.QueueSelectedDeck("a",data,Owned(data),new SeededBattleRandom(164),out _);cold.QueueSelectedDeck("a",data,Owned(data),new SeededBattleRandom(165),out _);Walk155(warm,8*60000);Walk155(cold,8*60000);Walk155(warm,10*60000);Walk155(cold,10*60000);Assert.AreEqual(warm.Cards.CaptureState(defs).Key(),cold.Cards.CaptureState(defs).Key());
            }
        }
        [Test] public void 未選択を読み戻した場合は未適用planを破棄し自動登録しない()
        {
            var data=Deck155();var rng=new SeededBattleRandom(166);using(var s=new OutsideExplorationSession()){s.QueueSelectedDeck("a",data,Owned(data),rng,out _);s.QueueSelectedDeck(null,null,null,null,out _);Walk155(s,10*60000);Assert.IsNull(s.Cards);Assert.AreEqual(0,rng.Draws);}
        }
        [Test] public void 地点内から地点外Runtimeへ復元しても歩行退出と誤認して再抽選しない()
        {
            var data=Deck155();var defs=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),new Deck(data.ToList())).Definitions;using(var source=new OutsideExplorationSession())using(var warm=new OutsideExplorationSession())using(var cold=new OutsideExplorationSession()){
                source.TryInitializePlayer(()=>new PlayerCharacter(100));source.QueueSelectedDeck("same",data,Owned(data),new SeededBattleRandom(167),out _);Walk155(source,10*60000);var runtime=source.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(source.Player);actor.Id=runtime.Id;warm.QueueSelectedDeck("same",data,Owned(data),new SeededBattleRandom(168),out _);Assert.IsTrue(warm.IsDeckEditingLocation);warm.RestoreSavedState(actor,runtime,null,defs);cold.RestoreSavedState(actor,runtime,null,defs);warm.QueueSelectedDeck("same",data,Owned(data),new SeededBattleRandom(169),out _);cold.QueueSelectedDeck("same",data,Owned(data),new SeededBattleRandom(170),out _);string key=source.Cards.CaptureState(defs).Key();warm.Core.TickFrame(0);cold.Core.TickFrame(0);Assert.IsFalse(warm.AdvanceDeckLocation());Assert.IsFalse(cold.AdvanceDeckLocation());Assert.AreEqual(key,warm.Cards.CaptureState(defs).Key());Assert.AreEqual(key,cold.Cards.CaptureState(defs).Key());
            }
        }
        private static OutsideExplorationSession RuntimeSession141(bool cards,int pose,out CheckpointDefinitions definitions)
        {
            var source=CardFixture();definitions=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(8,30,2),new Deck(source.ToList())).Definitions;var s=new OutsideExplorationSession();s.TryConfigureTraversal(OutsideTraversalProfile.ValidationWall(true));s.TryConfigureCamera(OutsideCameraPolicy.FixedAt(17*60000));var actor=new PlayerCharacter(100);actor.SetHp(37);actor.ApplyPoison("runtime141",new StatusEffect(StatusEffectType.Poison,60000,1),600);s.TryInitializePlayer(()=>actor);if(cards)Assert.IsTrue(s.TryInitializeCards(source,Owned(source),new SeededBattleRandom(141),out _));s.Core.CardGauge.Configure(140,7);s.Core.CardGauge.TrySpend(70);
            using(var lease=s.AttachPresentation()){
                Action<float,bool,bool,bool,bool> tick=(x,j,h,d,dh)=>{s.Core.TickFrame(x,j,h,d,dh);s.AdvancePlayerFrame();};
                if(pose==0){for(int i=0;i<7;i++)tick(1,false,false,false,false);}
                else if(pose==1)tick(1,true,true,true,true);
                else if(pose==2||pose==3){for(int i=0;i<400&&s.Core.Position<24*60000-31200;i++)tick(1,false,false,false,false);tick(1,true,true,false,false);for(int i=0;i<100&&!s.Core.IsWallSliding;i++)tick(1,false,true,false,false);Assert.IsTrue(s.Core.IsWallSliding);if(pose==3){tick(1,false,false,false,false);tick(1,true,true,false,false);Assert.IsTrue(s.Core.IsWallKicking);}}
                else if(pose==4){tick(0,false,false,true,true);while(s.Core.IsDashing)tick(0,false,false,false,false);tick(0,false,false,true,true);while(s.Core.IsDashing)tick(0,false,false,false,false);while(s.Core.DashCooldownRemaining>1)tick(0,false,false,false,false);Assert.AreEqual(1,s.Core.DashCooldownRemaining);}
                else {tick(0,false,false,true,true);while(s.Core.DashFrame<OutsideTraversalProfile.ValidationWall(true).DashFrames-1)tick(0,false,false,false,true);Assert.IsTrue(s.Core.IsDashing);}
            }
            if(cards)s.Cards.TrySelect(2);return s;
        }
        private static string CoreKey141(OutsideExplorationCore core)=>PortableCheckpointJson.Hash(PortableCheckpointJson.Serialize(core.CaptureState()));
        [TestCase(false,0)][TestCase(true,0)][TestCase(false,1)][TestCase(true,1)][TestCase(false,2)][TestCase(true,3)][TestCase(false,4)][TestCase(true,5)]
        public void 外界の退避は位置時計空中ダッシュゲージとカードを抽選せず復元し同じIDを再適用しない(bool cards,int pose)
        {
            using(var source=RuntimeSession141(cards,pose,out var defs))using(var cold=new OutsideExplorationSession()){
                var runtime=source.CaptureRuntime(defs);runtime=PortableCheckpointJson.Deserialize<OutsideRuntimeSaveData>(PortableCheckpointJson.Serialize(runtime));var actor=OutsidePlayerSaveData.Capture(source.Player);actor.Id=runtime.Id;var key=runtime.Key();var core=source.Core;var oldCards=source.Cards;var frame=core.Frame;long units=core.CardGauge.CurrentUnits;var cardKey=runtime.Cards?.Key();core.TickFrame(-1);source.Player.SetHp(1);
                Assert.IsTrue(source.RestoreSavedState(actor,runtime,null,defs));Assert.AreSame(core,source.Core);Assert.AreSame(oldCards,source.Cards);Assert.AreEqual(frame,core.Frame);Assert.AreEqual(units,core.CardGauge.CurrentUnits);Assert.AreEqual(37,source.Player.CurrentHp);Assert.AreEqual(cardKey,source.Cards?.CaptureState(defs).Key());Assert.AreEqual(key,runtime.Key());
                cold.TryConfigureTraversal(OutsideTraversalProfile.ValidationWall(true));Assert.IsTrue(cold.RestoreSavedState(actor,runtime,null,defs));Assert.AreEqual(CoreKey141(source.Core),CoreKey141(cold.Core));Assert.AreEqual(source.Camera.FixedCenter,cold.Camera.FixedCenter);Assert.AreEqual(cardKey,cold.Cards?.CaptureState(defs).Key());if(cards){Assert.AreEqual(17,cold.Cards.RemainingCount);Assert.AreEqual(2,cold.Cards.SelectedIndex);Assert.AreNotSame(source.Cards.Hand[0],cold.Cards.Hand[0]);}else Assert.IsNull(cold.Cards);
                using(var a=source.AttachPresentation())using(var b=cold.AttachPresentation()){Assert.IsFalse(cold.AdvancePlayerFrame());Assert.IsFalse(cold.RestoreSavedState(actor,runtime,null,defs));for(int i=0;i<20;i++){source.Core.TickFrame(0);cold.Core.TickFrame(0);Assert.IsTrue(source.AdvancePlayerFrame());Assert.IsTrue(cold.AdvancePlayerFrame());Assert.IsFalse(cold.AdvancePlayerFrame());Assert.AreEqual(CoreKey141(source.Core),CoreKey141(cold.Core));}Assert.AreEqual(frame+20,cold.Core.Frame);Assert.IsFalse(source.RestoreSavedState(actor,runtime,null,defs));}
                var changed=runtime.Copy();changed.Core.GaugeUnits--;Assert.Throws<ArgumentException>(()=>source.RestoreSavedState(actor,changed,null,defs));Assert.AreEqual(frame+20,core.Frame);
            }
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)][TestCase(6)][TestCase(7)][TestCase(8)][TestCase(9)][TestCase(10)][TestCase(11)][TestCase(12)][TestCase(13)][TestCase(14)]
        public void 不正な外界退避はActorだけでなく全Sessionを変更する前に拒否する(int invalid)
        {
            using(var source=RuntimeSession141(true,0,out var defs))using(var target=new OutsideExplorationSession()){
                target.TryConfigureTraversal(OutsideTraversalProfile.ValidationWall(true));target.TryInitializePlayer(()=>new PlayerCharacter(120));target.TryConfigureCamera(OutsideCameraPolicy.FixedAt(60000));target.Core.CardGauge.TrySpend(7);var old=target.Player;var coreKey=CoreKey141(target.Core);var runtime=source.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(source.Player);actor.Id=runtime.Id;
                if(invalid==0)runtime.Version=2;else if(invalid==1)actor.Id=Guid.NewGuid().ToString("N");else if(invalid==2)runtime.Core.DefinitionKey=new string('0',64);else if(invalid==3)runtime.Core.GaugeUnits=long.MaxValue;else if(invalid==4)runtime.Core.Height=long.MaxValue;else if(invalid==5)runtime.Core.SupportId="missing";else if(invalid==6)runtime.Core.Frame=long.MaxValue;else if(invalid==7)runtime.Cards.Hand[1]=runtime.Cards.Hand[0];else if(invalid==8)runtime.Cards.Random.State=0;else if(invalid==9)runtime.Cards.Cards[0].ValueHash=new string('0',64);else if(invalid==10)runtime.FixedCameraCenter=long.MaxValue;else if(invalid==11)runtime.Core.Afterimages=new[]{new OutsideAfterimageStateData{Facing=1,Frame=runtime.Core.Frame,Pose=(OutsideAfterimagePose)99}};else if(invalid==12){runtime.Core.Height=10000;runtime.Core.Velocity=1000;runtime.Core.SupportId=null;runtime.Core.DashJumping=true;runtime.Core.DashStartedAt=-1;}else if(invalid==13){runtime.Core.Height=10000;runtime.Core.Velocity=-400;runtime.Core.SupportId=null;runtime.Core.WallSliding=true;runtime.Core.WallContact=1;}else {runtime.Core.DashStartedAt=1;runtime.Core.DashEndsAt=13;runtime.Core.CooldownUntil=8;runtime.Core.ConsecutiveDashes=2;runtime.Core.LastDashAt=runtime.Core.Frame;}
                if(invalid==10)Assert.Throws<ArgumentOutOfRangeException>(()=>target.RestoreSavedState(actor,runtime,null,defs));else Assert.Throws<ArgumentException>(()=>target.RestoreSavedState(actor,runtime,null,defs));Assert.AreSame(old,target.Player);Assert.AreEqual(coreKey,CoreKey141(target.Core));Assert.AreEqual(60000,target.Camera.FixedCenter);Assert.IsNull(target.Cards);Assert.IsFalse(target.IsPresented);
            }
        }
        [Test] public void 外界cold起動の既知試走設定も全候補検証後にだけ適用する()
        {
            using(var source=RuntimeSession141(false,1,out var defs))using(var target=new OutsideExplorationSession()){
                var runtime=source.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(source.Player);actor.Id=runtime.Id;target.TryInitializePlayer(()=>new PlayerCharacter(120));var old=target.Player;string before=CoreKey141(target.Core);var invalid=runtime.Copy();invalid.FixedCameraCenter=long.MaxValue;Assert.Throws<ArgumentOutOfRangeException>(()=>target.RestoreSavedState(actor,invalid,null,defs,OutsideTraversalProfile.ValidationWall(true)));Assert.AreSame(old,target.Player);Assert.AreEqual(before,CoreKey141(target.Core));Assert.AreEqual("validation-traversal-v1",target.Core.TraversalProfile.Id);Assert.IsTrue(target.RestoreSavedState(actor,runtime,null,defs,OutsideTraversalProfile.ValidationWall(true)));Assert.AreEqual(CoreKey141(source.Core),CoreKey141(target.Core));Assert.IsTrue(target.Core.TraversalProfile.WallActionsUnlocked);
            }
        }
        [Test] public void 外界の固定小数点余りも復元し未定義のダッシュ状態は受け入れない()
        {
            var map=new OutsideMovementDefinition("fraction141",32*60000,6*60000,360017);var a=new OutsideExplorationCore(map,OutsideTraversalProfile.ValidationDash);var b=new OutsideExplorationCore(map,OutsideTraversalProfile.ValidationDash);for(int i=0;i<5;i++)a.TickFrame(1);var saved=a.CaptureState();Assert.AreNotEqual(0,saved.Remainder);var restore=typeof(OutsideExplorationCore).GetMethod("RestoreState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);restore.Invoke(b,new object[]{saved});for(int i=0;i<60;i++){a.TickFrame(i<30?1:-1);b.TickFrame(i<30?1:-1);Assert.AreEqual(CoreKey141(a),CoreKey141(b));}
            var plain=new OutsideExplorationCore(map);var invalid=plain.CaptureState();invalid.SupportId=null;invalid.Height=1000;invalid.Velocity=1000;invalid.DashJumping=true;string before=CoreKey141(plain);var error=Assert.Throws<System.Reflection.TargetInvocationException>(()=>restore.Invoke(plain,new object[]{invalid}));Assert.IsInstanceOf<ArgumentException>(error.InnerException);Assert.AreEqual(before,CoreKey141(plain));
        }
        [Test] public void 外界カードの使用履歴返却順と乱数継続は保存復元時に抽選を消費しない()
        {
            using(var source=RuntimeSession141(true,0,out var defs)){
                var cards=source.Cards;cards.Reload();cards.TrySelect(2);var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;var deck=(Deck)typeof(OutsideExplorationCards).GetField("deck",flags).GetValue(cards);var random=(SeededBattleRandom)typeof(OutsideExplorationCards).GetField("random",flags).GetValue(cards);var returned=deck.DrawCards(2,random);typeof(Deck).GetMethod("ReturnPreviewDraws",flags).Invoke(deck,new object[]{returned});var data=cards.CaptureState(defs);long draws=random.Draws;var restored=OutsideExplorationCards.RestoreState(data,defs);Assert.AreEqual(data.Key(),restored.CaptureState(defs).Key());Assert.AreEqual(draws,random.Draws);Assert.AreEqual(1,restored.HandRevision);var other=(Deck)typeof(OutsideExplorationCards).GetField("deck",flags).GetValue(restored);var otherRandom=(SeededBattleRandom)typeof(OutsideExplorationCards).GetField("random",flags).GetValue(restored);for(int n=0;n<4;n++){var a=deck.DrawCards(1,random).Single();var b=other.DrawCards(1,otherRandom).Single();Assert.AreEqual(Array.IndexOf(deck.GetAllCards().ToArray(),a),Array.IndexOf(other.GetAllCards().ToArray(),b));Assert.AreEqual(random.Draws,otherRandom.Draws);}Assert.AreEqual(2,restored.SelectedIndex);
            }
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)] public void 回復地点の訪問通知は論理frameの接地遷移だけを地点ID付きで保持する(int kind)
        {
            using(var model=new OutsideExplorationSession()){
                model.TryInitializePlayer(()=>new PlayerCharacter(100));if(kind==2)model.Player.SetHp(0);
                var lease=kind==3?null:model.AttachPresentation();
                void Step(int direction,bool jump=false){model.Core.TickFrame(direction,jump,jump);model.AdvancePlayerFrame();}
                try{
                    if(kind==1){Step(-1,true);Assert.IsFalse(model.Core.IsGrounded);for(int i=0;i<180&&!model.Core.IsGrounded;i++){Step(model.Core.Position>OutsideTrialRoute.RecoveryX?-1:0);if(!model.Core.IsGrounded)Assert.AreEqual(0,model.RecoveryVisitNotice.Serial);}Assert.IsTrue(OutsideTrialRoute.CanRecover(model.Core));Assert.AreEqual(1,model.RecoveryVisitNotice.Serial);}
                    else{for(int i=0;i<40;i++)Step(-1);Assert.AreEqual(kind==0?1:0,model.RecoveryVisitNotice.Serial);if(kind==0){Assert.IsFalse(OutsideTrialRoute.CanRecover(model.Core),"描画せず範囲を通過しても訪問を保持");Assert.AreEqual(OutsideTrialRoute.RecoveryPointId,model.RecoveryVisitNotice.PointId);Assert.IsFalse(model.AdvancePlayerFrame());for(int i=0;i<40;i++)Step(1);Assert.AreEqual(2,model.RecoveryVisitNotice.Serial);for(int i=0;i<20;i++)Step(-1);Assert.AreEqual(3,model.RecoveryVisitNotice.Serial);for(int i=0;i<10;i++)Step(0);Assert.AreEqual(3,model.RecoveryVisitNotice.Serial);lease.Dispose();lease=model.AttachPresentation();Step(0);Assert.AreEqual(4,model.RecoveryVisitNotice.Serial,"初回表示で既に接地訪問中なら新通知");}}
                }finally{lease?.Dispose();}
            }
        }
        [Test] public void 通常退避と表示中の即時保存は同じ探索状態を独立したsnapshotへ写す()
        {
            using(var source=RuntimeSession141(true,0,out var defs)){
                source.Core.CardGauge.TrySpend(7);var normal=source.CaptureRuntime(defs);
                var capture=typeof(OutsideExplorationSession).GetMethod("CaptureItemRuntime",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                OutsideRuntimeSaveData immediate;
                using(var lease=source.AttachPresentation()){
                    Assert.Throws<InvalidOperationException>(()=>source.CaptureRuntime(defs));
                    immediate=(OutsideRuntimeSaveData)capture.Invoke(source,new object[]{defs});
                }
                Assert.AreNotEqual(normal.Id,immediate.Id);immediate.Id=normal.Id;
                CollectionAssert.AreEqual(PortableCheckpointJson.Serialize(normal),PortableCheckpointJson.Serialize(immediate));
                Assert.AreNotSame(normal.Core,immediate.Core);Assert.AreNotSame(normal.Cards,immediate.Cards);
                string before=normal.Key();source.Core.TickFrame(1);Assert.AreEqual(before,normal.Key());Assert.AreEqual(before,immediate.Key());
            }
        }
        [Test] public void 外界退避は表示中と未知乱数を拒否し回復後の古いRuntimeを再生しない()
        {
            using(var source=RuntimeSession141(true,0,out var defs)){
                using(var lease=source.AttachPresentation())Assert.Throws<InvalidOperationException>(()=>source.CaptureRuntime(defs));var runtime=source.CaptureRuntime(defs);var actor=OutsidePlayerSaveData.Capture(source.Player);actor.Id=runtime.Id;Assert.IsTrue(source.RestoreSavedState(actor,runtime,null,defs));var recovered=OutsidePlayerSaveData.ForRecovery(source.Player);source.RecoverOutside(null);source.AcknowledgeRecovery(recovered);source.Player.SetHp(56);Assert.Throws<ArgumentException>(()=>source.RestoreSavedState(actor,runtime,null,defs));Assert.AreEqual(56,source.Player.CurrentHp);Assert.IsFalse(source.RestoreSavedState(recovered,null,null,defs));Assert.AreEqual(56,source.Player.CurrentHp);
            }
            using(var unknown=SelectionSession()){var cards=unknown.Cards;Assert.Throws<ArgumentException>(()=>unknown.CaptureRuntime());Assert.AreSame(cards,unknown.Cards);}
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)] public void 不正な外界保存個体は生きた個体を置き換える前に拒否する(int invalid)
        {
            using(var session=new OutsideExplorationSession()){var actor=new Olca.Core.Domain.PlayerCharacter(100);actor.SetHp(37);if(invalid==4){actor.SetElementResistances(Olca.Core.Domain.ElementResistances.Restore(150,0,0,0,null));actor.SetDepartureAbilities(new Olca.Core.Logic.Customization.ResolvedCustomizationAbilities(new Olca.Core.Logic.Customization.CustomizationAbilitiesDto{DefinitionId="raw139",Sources=System.Array.Empty<Olca.Core.Logic.Customization.CustomizationAbilitySourceDto>()}));}session.TryInitializePlayer(()=>actor);var data=Olca.Core.Domain.OutsidePlayerSaveData.Capture(actor);if(invalid==0)data.Version=2;else if(invalid==1)data.Id="unknown";else if(invalid==2)data.RawBaseElements=new int[3];else if(invalid==3)data.Player.Hp=0;else data.RawBaseElements[0]=151;Assert.Throws<System.ArgumentException>(()=>session.RestoreSavedPlayer(data,null));Assert.AreSame(actor,session.Player);Assert.AreEqual(37,actor.CurrentHp);}
        }
        [Test] public void 外界保存個体の差替えは永久能力と共有状態を保ち旧Actorを表示側へ残さない()
        {
            using(var session=SelectionSession()){
                var actor=new Olca.Core.Domain.PlayerCharacter(120,attackPower:13,statusResistances:new Olca.Core.Domain.TimedStatusResistances(80,20,30,40));actor.SetAttackGrowth(Olca.Core.Domain.AttackMilestoneGrowth.ForLevel(5));actor.SetDepartureAbilities(new Olca.Core.Logic.Customization.ResolvedCustomizationAbilities(new Olca.Core.Logic.Customization.CustomizationAbilitiesDto{DefinitionId="fixture139",Sources=new[]{new Olca.Core.Logic.Customization.CustomizationAbilitySourceDto{Kind="part",SourceId="slot139",ItemId="part139",Floating=true,Fire=7,Poison=10}}}));actor.SetElementResistances(Olca.Core.Domain.ElementResistances.Restore(150,-30,70,20,new[]{10,20,30,40}));actor.SetHp(37);actor.ApplyPoison("saved139",new Olca.Core.Domain.StatusEffect(Olca.Core.Domain.StatusEffectType.Poison,60000,2),600);session.TryInitializePlayer(()=>actor);var core=session.Core;var cards=session.Cards;var hand=System.Linq.Enumerable.ToArray(cards.Hand);using(var lease=session.AttachPresentation()){core.TickFrame(1);session.AdvancePlayerFrame();}var saved=Olca.Core.Domain.OutsidePlayerSaveData.Capture(actor);long frame=core.Frame,position=core.Position,gauge=core.CardGauge.CurrentUnits;
                Assert.IsTrue(session.RestoreSavedPlayer(saved,null));Assert.AreNotSame(actor,session.Player);Assert.AreSame(core,session.Core);Assert.AreSame(cards,session.Cards);CollectionAssert.AreEqual(hand,cards.Hand);Assert.AreEqual(frame,core.Frame);Assert.AreEqual(position,core.Position);Assert.AreEqual(gauge,core.CardGauge.CurrentUnits);Assert.AreEqual(150,session.Player.BaseElementResistances.Fire);Assert.AreEqual(80,session.Player.BaseStatusResistances.Poison);Assert.IsTrue(session.Player.DepartureAbilities.Floating);Assert.AreEqual(90,session.Player.StatusResistances.Poison);Assert.AreEqual("fixture139",session.Player.DepartureAbilities.Capture().DefinitionId);Assert.AreEqual(5,session.Player.AttackGrowth.Level);Assert.AreEqual(saved.Player.Poisons[0].RemainingUnits,session.Player.CapturePoisons()[0].RemainingUnits);actor.SetHp(1);
                using(var lease=session.AttachPresentation()){Assert.AreSame(session.Player,lease.Player);Assert.AreEqual(37,lease.Player.CurrentHp);Assert.IsFalse(session.RestoreSavedPlayer(saved,null));var next=saved.Copy();next.Id=System.Guid.NewGuid().ToString("N");Assert.Throws<System.InvalidOperationException>(()=>session.RestoreSavedPlayer(next,null));Assert.AreSame(session.Player,lease.Player);Assert.IsFalse(session.AdvancePlayerFrame());core.TickFrame(0);Assert.IsTrue(session.AdvancePlayerFrame());Assert.IsFalse(session.AdvancePlayerFrame());}
                var invalid=saved.Copy();invalid.Player.Hp=0;Assert.Throws<System.ArgumentException>(()=>session.RestoreSavedPlayer(invalid,null));Assert.AreEqual(37,session.Player.CurrentHp);
            }
        }
        [Test] public void 外界装備の差替えは同じ個体と一時状態とカードと時計を保ち補正を加算し直さない()
        {
            using(var s=SelectionSession()){
                var actor=new PlayerCharacter(120);actor.SetHp(37);actor.ApplyPoison("equipment225",new StatusEffect(StatusEffectType.Poison,60000,2),600);actor.SetInvincible(3000);s.TryInitializePlayer(()=>actor);
                var core=s.Core;var cards=s.Cards;var hand=cards.Hand.ToArray();long frame=core.Frame,position=core.Position,gauge=core.CardGauge.CurrentUnits;var poisons=actor.CapturePoisons();
                Olca.Core.Logic.Customization.ResolvedCustomizationAbilities Abilities(int fire)=>new Olca.Core.Logic.Customization.ResolvedCustomizationAbilities(new Olca.Core.Logic.Customization.CustomizationAbilitiesDto{DefinitionId="equipment225",Sources=new[]{new Olca.Core.Logic.Customization.CustomizationAbilitySourceDto{Kind="part",SourceId="slot225",ItemId="part225",Fire=fire,Floating=fire>0}}});
                using(var lease=s.AttachPresentation()){
                    Assert.IsTrue(s.TryApplyEquipment(Abilities(20)));Assert.AreSame(actor,lease.Player);Assert.AreEqual(20,actor.Resistances.Fire);Assert.IsTrue(actor.TerrainState.IsFloating);
                    Assert.IsTrue(s.TryApplyEquipment(Abilities(5)));Assert.AreEqual(5,actor.Resistances.Fire,"置換なので以前の20を累積しない");
                    Assert.IsTrue(s.TryApplyEquipment(new Olca.Core.Logic.Customization.ResolvedCustomizationAbilities(new Olca.Core.Logic.Customization.CustomizationAbilitiesDto{DefinitionId="equipment225",Sources=Array.Empty<Olca.Core.Logic.Customization.CustomizationAbilitySourceDto>()})));Assert.AreEqual(0,actor.Resistances.Fire);Assert.IsFalse(actor.TerrainState.IsFloating);
                    Assert.AreEqual(37,actor.CurrentHp);Assert.IsTrue(actor.IsInvincible);Assert.AreEqual(3000,actor.InvincibleDurationMs);Assert.AreEqual(poisons[0].RemainingUnits,actor.CapturePoisons()[0].RemainingUnits);Assert.AreSame(core,s.Core);Assert.AreSame(cards,s.Cards);CollectionAssert.AreEqual(hand,cards.Hand);Assert.AreEqual(frame,core.Frame);Assert.AreEqual(position,core.Position);Assert.AreEqual(gauge,core.CardGauge.CurrentUnits);
                }
                Assert.Throws<ArgumentException>(()=>OutsidePlayerSaveData.Capture(actor),"装備の状態保持と、未対応の無敵途中保存は区別する");actor.TickInvincible(3000);var saved=OutsidePlayerSaveData.Capture(actor);using(var cold=new OutsideExplorationSession()){Assert.IsTrue(cold.RestoreSavedPlayer(saved,null));Assert.IsTrue(cold.TryApplyEquipment(Abilities(7)));Assert.AreEqual(7,cold.Player.Resistances.Fire);}
                typeof(PlayerCharacter).GetMethod("FreezeDepartureState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(actor,null);Assert.IsFalse(s.CanReplaceEquipment);Assert.IsFalse(s.TryApplyEquipment(Abilities(99)));Assert.AreEqual(0,actor.Resistances.Fire,"攻略固定後は変更不可");
            }
        }
        [Test] public void 外界装備は未生成と終了済みSessionへ反映しない()
        {
            var s=new OutsideExplorationSession();Assert.IsFalse(s.CanReplaceEquipment);Assert.IsFalse(s.TryApplyEquipment(null));s.TryInitializePlayer(()=>new PlayerCharacter(100));s.Dispose();Assert.IsFalse(s.CanReplaceEquipment);Assert.IsFalse(s.TryApplyEquipment(null));
        }
        private static Olca.Core.Domain.Card[] CardFixture()=>System.Linq.Enumerable.ToArray(System.Linq.Enumerable.SelectMany(System.Linq.Enumerable.Range(0,5),id=>System.Linq.Enumerable.Select(System.Linq.Enumerable.Range(0,4),n=>new Olca.Core.Domain.Card("outside-fixture-"+id,"fixture",1,Olca.Core.Domain.CardRarity.Normal,Olca.Core.Domain.CardCategory.Attack,Olca.Core.Domain.ElementType.None,Olca.Core.Domain.CardSeries.None,1,"fixture"))));
        private static System.Collections.Generic.Dictionary<(string Id,Olca.Core.Domain.ExceedLevel Level),int> Owned(Olca.Core.Domain.Card[] cards)=>System.Linq.Enumerable.ToDictionary(System.Linq.Enumerable.GroupBy(cards,c=>(c.Id,c.ExceedLevel)),g=>g.Key,g=>System.Linq.Enumerable.Count(g));
        private static OutsideExplorationSession SelectionSession()
        {
            var source=CardFixture();var session=new OutsideExplorationSession();Assert.IsTrue(session.TryInitializeCards(source,Owned(source),new Olca.Tests.Mocks.MockRandomProvider(),out _));return session;
        }
        private static void SelectionSample(OutsideSelectionRepeat repeat,long time,bool previous=false,bool next=false,bool previousDown=false,bool nextDown=false,bool snapshot=false,long previousAt=0,long nextAt=0)
            =>repeat.Queue(time,previous,next,previousDown,nextDown,snapshot,previous||next,previousAt,nextAt);
        private static OutsideSelectionRepeat ReadySelection(OutsideExplorationCards cards)
        {
            var repeat=new OutsideSelectionRepeat();SelectionSample(repeat,0);repeat.AdvanceFrame(cards);return repeat;
        }
        [TestCase(false,false)][TestCase(true,false)][TestCase(false,true)][TestCase(true,true)]
        public void 外界巡回の純解放は選択変更を返さず反対保持の二十四フレーム待機を維持する(bool previous,bool otherHeld)
        {
            using(var session=SelectionSession()){
                var cards=session.Cards;var repeat=ReadySelection(cards);
                if(otherHeld){SelectionSample(repeat,1,previous:!previous,next:previous,previousDown:!previous,nextDown:previous);repeat.AdvanceFrame(cards);}
                SelectionSample(repeat,2,previous:previous||otherHeld,next:!previous||otherHeld,previousDown:previous,nextDown:!previous);Assert.IsTrue(repeat.AdvanceFrame(cards));int selected=cards.SelectedIndex;
                SelectionSample(repeat,3,previous:otherHeld&&!previous,next:otherHeld&&previous);Assert.IsFalse(repeat.AdvanceFrame(cards),"保持解放で選択は動いていない");Assert.AreEqual(selected,cards.SelectedIndex);
                for(int i=0;i<23;i++){Assert.IsFalse(repeat.AdvanceFrame(cards));Assert.AreEqual(selected,cards.SelectedIndex);}
                Assert.AreEqual(otherHeld,repeat.AdvanceFrame(cards));Assert.AreEqual(otherHeld?(selected+(previous?1:2))%3:selected,cards.SelectedIndex);
            }
        }
        [TestCase(false)][TestCase(true)] public void 外界巡回の純解放はカード予約を残し新しい反対押下は取り消す(bool press)
        {
            using(var s=Buffer160())using(var lease=s.AttachPresentation()){
                Start160(s);var repeat=ReadySelection(s.Cards);SelectionSample(repeat,1,next:true,nextDown:true);repeat.AdvanceFrame(s.Cards);s.Cards.TrySelect(s.Cards.Hand.ToList().FindIndex(c=>c.Id=="heal"));
                for(int i=1;i<=6;i++)Tick160(s,i==6);Assert.AreEqual(AttackReservationKind.Card,s.PendingAttack);
                SelectionSample(repeat,2,previous:press,previousDown:press);bool changed=repeat.AdvanceFrame(s.Cards);Assert.AreEqual(press,changed);Tick160(s,false,changed);Assert.AreEqual(press?AttackReservationKind.None:AttackReservationKind.Card,s.PendingAttack);
                for(int i=8;i<=15;i++)Tick160(s);Assert.AreEqual(press?30:50,s.Player.CurrentHp);
            }
        }
        [Test] public void 外界巡回は即時一回と二十四九フレームで端を循環する()
        {
            using(var session=SelectionSession()){
                var cards=session.Cards;var repeat=ReadySelection(cards);SelectionSample(repeat,1,previous:true,previousDown:true);repeat.AdvanceFrame(cards);Assert.AreEqual(2,cards.SelectedIndex);
                for(int i=0;i<23;i++)repeat.AdvanceFrame(cards);Assert.AreEqual(2,cards.SelectedIndex);repeat.AdvanceFrame(cards);Assert.AreEqual(1,cards.SelectedIndex);
                for(int i=0;i<8;i++)repeat.AdvanceFrame(cards);Assert.AreEqual(1,cards.SelectedIndex);repeat.AdvanceFrame(cards);Assert.AreEqual(0,cards.SelectedIndex);
                Assert.AreEqual(0,session.Core.Frame);Assert.AreEqual(6000,session.Core.CardGauge.CurrentUnits);Assert.AreEqual(17,cards.RemainingCount);
            }
        }
        [TestCase(false)] [TestCase(true)] public void 外界巡回の同時刻両押下は列挙順によらず次を一回採用する(bool reverse)
        {
            using(var session=SelectionSession()){
                var repeat=ReadySelection(session.Cards);
                SelectionSample(repeat,10,previous:!reverse,next:reverse,previousDown:!reverse,nextDown:reverse);
                SelectionSample(repeat,10,previous:true,next:true,previousDown:reverse,nextDown:!reverse);
                repeat.AdvanceFrame(session.Cards);Assert.AreEqual(1,session.Cards.SelectedIndex);
                for(int i=0;i<24;i++)repeat.AdvanceFrame(session.Cards);Assert.AreEqual(2,session.Cards.SelectedIndex);
            }
        }
        [Test] public void 外界巡回は後押し優先と優先解除後の反対保持待機を守る()
        {
            using(var session=SelectionSession()){
                var repeat=ReadySelection(session.Cards);SelectionSample(repeat,1,previous:true,previousDown:true);repeat.AdvanceFrame(session.Cards);Assert.AreEqual(2,session.Cards.SelectedIndex);
                SelectionSample(repeat,2,previous:true,next:true,nextDown:true);repeat.AdvanceFrame(session.Cards);Assert.AreEqual(0,session.Cards.SelectedIndex);
                SelectionSample(repeat,3,previous:true);repeat.AdvanceFrame(session.Cards);Assert.AreEqual(0,session.Cards.SelectedIndex);
                for(int i=0;i<23;i++)repeat.AdvanceFrame(session.Cards);Assert.AreEqual(0,session.Cards.SelectedIndex);repeat.AdvanceFrame(session.Cards);Assert.AreEqual(2,session.Cards.SelectedIndex);
            }
        }
        [Test] public void 外界巡回は同フレーム短押しを失わず初回保持を解除まで拒否する()
        {
            using(var session=SelectionSession()){
                var repeat=new OutsideSelectionRepeat();SelectionSample(repeat,1,next:true,snapshot:true);repeat.AdvanceFrame(session.Cards);for(int i=0;i<60;i++)repeat.AdvanceFrame(session.Cards);Assert.AreEqual(0,session.Cards.SelectedIndex);
                SelectionSample(repeat,2);SelectionSample(repeat,3,next:true,nextDown:true);SelectionSample(repeat,4);repeat.AdvanceFrame(session.Cards);Assert.AreEqual(1,session.Cards.SelectedIndex);
                for(int i=0;i<60;i++)repeat.AdvanceFrame(session.Cards);Assert.AreEqual(1,session.Cards.SelectedIndex);
            }
        }
        [TestCase(20,10,2)] [TestCase(10,20,1)] [TestCase(20,20,1)]
        public void 外界巡回の再開保持は新押下とせず時刻優先で二十四フレーム待つ(long previousAt,long nextAt,int expected)
        {
            using(var session=SelectionSession()){
                var repeat=new OutsideSelectionRepeat();repeat.Reset(true);SelectionSample(repeat,30,previous:true,next:true,snapshot:true,previousAt:previousAt,nextAt:nextAt);repeat.AdvanceFrame(session.Cards);Assert.AreEqual(0,session.Cards.SelectedIndex);
                for(int i=0;i<23;i++)repeat.AdvanceFrame(session.Cards);Assert.AreEqual(0,session.Cards.SelectedIndex);repeat.AdvanceFrame(session.Cards);Assert.AreEqual(expected,session.Cards.SelectedIndex);
            }
        }
        [Test] public void 外界巡回は入力禁止中の選択を進めず解除後の保持を継続する()
        {
            using(var session=SelectionSession()){
                var repeat=ReadySelection(session.Cards);SelectionSample(repeat,1,next:true,nextDown:true);repeat.AdvanceFrame(session.Cards,false);Assert.AreEqual(0,session.Cards.SelectedIndex);
                for(int i=0;i<24;i++)repeat.AdvanceFrame(session.Cards,false);Assert.AreEqual(0,session.Cards.SelectedIndex);
                for(int i=0;i<9;i++)repeat.AdvanceFrame(session.Cards);Assert.AreEqual(1,session.Cards.SelectedIndex);
            }
        }
        [TestCase(-1)] [TestCase(3)] [TestCase(int.MaxValue)]
        public void 外界の直接選択は初期左端と範囲を守りカードと時計を変更しない(int invalid)
        {
            var source=CardFixture();using(var session=new OutsideExplorationSession()){
                Assert.IsTrue(session.TryInitializeCards(source,Owned(source),new Olca.Tests.Mocks.MockRandomProvider(),out _));var cards=session.Cards;var hand=System.Linq.Enumerable.ToArray(cards.Hand);long gauge=session.Core.CardGauge.CurrentUnits;
                Assert.AreEqual(0,cards.SelectedIndex);Assert.AreSame(hand[0],cards.SelectedCard);Assert.IsTrue(cards.TrySelect(2));Assert.AreSame(hand[2],cards.SelectedCard);
                Assert.IsFalse(cards.TrySelect(invalid));Assert.AreEqual(2,cards.SelectedIndex);Assert.AreEqual(17,cards.RemainingCount);Assert.AreEqual(20,cards.TotalCount);CollectionAssert.AreEqual(hand,cards.Hand);Assert.AreEqual(gauge,session.Core.CardGauge.CurrentUnits);Assert.AreEqual(0,session.Core.Frame);
                var first=session.AttachPresentation();first.Dispose();var next=session.AttachPresentation();Assert.AreSame(cards,next.Cards);Assert.AreEqual(2,next.Cards.SelectedIndex);next.Dispose();
            }
        }
        [Test] public void 外界初期手札は独立した二十枚から三枚を引き表示借用と時計で再抽選しない()
        {
            var source=CardFixture();var random=new Olca.Tests.Mocks.MockRandomProvider();using(var session=new OutsideExplorationSession()){
                Assert.IsTrue(session.TryInitializeCards(source,Owned(source),random,out _));var cards=session.Cards;Assert.AreEqual(20,cards.TotalCount);Assert.AreEqual(17,cards.RemainingCount);Assert.AreEqual(3,cards.Hand.Count);
                foreach(var card in cards.Hand)foreach(var original in source)Assert.AreNotSame(original,card);
                var first=session.AttachPresentation();var hand=System.Linq.Enumerable.ToArray(cards.Hand);for(int n=0;n<120;n++)session.Core.TickFrame(0);first.Dispose();var next=session.AttachPresentation();Assert.AreSame(cards,next.Cards);CollectionAssert.AreEqual(hand,next.Cards.Hand);Assert.IsFalse(session.TryInitializeCards(source,Owned(source),random,out _));next.Dispose();Assert.IsFalse(session.TryInitializeCards(source,Owned(source),random,out _));
            }
        }
        [Test] public void 外界初回登録は所持と構築制限を共用し拒否で状態を作らない()
        {
            var source=CardFixture();var random=new Olca.Tests.Mocks.MockRandomProvider();using(var session=new OutsideExplorationSession()){
                Assert.IsFalse(session.TryInitializeCards(System.Array.Empty<Olca.Core.Domain.Card>(),Owned(source),random,out _));Assert.IsNull(session.Cards);
                Assert.IsFalse(session.TryInitializeCards(source,new System.Collections.Generic.Dictionary<(string,Olca.Core.Domain.ExceedLevel),int>(),random,out _));Assert.IsNull(session.Cards);
                using(var lease=session.AttachPresentation())Assert.IsFalse(session.TryInitializeCards(source,Owned(source),random,out _));Assert.IsNull(session.Cards);
                Assert.Throws<System.ArgumentNullException>(()=>session.TryInitializeCards(source,Owned(source),null,out _));Assert.IsNull(session.Cards);
                var over=(Olca.Core.Domain.Card[])source.Clone();over[4]=source[0];Assert.IsFalse(session.TryInitializeCards(over,Owned(over),random,out _));Assert.IsNull(session.Cards);
                Assert.IsTrue(session.TryInitializeCards(source,Owned(source),random,out _));
            }
        }
        [TestCase(1)] [TestCase(5)] [TestCase(90)]
        public void 論理フレームのまとめ方にかかわらず三二一は各三十で完了通知は一回(int batch)
        {
            var timer=new ExplorationResumeCountdown();timer.Begin();int finished=0;
            for(int start=0;start<90;start+=batch)for(int i=start;i<System.Math.Min(start+batch,90);i++)
            {Assert.AreEqual(3-i/30,timer.DisplayCount);if(timer.AdvanceFrame())finished++;}
            Assert.AreEqual(1,finished);Assert.AreEqual(0,timer.DisplayCount);Assert.IsFalse(timer.AdvanceFrame());
        }
        [Test] public void 再開連打は延長せず取消後だけ全長で始める()
        {
            var timer=new ExplorationResumeCountdown();Assert.IsFalse(timer.AdvanceFrame());timer.Begin();timer.AdvanceFrame();timer.Begin();Assert.AreEqual(89,timer.RemainingFrames);
            timer.Cancel();Assert.AreEqual(0,timer.DisplayCount);timer.Begin();Assert.AreEqual(90,timer.RemainingFrames);
        }
        [Test] public void 外界Sessionは表示借用を返して再表示しても同じ状態を保持し旧借用は新表示を閉じない()
        {
            var session=new OutsideExplorationSession();var first=session.AttachPresentation();Assert.IsTrue(first.IsCurrent);first.Dispose();Assert.IsFalse(session.IsPresented);Assert.IsFalse(session.IsEnded);
            var second=session.AttachPresentation();var third=session.AttachPresentation();Assert.IsFalse(second.IsCurrent);second.Dispose();Assert.IsTrue(third.IsCurrent);Assert.IsTrue(session.IsPresented);third.Dispose();Assert.IsFalse(session.IsPresented);
        }
        [Test] public void 外界SessionはRoot終了後の再表示と旧入力を受けない()
        {
            var session=new OutsideExplorationSession();var lease=session.AttachPresentation();session.Dispose();session.Dispose();Assert.IsTrue(session.IsEnded);Assert.IsFalse(lease.IsCurrent);Assert.IsFalse(session.IsPresented);lease.Dispose();Assert.Throws<System.ObjectDisposedException>(()=>session.AttachPresentation());
        }

        [TestCase(1)] [TestCase(10)] [TestCase(60)]
        public void 外界横移動は描画分割に依存せず六十Hzで進み停止と反転ができる(int parts)
        {
            var core=new OutsideExplorationCore(OutsideMovementDefinition.ValidationTerrain);var clock=new LogicalFrameClock();
            long consumed=0;
            for(int i=1;i<=parts;i++){long target=LogicalFrameClock.WallTicksPerSecond*i/parts;clock.Accumulate(target-consumed);consumed=target;clock.Drain((frame,ms)=>core.TickFrame(1));}
            Assert.AreEqual(60,core.Frame);Assert.AreEqual(14*OutsideMovementDefinition.UnitsPerWorldUnit,core.Position);
            long stopped=core.Position;for(int i=0;i<60;i++)core.TickFrame(0);Assert.AreEqual(stopped,core.Position);
            for(int i=0;i<60;i++)core.TickFrame(-1);Assert.AreEqual(core.Definition.Start,core.Position);Assert.AreEqual(-1,core.Facing);
        }
        [Test] public void 外界の境界で止まり逆入力は即座に離れ検証状態は表示借用と別に保持される()
        {
            var s=new OutsideExplorationSession();var lease=s.AttachPresentation();for(int i=0;i<1000;i++)s.Core.TickFrame(-1);Assert.AreEqual(0,s.Core.Position);
            lease.Dispose();long frame=s.Core.Frame;var next=s.AttachPresentation();Assert.AreSame(s.Core,next.Core);Assert.AreEqual(frame,next.Core.Frame);
            s.Core.TickFrame(1);Assert.Greater(s.Core.Position,0);for(int i=0;i<1000;i++)s.Core.TickFrame(1);Assert.AreEqual(s.Core.Definition.Width,s.Core.Position);
            s.Core.TickFrame(-1);Assert.Less(s.Core.Position,s.Core.Definition.Width);
        }
        [Test] public void 外界定義が受け付ける整数極値でも端から反対側へ桁あふれしない()
        {
            var core=new OutsideExplorationCore(new OutsideMovementDefinition("edge",long.MaxValue,long.MaxValue,long.MaxValue));
            core.TickFrame(1);Assert.AreEqual(long.MaxValue,core.Position);core.TickFrame(-1);Assert.Greater(core.Position,0);Assert.Less(core.Position,long.MaxValue);
            var left=new OutsideExplorationCore(new OutsideMovementDefinition("edge",long.MaxValue,0,long.MaxValue));left.TickFrame(-1);Assert.AreEqual(0,left.Position);left.TickFrame(1);Assert.Greater(left.Position,0);
        }
        [Test] public void 外界低速設定でも端から逆入力で離れ整数未満の余りを失わない()
        {
            var core=new OutsideExplorationCore(new OutsideMovementDefinition("slow",100,100,1));for(int i=0;i<60;i++)core.TickFrame(-1);Assert.AreEqual(99,core.Position);
            var left=new OutsideExplorationCore(new OutsideMovementDefinition("slow",100,0,1));for(int i=0;i<60;i++)left.TickFrame(1);Assert.AreEqual(1,left.Position);
        }

        [Test] public void 外界Idleは移動から停止するたびゼロで開始し停止中だけ進む()
        {
            var core=new OutsideExplorationCore(OutsideMovementDefinition.ValidationTerrain);
            Assert.AreEqual(0,core.IdleFrame);
            for(int cycle=0;cycle<4;cycle++){
                for(int i=0;i<17;i++)core.TickFrame(1);
                Assert.AreEqual(0,core.IdleFrame);core.TickFrame(0);
                Assert.AreEqual(0,core.IdleFrame);Assert.AreEqual(0,core.MovementFrame);
                for(int i=1;i<=13;i++){core.TickFrame(0);Assert.AreEqual(i,core.IdleFrame);}
            }
        }
        [Test] public void 外界Idleは着地と境界停止でもゼロから始まり表示再入で時計を変えない()
        {
            using(var session=new OutsideExplorationSession()){
                var core=session.Core;for(int i=0;i<19;i++)core.TickFrame(0);
                core.TickFrame(0,true,true);Assert.AreEqual(0,core.IdleFrame);
                for(int i=0;i<120&&!core.IsGrounded;i++)core.TickFrame(0,false,true);
                Assert.IsTrue(core.IsGrounded);Assert.AreEqual(0,core.IdleFrame);
                core.TickFrame(0);Assert.AreEqual(1,core.IdleFrame);
                var first=session.AttachPresentation();long frame=core.Frame;first.Dispose();
                var second=session.AttachPresentation();Assert.AreEqual(1,core.IdleFrame);Assert.AreEqual(frame,core.Frame);second.Dispose();
                while(core.Position>0)core.TickFrame(-1);
                core.TickFrame(-1);Assert.AreEqual(0,core.IdleFrame);
                core.TickFrame(-1);Assert.AreEqual(1,core.IdleFrame);
            }
        }

        [TestCase(1)] [TestCase(7)] [TestCase(60)]
        public void 外界ジャンプは保持で高くなり描画分割で軌道が変わらない(int parts)
        {
            var held=new OutsideExplorationCore(OutsideMovementDefinition.ValidationTerrain);var tap=new OutsideExplorationCore(OutsideMovementDefinition.ValidationTerrain);var clock=new LogicalFrameClock();long prior=0,peak=0,shortPeak=0;
            for(int i=1;i<=parts;i++){long target=2*LogicalFrameClock.WallTicksPerSecond*i/parts;clock.Accumulate(target-prior);prior=target;clock.Drain((f,ms)=>{held.TickFrame(1,f==1,true);tap.TickFrame(1,f==1,f==1);peak=System.Math.Max(peak,held.Height);shortPeak=System.Math.Max(shortPeak,tap.Height);});}
            Assert.AreEqual(186000,peak);Assert.Less(shortPeak,peak);Assert.IsTrue(held.IsGrounded);Assert.IsTrue(tap.IsGrounded);Assert.AreEqual(20*OutsideMovementDefinition.UnitsPerWorldUnit,held.Position);Assert.AreEqual(120,held.Frame);
        }
        [Test] public void 外界ジャンプは保持着地と空中押下で再ジャンプを予約しない()
        {
            var c=new OutsideExplorationCore(OutsideMovementDefinition.ValidationTerrain);c.TickFrame(0,true,true);for(int i=0;i<120;i++)c.TickFrame(0,false,true);Assert.IsTrue(c.IsGrounded);
            c.TickFrame(0,true,true);Assert.IsTrue(c.IsGrounded);c.TickFrame(0,false,false);c.TickFrame(0,true,true);Assert.Greater(c.Height,0);
            c.TickFrame(0,false,false);c.TickFrame(0,true,true);for(int i=0;i<120;i++)c.TickFrame(0,false,true);Assert.IsTrue(c.IsGrounded);
        }
        [Test] public void 外界空中状態はView借用終了で進まず再表示時も保持する()
        {
            var s=new OutsideExplorationSession();var a=s.AttachPresentation();s.Core.TickFrame(-1,true,true);long y=s.Core.Height,v=s.Core.VerticalVelocity,f=s.Core.Frame;a.Dispose();var b=s.AttachPresentation();Assert.AreSame(s.Core,b.Core);Assert.AreEqual(y,b.Core.Height);Assert.AreEqual(v,b.Core.VerticalVelocity);Assert.AreEqual(f,b.Core.Frame);b.Dispose();
        }
        private static OutsideExplorationCore LandingCore(params OutsideLandingSurface[] surfaces)=>new OutsideExplorationCore(new OutsideMovementDefinition("landing-test",32*60000,8*60000,6*60000,surfaces));
        private static void LandOnValidationTop(OutsideExplorationCore c){for(int i=0;i<80;i++){c.TickFrame(1,i==0,true);if(c.SupportId=="top")return;}Assert.Fail("検証上面へ着地しない");}
        [TestCase(1)] [TestCase(7)] [TestCase(120)]
        public void 外界上面接地は描画分割に依存せず下から通過して下降時だけ止まる(int parts)
        {
            var c=LandingCore(new OutsideLandingSurface("top",12*60000,16*60000,60000));var clock=new LogicalFrameClock();long prior=0;bool landed=false,passedBelow=false;
            for(int i=1;i<=parts;i++){long t=2*LogicalFrameClock.WallTicksPerSecond*i/parts;clock.Accumulate(t-prior);prior=t;clock.Drain((f,ms)=>{c.TickFrame(landed?0:1,f==1,true);if(c.VerticalVelocity>0&&c.Height<60000)passedBelow=true;if(c.SupportId=="top")landed=true;});}
            Assert.IsTrue(passedBelow);Assert.IsTrue(landed);Assert.IsTrue(c.IsGrounded);Assert.AreEqual("top",c.SupportId);Assert.AreEqual(60000,c.Height);Assert.AreEqual(0,c.VerticalVelocity);Assert.AreEqual(120,c.Frame);
        }
        [Test] public void 外界足場上の保持は再ジャンプせず新しい押下だけで飛び両端から落ちる()
        {
            foreach(int direction in new[]{-1,1}){var c=LandingCore(new OutsideLandingSurface("top",12*60000,16*60000,60000));LandOnValidationTop(c);for(int i=0;i<120;i++)c.TickFrame(0,false,true);Assert.AreEqual(60000,c.Height);Assert.AreEqual("top",c.SupportId);
                c.TickFrame(0,false,false);c.TickFrame(0,true,true);Assert.Greater(c.Height,60000);Assert.IsFalse(c.IsGrounded);for(int i=0;i<100;i++)c.TickFrame(0,false,true);Assert.AreEqual("top",c.SupportId);
                for(int i=0;i<80&&c.IsGrounded;i++)c.TickFrame(direction);Assert.IsFalse(c.IsGrounded);Assert.IsNull(c.SupportId);Assert.AreEqual(60000,c.Height);Assert.AreEqual(-400,c.VerticalVelocity);
                for(int i=0;i<60;i++)c.TickFrame(direction);Assert.AreEqual("floor",c.SupportId);Assert.AreEqual(0,c.Height);}
        }
        [Test] public void 外界重複上面は配列順でなく最初に横切る高さと識別子で決まる()
        {
            var low=new OutsideLandingSurface("low",0,32*60000,58000);var a=new OutsideLandingSurface("a",0,32*60000,60000);var b=new OutsideLandingSurface("b",0,32*60000,60000);
            foreach(var surfaces in new[]{new[]{low,b,a},new[]{a,low,b}}){var c=LandingCore(surfaces);for(int i=0;i<100;i++)c.TickFrame(0,i==0,true);Assert.AreEqual("a",c.SupportId);Assert.AreEqual(60000,c.Height);}
        }
        [Test] public void 外界上面の支持は高さと端を検証し旧入力配列の変更から独立する()
        {
            var top=new OutsideLandingSurface("top",12*60000,16*60000,60000);Assert.IsTrue(top.Contains(top.Left));Assert.IsTrue(top.Contains(top.Right));Assert.IsFalse(top.Contains(top.Left-1));Assert.IsFalse(top.Contains(top.Right+1));
            var input=new[]{top};var c=LandingCore(input);input[0]=new OutsideLandingSurface("other",0,32*60000,90000);LandOnValidationTop(c);Assert.AreEqual("top",c.SupportId);
            Assert.Throws<System.ArgumentException>(()=>LandingCore(top,top));Assert.Throws<System.ArgumentException>(()=>LandingCore(new OutsideLandingSurface("overflow",0,32*60000,long.MaxValue)));
        }
        [Test] public void 外界上面を同frameで横断し終点が面外なら検証モデルでは着地しない()
        {
            var c=new OutsideExplorationCore(new OutsideMovementDefinition("fast",100*60000,0,60*60000,new OutsideLandingSurface("thin",334000,338000,60000)));
            // 初めはその場で跳び、下降時だけ高速横移動する。狭い上面を飛び越してfloorへ戻る。
            for(int i=0;i<55;i++)c.TickFrame(i>=50?1:0,i==0,true);Assert.AreEqual(66000,c.Height);Assert.AreEqual(300000,c.Position);c.TickFrame(1,false,true);Assert.AreEqual(56000,c.Height);Assert.IsNull(c.SupportId);for(int i=0;i<64;i++)c.TickFrame(1,false,true);Assert.AreEqual("floor",c.SupportId);Assert.AreEqual(0,c.Height);
        }
        [Test] public void 外界支持面の識別子と位置は表示借用を返しても保持される()
        {
            var s=new OutsideExplorationSession();var first=s.AttachPresentation();for(int i=0;i<80&&s.Core.SupportId!="validation-top";i++)s.Core.TickFrame(1,i==0,true);Assert.AreEqual("validation-top",s.Core.SupportId);long y=s.Core.Height,f=s.Core.Frame,x=s.Core.Position;first.Dispose();var next=s.AttachPresentation();Assert.AreSame(s.Core,next.Core);Assert.AreEqual("validation-top",next.Core.SupportId);Assert.AreEqual(y,next.Core.Height);Assert.AreEqual(f,next.Core.Frame);Assert.AreEqual(x,next.Core.Position);next.Dispose();
        }
        [Test] public void 外界カメラ追従は既存の両端余白と狭いマップの中央を保つ()
        {
            var p=OutsideCameraPolicy.Follow;const long u=60000;
            Assert.AreEqual(4,p.ResolveHorizontalCenter(0,32*u,10));Assert.AreEqual(8,p.ResolveHorizontalCenter(8*u,32*u,10));Assert.AreEqual(28,p.ResolveHorizontalCenter(32*u,32*u,10));Assert.AreEqual(16,p.ResolveHorizontalCenter(8*u,32*u,40));
        }
        [Test] public void 外界固定カメラは移動で動かず画面比率とマップ範囲に応じて拘束する()
        {
            const long u=60000;var p=OutsideCameraPolicy.FixedAt(12*u);
            foreach(long x in new[]{0,8*u,16*u,32*u}){Assert.AreEqual(12,p.ResolveHorizontalCenter(x,32*u,10));Assert.AreEqual(12,p.ResolveHorizontalCenter(x,32*u,20));}
            Assert.AreEqual(4,OutsideCameraPolicy.FixedAt(0).ResolveHorizontalCenter(8*u,32*u,10));Assert.AreEqual(16,p.ResolveHorizontalCenter(8*u,32*u,40));
        }
        [Test] public void 外界カメラ設定は非表示だけで変更しView世代や位置と時計を初期化しない()
        {
            using(var s=new OutsideExplorationSession()){
                var core=s.Core;core.TickFrame(1);long x=core.Position,f=core.Frame;var fixedPolicy=OutsideCameraPolicy.FixedAt(12*60000);
                Assert.IsTrue(s.TryConfigureCamera(fixedPolicy));var a=s.AttachPresentation();Assert.AreSame(fixedPolicy,a.Camera);Assert.IsFalse(s.TryConfigureCamera(OutsideCameraPolicy.Follow));var b=s.AttachPresentation();a.Dispose();Assert.IsTrue(b.IsCurrent);Assert.AreSame(fixedPolicy,b.Camera);b.Dispose();Assert.AreEqual(x,core.Position);Assert.AreEqual(f,core.Frame);Assert.IsTrue(s.TryConfigureCamera(OutsideCameraPolicy.Follow));Assert.AreSame(OutsideCameraPolicy.Follow,s.Camera);
            }
        }
        [Test] public void 外界カメラ不正値と終了後の設定を拒否する()
        {
            const long u=60000;Assert.Throws<System.ArgumentOutOfRangeException>(()=>OutsideCameraPolicy.FixedAt(-1));var p=OutsideCameraPolicy.Follow;
            Assert.Throws<System.ArgumentOutOfRangeException>(()=>p.ResolveHorizontalCenter(0,32*u,float.NaN));Assert.Throws<System.ArgumentOutOfRangeException>(()=>p.ResolveHorizontalCenter(0,32*u,0));Assert.Throws<System.ArgumentOutOfRangeException>(()=>p.ResolveHorizontalCenter(-1,32*u,10));Assert.Throws<System.ArgumentOutOfRangeException>(()=>OutsideCameraPolicy.FixedAt(33*u).ResolveHorizontalCenter(0,32*u,10));
            var s=new OutsideExplorationSession();Assert.Throws<System.ArgumentNullException>(()=>s.TryConfigureCamera(null));Assert.Throws<System.ArgumentOutOfRangeException>(()=>s.TryConfigureCamera(OutsideCameraPolicy.FixedAt(33*u)));s.Dispose();Assert.Throws<System.ObjectDisposedException>(()=>s.TryConfigureCamera(p));
        }
        [TestCase(1)] [TestCase(7)] [TestCase(120)]
        public void 外界カードゲージは描画分割に依存せず移動ジャンプ中も六十Hzで回復する(int batch)
        {
            var core=new OutsideExplorationCore(OutsideMovementDefinition.ValidationTerrain);Assert.IsTrue(core.CardGauge.TrySpend(100));
            for(int i=0;i<120;i+=batch)for(int j=i;j<System.Math.Min(i+batch,120);j++)core.TickFrame(j<60?1:-1,j==0,j<24);
            Assert.AreEqual(20*OutsideCardGauge.UnitsPerPoint,core.CardGauge.CurrentUnits);Assert.AreEqual(120,core.Frame);
        }
        [Test] public void 外界カードゲージ不足と不正消費は残量を変えず回復に待ち時間を設けない()
        {
            var g=new OutsideCardGauge(100,10,20);Assert.IsFalse(g.TrySpend(21));Assert.AreEqual(1200,g.CurrentUnits);Assert.Throws<System.ArgumentOutOfRangeException>(()=>g.TrySpend(-1));Assert.IsTrue(g.TrySpend(20));g.AdvanceFrame();Assert.AreEqual(10,g.CurrentUnits);Assert.IsTrue(g.TrySpend(0));Assert.AreEqual(10,g.CurrentUnits);
        }
        [Test] public void 外界カードゲージ最大量変更は残量を維持し超過だけ切り捨てる()
        {
            var g=new OutsideCardGauge(100,10,80);g.AdvanceFrame();long amount=g.CurrentUnits;g.Configure(140,20);Assert.AreEqual(amount,g.CurrentUnits);g.Configure(50,0);Assert.AreEqual(3000,g.CurrentUnits);Assert.IsTrue(g.TrySpend(10));for(int i=0;i<120;i++)g.AdvanceFrame();Assert.AreEqual(2400,g.CurrentUnits);g.RestoreFull();Assert.AreEqual(3000,g.CurrentUnits);
        }
        [Test] public void 外界カードゲージは無効設定を原子的に拒否し表現上限でも溢れない()
        {
            var g=new OutsideCardGauge(100,10,80);Assert.Throws<System.ArgumentOutOfRangeException>(()=>g.Configure(0,10));Assert.Throws<System.ArgumentOutOfRangeException>(()=>g.Configure(200,-1));Assert.AreEqual(100,g.Maximum);Assert.AreEqual(10,g.RecoveryPerSecond);Assert.AreEqual(4800,g.CurrentUnits);Assert.Throws<System.ArgumentOutOfRangeException>(()=>new OutsideCardGauge(100,1,101));
            var large=new OutsideCardGauge(int.MaxValue,int.MaxValue,int.MaxValue);Assert.IsTrue(large.TrySpend(int.MaxValue));for(int i=0;i<61;i++)large.AdvanceFrame();Assert.AreEqual(large.MaximumUnits,large.CurrentUnits);
        }
        [Test] public void 外界カードゲージはView世代と切断で初期化せずSessionごとに独立する()
        {
            using(var a=new OutsideExplorationSession())using(var b=new OutsideExplorationSession()){a.Core.CardGauge.TrySpend(20);long amount=a.Core.CardGauge.CurrentUnits;var first=a.AttachPresentation();var second=a.AttachPresentation();first.Dispose();Assert.IsTrue(second.IsCurrent);second.Dispose();Assert.AreEqual(amount,a.Core.CardGauge.CurrentUnits);Assert.AreEqual(6000,b.Core.CardGauge.CurrentUnits);}
        }
        [TestCase(1,0,"0.9 / 1","1.0 / 1")] [TestCase(100,99,"99.9 / 100","100.0 / 100")]
        public void 外界ゲージ表示は整数コスト直前と満量直前に消費可能量を過大表示しない(int maximum,int initial,string before,string full)
        {
            var gauge=new OutsideCardGauge(maximum,1,initial);for(int i=0;i<59;i++)gauge.AdvanceFrame();long units=gauge.CurrentUnits;
            StringAssert.EndsWith(before,Olca.Presentation.Exploration.OutsideExplorationView.FormatCardGauge(gauge));Assert.AreEqual(units,gauge.CurrentUnits);Assert.IsFalse(gauge.TrySpend(maximum));
            gauge.AdvanceFrame();StringAssert.EndsWith(full,Olca.Presentation.Exploration.OutsideExplorationView.FormatCardGauge(gauge));Assert.IsTrue(gauge.TrySpend(maximum));Assert.AreEqual(0,gauge.CurrentUnits);
        }
        [Test] public void 外界の回復ポイントは二十枚全体を再装填し左端へ戻すが再表示だけでは変えない()
        {
            var source=CardFixture();using(var session=new OutsideExplorationSession()){
                session.TryInitializePlayer(()=>new Olca.Core.Domain.PlayerCharacter(100));Assert.IsTrue(session.TryInitializeCards(source,Owned(source),new Olca.Tests.Mocks.MockRandomProvider(),out _));var cards=session.Cards;cards.TrySelect(2);long revision=cards.HandRevision;var old=cards.Hand;session.RecoverOutside(OutsideTrialRoute.RecoveryPointId);Assert.AreSame(cards,session.Cards);Assert.AreEqual(revision+1,cards.HandRevision);Assert.AreEqual(0,cards.SelectedIndex);Assert.AreEqual(20,cards.TotalCount);Assert.AreEqual(17,cards.RemainingCount);Assert.AreEqual(3,cards.Hand.Count);Assert.AreNotSame(old,cards.Hand);using(var lease=session.AttachPresentation()){}Assert.AreEqual(revision+1,cards.HandRevision);
            }
        }
    }
}

namespace Olca.Tests {
 public class OutsideBombOcclusionTests {
  [TestCase(0,0,4,20,4,false)] [TestCase(0,0,4,5,4,true)] [TestCase(0,0,9,20,9,true)] [TestCase(0,0,1,20,1,true)]
  [TestCase(0,0,2,20,2,false)] [TestCase(0,0,8,20,8,false)]
  [TestCase(0,10,4,5,0,true)] [TestCase(0,10,4,15,0,false)] [TestCase(20,10,4,15,0,true)] [TestCase(20,10,4,5,0,false)]
  [TestCase(10,10,4,5,0,false)] [TestCase(0,0,4,10,4,false)] [TestCase(0,10,10,10,9,true)] [TestCase(0,10,10,10,0,false)]
  [TestCase(0,5,10,5,0,true)] [TestCase(0,10,9,20,0,true)] [TestCase(0,0,10,20,0,false)] [TestCase(0,0,10,20,9,true)]
  public void 爆風遮蔽の線分は壁高と端点と同Xと固定発射側を扱う(long source,long x,long y,long tx,long ty,bool expected){var walls=new[]{new OutsideValidationWall("wall",10,2,8)};Assert.AreEqual(expected,OutsideBombOcclusion.CanReach(walls,source,x,y,tx,ty));}
  [Test] public void 複数壁は一枚でも遮れば命中を拒否し壁なしは同じ範囲判定へ返す(){var walls=new[]{new OutsideValidationWall("low",10,2,8),new OutsideValidationWall("high",15,0,20)};Assert.IsFalse(OutsideBombOcclusion.CanReach(walls,0,0,9,20,9));Assert.IsTrue(OutsideBombOcclusion.CanReach(Array.Empty<OutsideValidationWall>(),0,0,9,20,9));Assert.IsTrue(OutsideBombOcclusion.CanReach(null,0,0,9,20,9));}
  [TestCase(0,10,10)] [TestCase(20,10,10)] [TestCase(10,10,10)]
  public void 壁面の横表示は投げた側へだけ広がり不明な側は閉じる(long source,long x,long wall){var bounds=OutsideBombOcclusion.HorizontalBounds(new[]{new OutsideValidationWall("wall",wall,0,20)},source,x,4);Assert.AreEqual(source>=wall?x:x-OutsideBombLaunchData.Radius,bounds.Left);Assert.AreEqual(source<=wall?x:x+OutsideBombLaunchData.Radius,bounds.Right);}
  [Test] public void 横表示は複数壁の間に収まり上端より上なら半径を維持する(){var walls=new[]{new OutsideValidationWall("l",9,0,8),new OutsideValidationWall("r",11,0,8)};Assert.AreEqual((9L,11L),OutsideBombOcclusion.HorizontalBounds(walls,0,10,8));Assert.AreEqual((10-OutsideBombLaunchData.Radius,10+OutsideBombLaunchData.Radius),OutsideBombOcclusion.HorizontalBounds(walls,0,10,9));}
 }
}
