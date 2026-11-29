using System;
using System.Reflection;
using System.Linq;
using Olca.Core.Logic.Battle;
using NUnit.Framework;
using Olca.Application.Battle;
using Olca.Application.Management;
using Olca.Core.Domain;
using Olca.Core.Logic.Dungeon;
using Olca.Core.Logic.Integration;
using Olca.Unity;
namespace Olca.Tests.Application
{
    public sealed class DungeonCoreFactoryTests
    {
        [Test] public void タイトル用未初期化Controllerは明示的な新盤面だけを返し汎用計画を変えない()
        {
            var go=new UnityEngine.GameObject("InitialBoardBoundary");go.SetActive(false);try{var controller=go.AddComponent<Olca.Application.Dungeon.DungeonBattleController>();Assert.IsNull(controller.CreateNewGameLoadout().InitialCustomization);var plan=controller.CreateTrialNewGameLoadout();Assert.AreEqual(TrialCustomizationDefinitions.BoardV2Id,plan.InitialCustomization.BoardId);Assert.AreEqual(9,plan.InitialCustomization.UnlockedCells.Length);Assert.IsEmpty(plan.InitialCustomization.OwnedParts);Assert.IsNull(controller.CreateNewGameLoadout().InitialCustomization);}finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test] public void 浮遊試用は独立routeと地形を登録し旧状態試用hashを保持する(){var cards=new SimpleCardFactory();var legacy=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(20,30,19),cards.CreateStarterDeck()).Definitions;var normal=new EnemyPoiseDefinition(30,18,180);var boss=new EnemyPoiseDefinition(60,18,180);var old=DungeonCoreFactory.CreateTrialStatusRoute(legacy,cards,normal,boss).RouteHash;var route=DungeonCoreFactory.CreateTrialFloatRoute(legacy,cards,normal,boss);var map=route.CreateInitialMap(0);Assert.AreEqual("trial-float-v1",route.RouteId);CollectionAssert.AreEqual(new[]{1,2,3},map.ExplorationTerrain.Select(t=>t.Cell));CollectionAssert.AreEqual(new[]{PanelType.Magma,PanelType.Ice,PanelType.Hole},map.ExplorationTerrain.Select(t=>t.Type));CollectionAssert.AreEqual(new[]{9,13},map.MapCells.Where(c=>c.Enemy!=null).Select(c=>c.Index));Assert.AreEqual(old,DungeonCoreFactory.CreateTrialStatusRoute(legacy,cards,normal,boss).RouteHash);map.ValidateFinalFloorForDeparture();}
        private sealed class TelegraphProbeProvider:IEnemyAIProvider
        {
            public EnemyAIRegistration Result;public int Calls;
            public EnemyAIRegistration Create(Enemy enemy,Olca.Core.Logic.CardEffects.ICardDatabase cards){Calls++;return Result;}
        }
        [Test] public void 予告fallbackは明示登録を維持し個体ごとに可変行動を分離する()
        {
            var probe=new TelegraphProbeProvider();var provider=new TrialTelegraphFallbackEnemyAI(probe);var enemy=new Enemy("missing","テスト",50,ElementType.None,new Vector2Int(3,0));
            var first=provider.Create(enemy,null);var second=provider.Create(enemy,null);Assert.AreNotSame(first,second);Assert.AreEqual(2,probe.Calls);
            var copy=typeof(EnemyAIRegistration).GetMethod("CopyInitialActions",BindingFlags.Instance|BindingFlags.NonPublic);
            var a=(System.Collections.Generic.List<IEnemyAIAction>)copy.Invoke(first,null);var b=(System.Collections.Generic.List<IEnemyAIAction>)copy.Invoke(second,null);
            Assert.IsInstanceOf<TelegraphedBasicAttackAction>(a[0]);Assert.AreNotSame(a[0],b[0]);probe.Result=first;Assert.AreSame(first,provider.Create(enemy,null));
        }
        [TestCase(false)] [TestCase(true)] public void 標準Rootだけが予告fallbackを登録し外部providerと再入を変えない(bool custom)
        {
            var go=new UnityEngine.GameObject("TelegraphControllerBoundary");go.SetActive(false);
            try{
                var controller=go.AddComponent<Olca.Application.Dungeon.DungeonBattleController>();var probe=new TelegraphProbeProvider();if(custom)controller.ConfigureEnemyAIProvider(probe);
                var configure=controller.GetType().GetMethod("ConfigureDefaultTrialEnemyAI",BindingFlags.Instance|BindingFlags.NonPublic);configure.Invoke(controller,null);
                var field=controller.GetType().GetField("enemyAIProvider",BindingFlags.Instance|BindingFlags.NonPublic);var value=field.GetValue(controller);
                if(custom)Assert.AreSame(probe,value);else Assert.IsInstanceOf<TrialTelegraphFallbackEnemyAI>(value);
                configure.Invoke(controller,null);Assert.AreSame(value,field.GetValue(controller));
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)][TestCase(6)] public void 外界持込みは状態予約を捕捉し未確定frameは無変更で拒否する(int kind)
        {
            var actor=new PlayerCharacter(100);actor.SetHp(37);if(kind==0)actor.ApplyParalysis(30);if(kind==1)actor.ApplyConfusion(30);if(kind==2)actor.ApplyBlindness(30);var flags=BindingFlags.Instance|BindingFlags.NonPublic;if(kind==3)typeof(PlayerCharacter).GetMethod("BeginHpFrame",flags).Invoke(actor,null);if(kind>=4)typeof(PlayerCharacter).GetMethod("Begin"+new[]{"Paralysis","Confusion","Blindness"}[kind-4]+"Frame",flags).Invoke(actor,new object[]{false});
            try{if(kind<3){var before=actor.CaptureTimedAilments();var captured=OutsideDepartureVitals.Capture(actor,false);Assert.IsTrue(PlayerTimedAilmentsDto.Same(before,captured.TimedAilments));Assert.IsTrue(PlayerTimedAilmentsDto.Same(before,actor.CaptureTimedAilments()));}else Assert.Throws<ArgumentException>(()=>OutsideDepartureVitals.Capture(actor,false));Assert.AreEqual(37,actor.CurrentHp);Assert.AreEqual(100,actor.MaxHp);}finally{if(kind==3){typeof(PlayerCharacter).GetMethod("CommitHpFrame",flags).Invoke(actor,null);typeof(PlayerCharacter).GetMethod("PublishHpFrame",flags).Invoke(actor,null);}if(kind>=4)typeof(PlayerCharacter).GetMethod("End"+new[]{"Paralysis","Confusion","Blindness"}[kind-4]+"Frame",flags).Invoke(actor,new object[]{false});}
        }
        [Test] public void 外界持込みは死亡個体とnullを初回再挑戦とも拒否する(){var p=new PlayerCharacter(100);p.TakeDamage(99999);foreach(bool retry in new[]{false,true}){Assert.Throws<ArgumentException>(()=>OutsideDepartureVitals.Capture(p,retry));Assert.Throws<ArgumentException>(()=>OutsideDepartureVitals.Capture(null,retry));}}
        private static PlayerTimedAilmentsDto Ailments136()=>new PlayerTimedAilmentsDto{Paralysis=new PlayerTimedAilmentDto{RemainingUnits=1475,DisplayFrames=30},Confusion=new PlayerTimedAilmentDto{RemainingUnits=1425,DisplayFrames=29},Blindness=new PlayerTimedAilmentDto{RemainingUnits=1375,DisplayFrames=28}};
        [Test] public void 時間状態は端数と耐性適用済み値とコピー分離をcheckpointへ保持する()
        {
            var actor=new PlayerCharacter(100);actor.SetHp(37);var state=Ailments136();actor.RestoreTimedAilments(state);state.Paralysis.RemainingUnits=0;Assert.AreEqual(1475,actor.CaptureTimedAilments().Paralysis.RemainingUnits);
            var map=DungeonConfig.CreateTestDungeon(6,1,2);var defs=new CheckpointDefinitions("ailment136",map);var session=new DungeonCheckpointSession(defs,new MemoryCheckpointStore(defs));var factory=new DungeonCoreFactory(new UnityRandomProvider(7),new UnityLogger(),()=>new SimpleCardFactory());factory.CreatePreview(map,actor,new Deck(),session);var dto=session.Store.Read();Assert.IsTrue(CheckpointCodec.TryRestore(dto,defs,out var loaded,out var error),error);Assert.AreEqual(37,loaded.Player.CurrentHp);Assert.IsTrue(PlayerTimedAilmentsDto.Same(actor.CaptureTimedAilments(),loaded.Player.CaptureTimedAilments()));dto.Player.TimedAilments.Confusion.RemainingUnits=1;Assert.AreEqual(1425,loaded.Player.CaptureTimedAilments().Confusion.RemainingUnits);
            var resistant=new PlayerCharacter(100,statusResistances:new TimedStatusResistances(0,100,100,100));resistant.RestoreTimedAilments(actor.CaptureTimedAilments());Assert.IsTrue(resistant.IsParalyzed&&resistant.IsConfused&&resistant.IsBlind);
            using(var outside=new OutsideExplorationSession()){outside.TryInitializePlayer(()=>resistant);using(var lease=outside.AttachPresentation()){outside.Core.TickFrame(0);outside.AdvancePlayerFrame();}}Assert.AreEqual(1425,resistant.CaptureTimedAilments().Paralysis.RemainingUnits);Assert.AreEqual(1375,resistant.CaptureTimedAilments().Confusion.RemainingUnits);Assert.AreEqual(1325,resistant.CaptureTimedAilments().Blindness.RemainingUnits);
        }
        [Test] public void 未反映付与と解除は復元だけでは実行せず次論理frameに適用する()
        {
            var source=new PlayerCharacter(100);source.ApplyParalysis(30);source.ApplyConfusion(31);source.ApplyBlindness(32);var saved=source.CaptureTimedAilments();var target=new PlayerCharacter(100);target.RestoreTimedAilments(saved);Assert.IsFalse(target.IsParalyzed||target.IsConfused||target.IsBlind);Assert.AreEqual(30,target.CaptureTimedAilments().Paralysis.PendingFrames);
            using(var outside=new OutsideExplorationSession()){outside.TryInitializePlayer(()=>target);using(var lease=outside.AttachPresentation()){outside.Core.TickFrame(0);outside.AdvancePlayerFrame();Assert.IsTrue(target.IsParalyzed&&target.IsConfused&&target.IsBlind);Assert.AreEqual(29,target.ParalysisRemainingFrames);target.ClearParalysis();target.ClearConfusion();target.ClearBlindness();var clearing=target.CaptureTimedAilments();var restored=new PlayerCharacter(100);restored.RestoreTimedAilments(clearing);Assert.IsTrue(PlayerTimedAilmentsDto.Same(clearing,restored.CaptureTimedAilments()));using(var resumed=new OutsideExplorationSession()){resumed.TryInitializePlayer(()=>restored);using(var resumedLease=resumed.AttachPresentation()){resumed.Core.TickFrame(0);resumed.AdvancePlayerFrame();}}Assert.IsNull(restored.CaptureTimedAilments());Assert.IsTrue(target.IsParalyzed&&target.IsConfused&&target.IsBlind);outside.Core.TickFrame(0);outside.AdvancePlayerFrame();Assert.IsNull(target.CaptureTimedAilments());}}
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)] public void 不正な時間状態は復元前に拒否し既存個体を変えない(int kind)
        {
            var actor=new PlayerCharacter(100);actor.RestoreTimedAilments(Ailments136());var before=actor.CaptureTimedAilments();var invalid=Ailments136();if(kind==0)invalid.Version=2;if(kind==1)invalid.Blindness=null;if(kind==2)invalid.Paralysis.RemainingUnits=-1;if(kind==3)invalid.Confusion.PendingFrames=0;if(kind==4)invalid.Blindness.InterruptPending=true;Assert.Throws<ArgumentException>(()=>actor.RestoreTimedAilments(invalid));Assert.IsTrue(PlayerTimedAilmentsDto.Same(before,actor.CaptureTimedAilments()));
        }
        [TestCase(false)] [TestCase(true)] public void 通常生成と凍結preview_既存の加工System構成を区別する(bool preview)
        {
            int definitions=0;var factory=new DungeonCoreFactory(new UnityRandomProvider(7),new UnityLogger(),()=>{definitions++;return new SimpleCardFactory();});
            var settings=new ClearReturnSettings{BaseMaxHp=37,HpPerLevel=6};var player=factory.CreatePlayer(settings,3,2,20);
            Assert.AreEqual(49,player.MaxHp);var map=DungeonConfig.CreateTestDungeon(6,1,2);var deck=new Deck();
            var core=preview?factory.CreatePreview(map,player,deck,null):factory.Create(new DungeonCoreFactory.Launch{Map=map,Player=player,Deck=deck});
            Assert.AreEqual(preview?0:1,definitions);
            foreach(string name in new[]{"exceedSystem","tuningSystem","fusionSystem"}){
                var value=core.Dungeon.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(core.Dungeon);
                Assert.AreEqual(!preview,value!=null,name);
            }
        }
        private static T ProcessingSystem<T>(DungeonCoreFactory.Processing processing,string name)
            =>(T)typeof(DungeonCoreFactory.Processing).GetProperty(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(processing);
        private static object Field(object value,string name)
            =>value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value);
        [Test] public void 加工組立内は同じ定義元を共有し別組立と生成カード個体は分離する()
        {
            int calls=0;
            var factory=new DungeonCoreFactory(new SeededBattleRandom(7),new UnityLogger(),()=>{
                calls++;return new SimpleCardFactory(new CardPoiseSettings(15+calls,20+calls,30+calls));
            });
            var first=factory.CreateProcessing();Assert.AreEqual(1,calls);
            var exceed=ProcessingSystem<ExceedSystem>(first,"Exceed");var tuning=ProcessingSystem<TuningSystem>(first,"Tuning");var fusion=ProcessingSystem<FusionSystem>(first,"Fusion");
            Assert.AreSame(first.Cards,Field(exceed,"cardFactory"));Assert.AreSame(first.Cards,((Delegate)Field(tuning,"definitionProvider")).Target);
            Assert.AreSame(first.Cards,Field(fusion,"cardFactory"));Assert.AreSame(first.Cards,Field(Field(fusion,"recipeProvider"),"cardFactory"));
            // delegateが組立ごとに別設定を返しても、一つの組立内の融合元定義は一致する。
            var result=fusion.Execute(new[]{first.Cards.CreateById(SimpleCardFactory.Sword),first.Cards.CreateById(SimpleCardFactory.Bomb)});
            Assert.IsTrue(result.IsSuccess,result.ErrorMessage);Assert.AreEqual(CollectionDisplay.DefinitionHash(first.Cards.CreateById(SimpleCardFactory.FireSword)),CollectionDisplay.DefinitionHash(result.ResultCard));
            var a=first.Cards.CreateById(SimpleCardFactory.Sword);var b=first.Cards.CreateById(SimpleCardFactory.Sword);
            Assert.AreNotSame(a,b);Assert.AreNotSame(a.Modifier,b.Modifier);a.Modifier.BonusDamage=123;
            Assert.AreEqual(30,b.GetFinalPower());Assert.AreEqual(30,first.Cards.CreateById(SimpleCardFactory.Sword).GetFinalPower());
            var second=factory.CreateProcessing();Assert.AreEqual(2,calls);Assert.AreNotSame(first.Cards,second.Cards);
            Assert.AreEqual(16,first.Cards.CreateById(SimpleCardFactory.Sword).PoiseDamage);Assert.AreEqual(17,second.Cards.CreateById(SimpleCardFactory.Sword).PoiseDamage);
        }
        [Test] public void 共有後も既存定義hashと加工結果と未登録拒否を維持する()
        {
            var expected=new SimpleCardFactory();var factory=new DungeonCoreFactory(new SeededBattleRandom(7),new UnityLogger(),()=>new SimpleCardFactory());var p=factory.CreateProcessing();
            CollectionAssert.AreEqual(expected.CollectionCards.Select(CollectionDisplay.DefinitionHash).OrderBy(x=>x),p.Cards.CollectionCards.Select(CollectionDisplay.DefinitionHash).OrderBy(x=>x));
            var exceed=ProcessingSystem<ExceedSystem>(p,"Exceed");var tuning=ProcessingSystem<TuningSystem>(p,"Tuning");var fusion=ProcessingSystem<FusionSystem>(p,"Fusion");
            var sword=p.Cards.CreateById(SimpleCardFactory.Sword);string source=CollectionDisplay.DefinitionHash(sword);
            var upgraded=exceed.Execute(sword,p.Cards.CreateById(SimpleCardFactory.Sword));Assert.IsTrue(upgraded.IsSuccess,upgraded.ErrorMessage);Assert.AreEqual(45,upgraded.ResultCard.GetFinalPower());
            Assert.AreEqual(CollectionDisplay.DefinitionHash(expected.CreateExceeded(expected.CreateById(SimpleCardFactory.Sword),ExceedLevel.Lv1)),CollectionDisplay.DefinitionHash(upgraded.ResultCard));
            var tuned=tuning.Execute(sword,p.Cards.CreateById(SimpleCardFactory.Tuning));Assert.IsTrue(tuned.IsSuccess,tuned.ErrorMessage);Assert.AreEqual(40,tuned.ResultCard.GetFinalPower());Assert.AreEqual(source,CollectionDisplay.DefinitionHash(sword));
            var fused=fusion.Execute(new[]{sword,p.Cards.CreateById(SimpleCardFactory.Bomb)});Assert.IsTrue(fused.IsSuccess,fused.ErrorMessage);Assert.AreEqual(60,fused.ResultCard.GetFinalPower());Assert.AreEqual(CollectionDisplay.DefinitionHash(expected.CreateById(SimpleCardFactory.FireSword)),CollectionDisplay.DefinitionHash(fused.ResultCard));
            Assert.IsTrue(exceed.HasResultDefinition(p.Cards.CreateById(SimpleCardFactory.Bomb)));Assert.IsFalse(exceed.HasResultDefinition(p.Cards.CreateById(SimpleCardFactory.Heal)));Assert.IsFalse(fusion.Validate(new[]{p.Cards.CreateById(SimpleCardFactory.Bomb),p.Cards.CreateById(SimpleCardFactory.Shield)}).IsValid);
        }
        [TestCase(37)] [TestCase(83)] public void 報酬表示は確定済みHPを更新し枚数非表示と保存と進行を変えない(int hp)
        {
            var host=new UnityEngine.GameObject("reward-hud-test");host.SetActive(false);
            var controller=host.AddComponent<Olca.Application.Dungeon.DungeonBattleController>();
            var hudObject=new UnityEngine.GameObject("hud",typeof(UnityEngine.RectTransform));hudObject.transform.SetParent(host.transform,false);
            var hud=hudObject.AddComponent<Olca.Presentation.Dungeon.DungeonHudView>();
            var countObject=new UnityEngine.GameObject("deck",typeof(UnityEngine.RectTransform),typeof(UnityEngine.UI.Text));countObject.transform.SetParent(hud.transform,false);
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            try {
                typeof(Olca.Presentation.Dungeon.DungeonHudView).GetField("deckCountText",flags).SetValue(hud,countObject.GetComponent<UnityEngine.UI.Text>());
                var cards=new SimpleCardFactory();var deck=cards.CreateStarterDeck();var map=DungeonConfig.CreateTestDungeon(8,1,3);var checkpoint=DungeonCheckpointSession.CreateDefault(map,deck);
                var factory=new DungeonCoreFactory(new SeededBattleRandom(173),new Olca.Tests.Mocks.MockLogger(),()=>cards);var actor=new PlayerCharacter(100);var core=factory.CreatePreview(map,actor,deck,checkpoint);
                typeof(Olca.Application.Dungeon.DungeonBattleController).GetField("manager",flags).SetValue(controller,core);
                typeof(Olca.Application.Dungeon.DungeonBattleController).GetField("dungeonHudView",flags).SetValue(controller,hud);
                var update=typeof(Olca.Application.Dungeon.DungeonBattleController).GetMethod("UpdateViews",flags);update.Invoke(controller,null);
                var label=(UnityEngine.UI.Text)typeof(Olca.Presentation.Dungeon.DungeonHudView).GetField("hpText",flags).GetValue(hud);Assert.AreEqual("HP: 100 / 100",label.text);
                // 状態変更は表示だけを検証するfixture。通常撃破の実証には使わない。
                actor.SetHp(hp);typeof(DungeonBattleManager).GetField("currentPhase",flags).SetValue(core,GamePhase.CardReward);
                var before=PortableCheckpointJson.Serialize(checkpoint.Store.Read());float position=core.Dungeon.PlayerPosition;
                update.Invoke(controller,null);update.Invoke(controller,null);
                Assert.AreEqual($"HP: {hp} / 100",label.text);Assert.IsFalse(countObject.activeSelf);Assert.AreEqual(hp,actor.CurrentHp);Assert.AreEqual(GamePhase.CardReward,core.CurrentPhase);Assert.AreEqual(position,core.Dungeon.PlayerPosition);CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(checkpoint.Store.Read()));
            } finally { controller.StopManagedHost();UnityEngine.Object.DestroyImmediate(host); }
        }
        [TestCase(false)] [TestCase(true)] public void 復帰候補作成_現Coreと保存を変えず確定済み敗北は拒否する(bool ended)
        {
            var cards=new SimpleCardFactory();var deck=cards.CreateStarterDeck();var map=DungeonConfig.CreateTestDungeon(6,1,2);
            int definitions=0;var checkpoint=DungeonCheckpointSession.CreateDefault(map,deck);var factory=new DungeonCoreFactory(new UnityRandomProvider(7),new UnityLogger(),()=>{definitions++;return new SimpleCardFactory();});
            var current=factory.CreatePreview(map,new PlayerCharacter(100),deck,checkpoint);var before=PortableCheckpointJson.Serialize(checkpoint.Store.Read());
            var flow=new DungeonCheckpointFlow(factory);var receipts=ended?new[]{new ClearReceipt{RunId=checkpoint.RunId,Outcome=RunReturnOutcome.Defeated}}:Array.Empty<ClearReceipt>();
            bool prepared=flow.TryPrepare(checkpoint,null,null,()=>receipts,out var result,out var error);
            Assert.AreEqual(!ended,prepared,error);Assert.AreEqual(1,definitions);Assert.IsFalse(current.IsSuspended);CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(checkpoint.Store.Read()));
            if(ended)Assert.IsNull(result);else{Assert.AreNotSame(current,result.Core);Assert.AreSame(checkpoint,result.Checkpoint);Assert.IsNull(result.Route);result.Core.SuspendForCheckpoint();}
        }
    }
}

namespace Olca.Tests.Application
{
    using System.Collections;
    using System.Collections.Generic;
    using Olca.Application.Dungeon;
    public sealed class SavedDeckResolutionTests
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private sealed class TimingCounter:IReadOnlyDictionary<string,PlayerAttackTiming>
        {
            private readonly Dictionary<string,PlayerAttackTiming> values=new Dictionary<string,PlayerAttackTiming>();
            public int Enumerations;
            public void Set(string id,PlayerAttackTiming value)=>values[id]=value;
            public PlayerAttackTiming this[string key]=>values[key];public IEnumerable<string> Keys=>values.Keys;public IEnumerable<PlayerAttackTiming> Values=>values.Values;public int Count=>values.Count;
            public bool ContainsKey(string key)=>values.ContainsKey(key);public bool TryGetValue(string key,out PlayerAttackTiming value)=>values.TryGetValue(key,out value);
            public IEnumerator<KeyValuePair<string,PlayerAttackTiming>> GetEnumerator(){Enumerations++;return values.GetEnumerator();}IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
        }
        private sealed class Store:IClearReturnStore,INewClearReturnStore
        {
            public ClearReturnProfile Value=new ClearReturnProfile();public int Writes;public bool IsNewProfile=>Writes==0;
            public ClearReturnProfile Read(out string error){error=null;return Value.Copy();}
            public bool TryWrite(long revision,ClearReturnProfile next,out string error){error=null;Assert.AreEqual(Value.Revision,revision);ClearReturnProfile.Validate(next);Value=next.Copy();Writes++;return true;}
        }
        private sealed class Context:IDisposable
        {
            public readonly UnityEngine.GameObject Host=new UnityEngine.GameObject("SavedDeckResolution");
            public readonly TimingCounter Timings=new TimingCounter();public readonly Store Store=new Store();
            public readonly DungeonBattleController Controller;public readonly ClearReturnSession Session;public readonly string[] Hashes;
            public SavedDepartureDeck Saved=>Session.Snapshot.SavedDecks.Single();
            public Context(){Host.SetActive(false);try{Controller=Host.AddComponent<DungeonBattleController>();typeof(DungeonBattleController).GetField("configuredCardTimings",Private).SetValue(Controller,Timings);
                var factory=(SimpleCardFactory)typeof(DungeonBattleController).GetMethod("CreateCardFactory",Private).Invoke(Controller,null);var starter=factory.CreateStarterDeck().GetAllCards();Hashes=starter.Select(CollectionDisplay.DefinitionHash).ToArray();Session=new ClearReturnSession(Store,definitions:factory.CollectionCards);Assert.IsTrue(Session.InitializeStarter(starter),Session.Error);typeof(DungeonBattleController).GetField("clearReturnSession",Private).SetValue(Controller,Session);Timings.Enumerations=0;}catch{Dispose();throw;}}
            public bool Resolve(SavedDepartureDeck saved,out Deck deck,out string error){var args=new object[]{saved,null,null};bool result=(bool)typeof(DungeonBattleController).GetMethod("TryResolveSavedDeck",Private).Invoke(Controller,args);deck=(Deck)args[1];error=(string)args[2];return result;}
            public void Replace(ClearReturnProfile profile){ClearReturnProfile.Validate(profile);Store.Value=profile.Copy();Assert.IsTrue(Session.Reload(),Session.Error);Timings.Enumerations=0;}
            public void Dispose(){try{if(Controller!=null){Controller.StopManagedHost();foreach(var name in new[]{"logicalLoop","dialogueLoop","explorationResumeLoop"}){var loop=typeof(DungeonBattleController).GetField(name,Private).GetValue(Controller);Assert.IsTrue((bool)typeof(UnityLogicalLoop).GetField("disposed",Private).GetValue(loop),name+"未解放");}}}finally{UnityEngine.Object.DestroyImmediate(Host);}}
        }
        [Test] public void 保存20枚の解決は定義組立一回で順序と個体分離と保存を保つ()
        {
            using(var c=new Context()){
                var before=PortableCheckpointJson.Encode(c.Session.Snapshot);int writes=c.Store.Writes;Assert.IsTrue(c.Resolve(c.Saved,out var deck,out var error),error);Assert.AreEqual(1,c.Timings.Enumerations);
                var cards=deck.GetAllCards();CollectionAssert.AreEqual(c.Hashes,cards.Select(CollectionDisplay.DefinitionHash));Assert.AreEqual(20,cards.Count);
                for(int i=0;i<cards.Count;i++)for(int j=i+1;j<cards.Count;j++){Assert.AreNotSame(cards[i],cards[j]);Assert.AreNotSame(cards[i].Modifier,cards[j].Modifier);}
                cards[0].Modifier.BonusDamage=7;Assert.IsTrue(cards.Skip(1).All(x=>x.Modifier.BonusDamage==0));
                c.Timings.Enumerations=0;Assert.IsTrue(c.Resolve(c.Saved,out var fresh,out error),error);Assert.AreEqual(1,c.Timings.Enumerations);CollectionAssert.AreEqual(c.Hashes,fresh.GetAllCards().Select(CollectionDisplay.DefinitionHash));
                CollectionAssert.AreEqual(before,PortableCheckpointJson.Encode(c.Session.Snapshot));Assert.AreEqual(writes,c.Store.Writes);
            }
        }
        [Test] public void 構築条件不成立は定義を組み立てず拒否する()
        {
            using(var c=new Context()){
                var before=PortableCheckpointJson.Encode(c.Session.Snapshot);Assert.IsFalse(c.Resolve(null,out _,out _));
                var shortDeck=c.Saved;shortDeck.Cards=shortDeck.Cards.Take(19).ToArray();Assert.IsFalse(c.Resolve(shortDeck,out _,out _));
                var unknown=c.Saved;unknown.Cards[0].Id="unregistered";Assert.IsFalse(c.Resolve(unknown,out _,out _));Assert.AreEqual(0,c.Timings.Enumerations);CollectionAssert.AreEqual(before,PortableCheckpointJson.Encode(c.Session.Snapshot));
            }
        }
        [Test] public void 保存の未登録hashは同IDの別定義へ置換せず拒否する()
        {
            using(var c=new Context()){
                var profile=c.Session.Snapshot;string missing=new string('F',64);profile.Owned.Single(x=>x.Id==SimpleCardFactory.Sword).DefinitionHash=missing;
                foreach(var slot in profile.SavedDecks.Single().Cards.Where(x=>x.Id==SimpleCardFactory.Sword))slot.DefinitionKey=missing;c.Replace(profile);
                var before=PortableCheckpointJson.Encode(c.Session.Snapshot);Assert.IsFalse(c.Resolve(c.Saved,out var deck,out var error));Assert.IsNull(deck);StringAssert.Contains("未特定",error);Assert.AreEqual(1,c.Timings.Enumerations);CollectionAssert.AreEqual(before,PortableCheckpointJson.Encode(c.Session.Snapshot));
            }
        }
        [Test] public void 旧メタデータkeyの保存も既存の定義と順序で解決する()
        {
            using(var c=new Context()){
                var profile=c.Session.Snapshot;foreach(var row in profile.Owned)row.DefinitionHash=null;
                foreach(var slot in profile.SavedDecks.Single().Cards)slot.DefinitionKey=OwnedDefinition.Key(profile.Owned.Single(x=>x.Id==slot.Id&&x.Level==slot.Level));c.Replace(profile);
                var before=PortableCheckpointJson.Encode(c.Session.Snapshot);Assert.IsTrue(c.Resolve(c.Saved,out var deck,out var error),error);Assert.AreEqual(1,c.Timings.Enumerations);CollectionAssert.AreEqual(c.Hashes,deck.GetAllCards().Select(CollectionDisplay.DefinitionHash));CollectionAssert.AreEqual(before,PortableCheckpointJson.Encode(c.Session.Snapshot));
            }
        }
        [Test] public void 別の解決ではカタログを更新し以前の定義をcacheしない()
        {
            using(var c=new Context()){
                Assert.IsTrue(c.Resolve(c.Saved,out _,out var error),error);c.Timings.Set(SimpleCardFactory.Sword,new PlayerAttackTiming(1,2));c.Timings.Enumerations=0;
                var before=PortableCheckpointJson.Encode(c.Session.Snapshot);Assert.IsFalse(c.Resolve(c.Saved,out _,out error));StringAssert.Contains("未特定",error);Assert.AreEqual(1,c.Timings.Enumerations);CollectionAssert.AreEqual(before,PortableCheckpointJson.Encode(c.Session.Snapshot));
            }
        }
    }
}

namespace Olca.Tests.Application
{
    public sealed class ExplorationDraftProjectionTests
    {
        private static Card[] Project(ClearReturnProfile source,Card[] options,params SavedDeckCard[] slots)
            =>(Card[])typeof(ExplorationDeckLibrary).GetMethod("ResolveDraftCards",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{source,options,slots});
        private static OwnedCardCount Owned(Card card)=>new OwnedCardCount{Id=card.Id,Name=card.Name,Rarity=card.Rarity,Level=card.ExceedLevel,DefinitionHash=CollectionDisplay.DefinitionHash(card),Count=4};
        private static SavedDeckCard Slot(OwnedCardCount row)=>new SavedDeckCard{Id=row.Id,Level=row.Level,DefinitionKey=OwnedDefinition.Key(row)};
        [Test] public void 探索draft投影_20枚の順序hashと候補からの個体分離を保つ()
        {
            var originals=new SimpleCardFactory().CreateStarterDeck().GetAllCards();var options=originals.GroupBy(CollectionDisplay.DefinitionHash).Select(g=>g.First()).ToArray();var source=new ClearReturnProfile{Owned=options.Select(Owned).ToArray()};var slots=originals.Select(c=>Slot(source.Owned.Single(o=>OwnedDefinition.CardMatches(o,c)))).ToArray();var before=PortableCheckpointJson.Encode(source);
            var result=Project(source,options,slots);CollectionAssert.AreEqual(originals.Select(CollectionDisplay.DefinitionHash),result.Select(CollectionDisplay.DefinitionHash));
            for(int i=0;i<result.Length;i++){Assert.IsFalse(options.Any(o=>ReferenceEquals(o,result[i])||ReferenceEquals(o.Modifier,result[i].Modifier)));for(int j=0;j<i;j++){Assert.AreNotSame(result[i],result[j]);Assert.AreNotSame(result[i].Modifier,result[j].Modifier);}}
            result[0].Modifier.BonusDamage=99;Assert.IsTrue(options.All(c=>c.Modifier.BonusDamage==0));Assert.IsTrue(result.Skip(1).All(c=>c.Modifier.BonusDamage==0));CollectionAssert.AreEqual(before,PortableCheckpointJson.Encode(source));
        }
        [Test] public void 探索draft投影_未解決候補と曖昧所持と未知slotを置換しない()
        {
            var sword=new SimpleCardFactory().CreateById(SimpleCardFactory.Sword);var row=Owned(sword);var source=new ClearReturnProfile{Owned=new[]{row}};
            Assert.IsNull(Project(source,new Card[]{null},Slot(row)).Single());Assert.IsNull(Project(source,new[]{sword},new SavedDeckCard{Id="unknown",Level=row.Level}).Single());Assert.IsNull(Project(source,new[]{sword},new SavedDeckCard[]{null}).Single());
            source.Owned=new[]{row,row.Copy()};Assert.IsNull(Project(source,new[]{sword,sword},new SavedDeckCard{Id=row.Id,Level=row.Level}).Single());
        }
        [Test] public void 探索draft投影_同IDの異なる定義と旧keyを対応する候補へ結ぶ()
        {
            var factory=new SimpleCardFactory();var a=factory.CreateById(SimpleCardFactory.Sword);var b=a.Clone();b.Modifier.BonusDamage=7;var first=Owned(a);var second=Owned(b);var source=new ClearReturnProfile{Owned=new[]{first,second}};
            var cards=Project(source,new[]{a,b},Slot(second),Slot(first));Assert.AreEqual(CollectionDisplay.DefinitionHash(b),CollectionDisplay.DefinitionHash(cards[0]));Assert.AreEqual(CollectionDisplay.DefinitionHash(a),CollectionDisplay.DefinitionHash(cards[1]));
            source.Owned=new[]{first};first.DefinitionHash=null;var legacy=Project(source,new[]{a},Slot(first)).Single();Assert.AreEqual(CollectionDisplay.DefinitionHash(a),CollectionDisplay.DefinitionHash(legacy));
        }
        [Test] public void 探索draft投影_次の描画で渡された候補を使い前描画へ保持しない()
        {
            var card=new SimpleCardFactory().CreateById(SimpleCardFactory.Sword);var row=Owned(card);var source=new ClearReturnProfile{Owned=new[]{row}};var slot=Slot(row);var first=Project(source,new[]{card},slot);Assert.NotNull(first[0]);Assert.IsNull(Project(source,new Card[]{null},slot)[0]);var next=Project(source,new[]{card},slot);Assert.AreNotSame(first[0],next[0]);Assert.AreEqual(CollectionDisplay.DefinitionHash(first[0]),CollectionDisplay.DefinitionHash(next[0]));
        }
    }
}

namespace Olca.Tests.Application
{
    public sealed class TrialDungeonRouteTests
    {
        private static FloorSequenceDefinitions Shop189(SimpleCardFactory cards)=>DungeonCoreFactory.CreateTrialShopRoute(LegacyCatalog(cards,cards.CreateStarterDeck()),cards,new EnemyPoiseDefinition(30,18,180),new EnemyPoiseDefinition(60,18,180));
        private static DungeonBattleManager ShopStart189(int seed,out DungeonCoreFactory factory,out DungeonCheckpointSession checkpoint,out TrialRewardRejectStore store)
        {
            var cards=new SimpleCardFactory();var route=Shop189(cards);store=new TrialRewardRejectStore(route.CreateDepartureSession().Definitions);checkpoint=new DungeonCheckpointSession(route.CreateDepartureSession().Definitions,store);factory=new DungeonCoreFactory(new SeededBattleRandom((uint)seed),new Olca.Tests.Mocks.MockLogger(),()=>cards,DungeonCoreFactory.CreateTrialCardEnemyAI());var core=factory.Create(new DungeonCoreFactory.Launch{Map=route.CreateInitialMap(0),Player=new PlayerCharacter(100),Deck=cards.CreateStarterDeck(),Checkpoints=checkpoint});core.Dungeon.ConfigureCurrencyReward(10);ShopReach189(core);return core;
        }
        private static void ShopReach189(DungeonBattleManager core)
        {
            // 戦闘後のショップ境界を通す明示fixture。通常攻撃入力の実証とは区別する。
            core.OnCardRewardPresented+=_=>core.SelectCardReward(null);
            for(int i=0;i<2000&&core.Dungeon.ActiveVisit==null&&!core.Dungeon.IsCheckpointBlocked;i++){
                core.TickFrame(17);if(core.CurrentBattle!=null){var battle=core.CurrentBattle;if(battle.CustomScreen.IsOpen){battle.CustomScreen.Confirm();battle.CustomScreen.Close();battle.Resume(BattlePauseReason.CustomScreen);}foreach(var enemy in battle.Enemies.ToArray())if(!enemy.IsDead)enemy.TakeDamage(enemy.MaxHp,ElementType.None);}
                if(core.Dungeon.PendingCurrencyReward>0)core.SelectCurrencyReward(true);if(core.Dungeon.PendingItemReward!=null)core.SelectItemReward(false);if(core.CurrentPhase==GamePhase.Dungeon&&core.Dungeon.ActiveVisit==null&&!core.Dungeon.IsInBattle)core.ResumeAfterBattle();
            }
            Assert.IsNotNull(core.Dungeon.ActiveVisit);Assert.IsTrue(core.Dungeon.ActiveVisit.IsShop);Assert.AreEqual(6,core.Dungeon.ActiveVisit.Cell);
        }
        [Test] public void ショップ試用だけ新IDと実定義を登録し既存四候補のhashと個体を変えない()
        {
            var cards=new SimpleCardFactory();var deck=cards.CreateStarterDeck();var catalog=LegacyCatalog(cards,deck);string[] Keys()=>new[]{catalog.MapHash,Definitions(cards,deck).RouteHash,DungeonCoreFactory.CreateTrialCardRoute(catalog,cards,new EnemyPoiseDefinition(30,18,180),new EnemyPoiseDefinition(60,18,180)).RouteHash,DungeonCoreFactory.CreateTrialRewardRoute(catalog,cards,new EnemyPoiseDefinition(30,18,180),new EnemyPoiseDefinition(60,18,180)).RouteHash};var before=Keys();var definitions=cards.CollectionCards.Select(CollectionDisplay.DefinitionHash).ToArray();var route=Shop189(cards);var map=route.CreateInitialMap(0);Assert.AreEqual("trial-shop-v1",route.RouteId);Assert.AreEqual("trial-shop-floor-v1",map.DungeonId);Assert.AreEqual(1,route.FloorCount);StringAssert.Contains("カリ",map.DungeonName);Assert.DoesNotThrow(()=>map.ValidateFinalFloorForDeparture());var shop=map.Visits.Single();Assert.IsTrue(shop.IsShop);Assert.IsTrue(shop.AllowDecline);Assert.AreEqual(3,shop.Slots);Assert.AreEqual(4,shop.Options.Count);Assert.AreEqual(6,shop.Cell);CollectionAssert.AreEqual(new long[]{3,3,2,1},shop.Options.Select(o=>o.Price));foreach(var option in shop.Options.Where(o=>o.Card!=null))Assert.AreEqual(CollectionDisplay.DefinitionHash(cards.CreateById(option.Card.Id)),CollectionDisplay.DefinitionHash(option.Card));Assert.AreEqual(20,shop.Options.Single(o=>o.Heal>0).Heal);Assert.AreEqual(1,shop.Options.Single(o=>o.RemoveCount>0).RemoveCount);Assert.AreNotSame(shop.Options[0].Card,shop.Options[0].Card);CollectionAssert.AreEqual(before,Keys());CollectionAssert.AreEqual(definitions,cards.CollectionCards.Select(CollectionDisplay.DefinitionHash));Assert.AreEqual(CatalogHash(catalog),CatalogHash(route.CreateDepartureSession().Definitions));
        }
        [Test] public void ショップ候補は重複なく退出前coldでも同じ順序で購入前状態へ戻る()
        {
            var core=ShopStart189(189,out var factory,out var checkpoint,out var store);var d=core.Dungeon;var state=d.ActiveVisitState;Assert.AreEqual(3,state.Options.Distinct().Count());var before=PortableCheckpointJson.Serialize(store.Read());int slot=Array.FindIndex(state.Options,n=>d.ActiveVisit.Options[n].Card!=null);Assert.GreaterOrEqual(slot,0);long currency=d.Currency;int total=d.GetCurrentDeck().TotalCount;Assert.IsTrue(d.ChooseVisit(slot));Assert.IsFalse(d.ChooseVisit(slot));Assert.IsTrue(d.ActiveVisitState.Purchased[slot]);CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(store.Read()));Assert.IsTrue(core.SuspendForCheckpoint());Assert.IsTrue(factory.TryRestore(checkpoint,out var cold,out var error),error);cold.ActivateCheckpoint();ShopReach189(cold);CollectionAssert.AreEqual(state.Options,cold.Dungeon.ActiveVisitState.Options);Assert.IsTrue(cold.Dungeon.ActiveVisitState.Purchased.All(x=>!x));Assert.AreEqual(currency,cold.Dungeon.Currency);Assert.AreEqual(total,cold.Dungeon.GetCurrentDeck().TotalCount);
        }
        [TestCase(false)][TestCase(true)] public void ショップ無購入またはカード購入後の退出は一度保存しcoldに再適用しない(bool buy)
        {
            var core=ShopStart189(190,out var factory,out var checkpoint,out var store);var d=core.Dungeon;Assert.AreEqual(10,d.Currency);var slots=d.ActiveVisitState.Options;int slot=Array.FindIndex(slots,n=>d.ActiveVisit.Options[n].Card!=null);var option=d.ActiveVisit.Options[slots[slot]];int count=d.GetCurrentDeck().TotalCount,obtained=d.GetObtainedCards().Count;if(buy)Assert.IsTrue(d.ChooseVisit(slot));Assert.IsTrue(d.ExitVisit());long currency=10-(buy?option.Price:0);Assert.AreEqual(currency,d.Currency);Assert.AreEqual(count+(buy?1:0),d.GetCurrentDeck().TotalCount);Assert.AreEqual(obtained+(buy?1:0),d.GetObtainedCards().Count);var bytes=PortableCheckpointJson.Serialize(store.Read());Assert.IsTrue(core.SuspendForCheckpoint());Assert.IsTrue(factory.TryRestore(checkpoint,out var cold,out var error),error);cold.ActivateCheckpoint();Assert.AreEqual(currency,cold.Dungeon.Currency);Assert.AreEqual(count+(buy?1:0),cold.Dungeon.GetCurrentDeck().TotalCount);Assert.IsNull(cold.Dungeon.ActiveVisit);Assert.IsTrue(store.Read().Visits.Single().Closed);CollectionAssert.AreEqual(bytes,PortableCheckpointJson.Serialize(store.Read()));
        }
        [Test] public void ショップ削除の未選択取消は支払わず対象確定だけ攻略デッキを一枚減らす()
        {
            DungeonBattleManager core=null;for(int seed=191;seed<211;seed++){core=ShopStart189(seed,out _,out _,out _);if(core.Dungeon.ActiveVisitState.Options.Any(n=>core.Dungeon.ActiveVisit.Options[n].RemoveCount>0))break;}
            var d=core.Dungeon;int slot=Array.FindIndex(d.ActiveVisitState.Options,n=>d.ActiveVisit.Options[n].RemoveCount>0);Assert.GreaterOrEqual(slot,0);long currency=d.Currency;int count=d.GetCurrentDeck().TotalCount;Assert.IsFalse(d.ChooseVisit(slot));Assert.AreEqual(currency,d.Currency);Assert.IsFalse(d.ActiveVisitState.Purchased[slot]);Assert.AreEqual(count,d.GetCurrentDeck().TotalCount);Assert.IsTrue(d.ChooseVisit(slot,new[]{d.GetCurrentDeck().GetAllCards().First()}));Assert.AreEqual(currency-1,d.Currency);Assert.AreEqual(count-1,d.GetCurrentDeck().TotalCount);Assert.IsFalse(d.ChooseVisit(slot,new[]{d.GetCurrentDeck().GetAllCards().First()}));
        }
        [Test] public void ショップ退出保存失敗は前保存を保護し同一計画を再試行する()
        {
            var core=ShopStart189(212,out var factory,out var checkpoint,out var store);var d=core.Dungeon;int slot=Array.FindIndex(d.ActiveVisitState.Options,n=>d.ActiveVisit.Options[n].Card!=null);Assert.IsTrue(d.ChooseVisit(slot));long currency=d.Currency;int total=d.GetCurrentDeck().TotalCount;var before=PortableCheckpointJson.Serialize(store.Read());store.Reject=true;Assert.IsFalse(d.ExitVisit());Assert.IsTrue(d.IsCheckpointBlocked);CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(store.Read()));var plan=PortableCheckpointJson.Serialize(store.Attempt);Assert.IsFalse(d.ChooseVisit(slot));store.Reject=false;Assert.IsTrue(core.RetryCheckpoint());CollectionAssert.AreEqual(plan,PortableCheckpointJson.Serialize(store.Read()));Assert.AreEqual(currency,d.Currency);Assert.AreEqual(total,d.GetCurrentDeck().TotalCount);Assert.IsFalse(core.RetryCheckpoint());Assert.IsTrue(core.SuspendForCheckpoint());Assert.IsTrue(factory.TryRestore(checkpoint,out var cold,out var error),error);cold.ActivateCheckpoint();Assert.AreEqual(currency,cold.Dungeon.Currency);Assert.AreEqual(total,cold.Dungeon.GetCurrentDeck().TotalCount);CollectionAssert.AreEqual(plan,PortableCheckpointJson.Serialize(store.Read()));
        }
        [Test] public void 試用敵カードは別ルートと敵版だけを登録し旧カタログと定義を変えない()
        {
            var cards=new SimpleCardFactory();var deck=cards.CreateStarterDeck();var legacy=LegacyCatalog(cards,deck);var old=Definitions(cards,deck);var before=cards.CollectionCards.Select(CollectionDisplay.DefinitionHash).ToArray();
            var route=DungeonCoreFactory.CreateTrialCardRoute(legacy,cards,new EnemyPoiseDefinition(30,18,180),new EnemyPoiseDefinition(60,18,180));var map=route.CreateInitialMap(0);
            Assert.AreEqual("trial-card-actions-v1",route.RouteId);Assert.AreEqual(1,route.FloorCount);Assert.AreEqual(14,map.TotalCellCount);CollectionAssert.AreEqual(new[]{3,9,13},map.MapCells.Where(c=>c.Enemy!=null).Select(c=>c.Index));CollectionAssert.AreEqual(new[]{DungeonCoreFactory.TrialSwordEnemyId,DungeonCoreFactory.TrialBombEnemyId,"boss"},map.MapCells.Where(c=>c.Enemy!=null).Select(c=>c.Enemy.EnemyId));Assert.DoesNotThrow(()=>map.ValidateFinalFloorForDeparture());Assert.AreEqual(20,map.Visits.Single().Options.Single().Heal);
            Assert.AreEqual(old.RouteHash,Definitions(cards,deck).RouteHash);Assert.AreEqual(CatalogHash(legacy),CatalogHash(route.CreateCheckpointSession(0,new FloorSequenceSession(route,new MemoryFloorSequenceStore(route))).Definitions));CollectionAssert.AreEqual(before,cards.CollectionCards.Select(CollectionDisplay.DefinitionHash));
        }
        [TestCase("trial-sword-slime-v1",2,70)] [TestCase("trial-bomb-slime-v1",0,60)]
        public void 試用敵カードは既存効果で命中し停止中に追加実行しない(string id,int playerX,int expected)
        {
            var cards=new SimpleCardFactory();var actor=new PlayerCharacter(100,new Vector2Int(playerX,0));var enemy=new Enemy(id,"試用",50,ElementType.None,new Vector2Int(3,0));var battle=new BattleSystem(actor,new System.Collections.Generic.List<Enemy>{enemy},cards.CreateStarterDeck(),randomProvider:new SeededBattleRandom(175),cardDatabase:cards,enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());
            if(battle.CustomScreen.IsOpen)battle.CustomScreen.Cancel();for(int i=0;i<600&&actor.CurrentHp==100;i++)battle.TickFrame(17);Assert.AreEqual(expected,actor.CurrentHp,"既定10攻撃へのfallbackではなくカード固有威力");var frame=battle.LogicalFrame;battle.Pause(BattlePauseReason.User);for(int i=0;i<180;i++)battle.TickFrame(17);Assert.AreEqual(frame,battle.LogicalFrame);Assert.AreEqual(expected,actor.CurrentHp);battle.Resume(BattlePauseReason.User);
        }
        [Test] public void 試用カード敵のcold復帰は開始保存から同じAIを再生成し途中被害や手札を再保存しない()
        {
            var cards=new SimpleCardFactory();var deck=cards.CreateStarterDeck();var defs=DungeonCoreFactory.CreateTrialCardRoute(LegacyCatalog(cards,deck),cards,new EnemyPoiseDefinition(30,18,180),new EnemyPoiseDefinition(60,18,180));var route=new FloorSequenceSession(defs,new MemoryFloorSequenceStore(defs));var checkpoint=defs.CreateCheckpointSession(0,route);var factory=new DungeonCoreFactory(new SeededBattleRandom(175),new Olca.Tests.Mocks.MockLogger(),()=>cards,DungeonCoreFactory.CreateTrialCardEnemyAI());
            var core=factory.Create(new DungeonCoreFactory.Launch{Map=defs.CreateInitialMap(0),Player=new PlayerCharacter(100),Deck=deck,Checkpoints=checkpoint});for(int i=0;i<2000&&core.CurrentBattle==null;i++)core.TickFrame(17);Assert.IsNotNull(core.CurrentBattle);var before=PortableCheckpointJson.Serialize(checkpoint.Store.Read());var hand=checkpoint.Store.Read().Battle.FirstHand.ToArray();var first=core.CurrentBattle;
            void Hit(BattleSystem battle){if(battle.CustomScreen.IsOpen)battle.CustomScreen.Cancel();var enemy=battle.Enemies.Single();battle.Player.MoveTo(new Vector2Int(enemy.GridPosition.X-1,enemy.GridPosition.Y));for(int i=0;i<600&&battle.Player.CurrentHp==100;i++)battle.TickFrame(17);Assert.AreEqual(70,battle.Player.CurrentHp);}
            Hit(first);Assert.IsTrue(core.SuspendForCheckpoint());CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(checkpoint.Store.Read()));Assert.IsTrue(factory.TryRestore(checkpoint,out var cold,out var error),error);cold.ActivateCheckpoint();Assert.AreNotSame(first,cold.CurrentBattle);Assert.AreEqual(100,cold.CurrentBattle.Player.CurrentHp);CollectionAssert.AreEqual(hand,checkpoint.Store.Read().Battle.FirstHand);Hit(cold.CurrentBattle);CollectionAssert.AreEqual(before,PortableCheckpointJson.Serialize(checkpoint.Store.Read()));Assert.IsTrue(cold.SuspendForCheckpoint());
        }
        [Test] public void 試用敵AIは個体ごとに行動を生成し旧ID未登録と欠損定義を安全に区別する()
        {
            var provider=DungeonCoreFactory.CreateTrialCardEnemyAI();var cards=new SimpleCardFactory();var old=new Enemy("enemy_3","旧敵",50,ElementType.None,new Vector2Int(3,0));Assert.IsNull(provider.Create(old,null));Assert.IsNull(provider.Create(new Enemy("boss","旧ボス",200,ElementType.None,new Vector2Int(3,0)),null));
            var enemy=new Enemy(DungeonCoreFactory.TrialSwordEnemyId,"試用",50,ElementType.None,new Vector2Int(3,0));Assert.Throws<InvalidOperationException>(()=>provider.Create(enemy,null));var a=provider.Create(enemy,cards);var b=provider.Create(enemy,cards);Assert.AreNotSame(a,b);
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;var patterns=typeof(EnemyAIRegistration).GetField("patterns",flags);var pa=((EnemyActionPattern[])patterns.GetValue(a))[0];var pb=((EnemyActionPattern[])patterns.GetValue(b))[0];var actions=typeof(EnemyActionPattern).GetField("actions",flags);var aa=(System.Collections.Generic.List<IEnemyAIAction>)actions.GetValue(pa);var ab=(System.Collections.Generic.List<IEnemyAIAction>)actions.GetValue(pb);Assert.AreEqual(2,aa.Count);for(int i=0;i<2;i++)Assert.AreNotSame(aa[i],ab[i]);
        }
        private sealed class TrialRewardCounter:Olca.Core.Logic.Dungeon.IEvaluationRewardProvider
        {
            public readonly IEvaluationRewardProvider Inner;public int Calls;public bool Fail;
            public TrialRewardCounter(IEvaluationRewardProvider inner){Inner=inner;}
            public EvaluationRewardDefinition Resolve(BattleRewardContext context){Calls++;if(Fail)throw new Exception("保存候補を再抽選しました");return Inner.Resolve(context);}
        }
        [Test] public void 実報酬試用は新IDと既存Normal5種Limited1種だけを使い旧定義を変えない()
        {
            var cards=new SimpleCardFactory();var deck=cards.CreateStarterDeck();var legacy=LegacyCatalog(cards,deck);var old=Definitions(cards,deck).RouteHash;var before=cards.CollectionCards.Select(CollectionDisplay.DefinitionHash).ToArray();
            var route=DungeonCoreFactory.CreateTrialRewardRoute(legacy,cards,new EnemyPoiseDefinition(30,18,180),new EnemyPoiseDefinition(60,18,180));var map=route.CreateInitialMap(0);Assert.AreEqual("trial-card-rewards-v1",route.RouteId);Assert.AreEqual(DungeonCoreFactory.TrialRewardMapId,map.DungeonId);Assert.AreNotEqual(old,route.RouteHash);Assert.DoesNotThrow(()=>map.ValidateFinalFloorForDeparture());
            var provider=DungeonCoreFactory.CreateTrialRewardProvider(cards);var encounter=new CheckpointBattleDto{ContactCell=3,ParticipantCells=new[]{3},CurrencyAmounts=new[]{10},HandLimit=10};var definition=provider.Resolve(new BattleRewardContext(map.DungeonId,encounter,false));Assert.AreEqual(4,definition.Bands.Count);
            foreach(var band in definition.Bands){Assert.AreEqual(5000,band.NormalCardChanceBasisPoints);Assert.AreEqual(0,band.ItemChancePercent);Assert.IsEmpty(band.ItemWeights);CollectionAssert.AreEqual(new[]{10},band.CurrencyAmounts);var normal=band.CardPool.GetCandidates(CardRarity.Normal);CollectionAssert.AreEquivalent(new[]{SimpleCardFactory.Sword,SimpleCardFactory.Bomb,SimpleCardFactory.Heal,SimpleCardFactory.Shield,SimpleCardFactory.Tuning},normal.Select(c=>c.Id));foreach(var card in normal)Assert.AreEqual(CollectionDisplay.DefinitionHash(cards.CreateById(card.Id)),CollectionDisplay.DefinitionHash(card));var heal=normal.Single(c=>c.Id==SimpleCardFactory.Heal);Assert.AreEqual(CardSubCategory.Heal,heal.SubCategory);Assert.AreEqual(20,heal.Power);var limited=band.CardPool.GetCandidates(CardRarity.Limited);Assert.AreEqual(1,limited.Count);Assert.AreEqual(SimpleCardFactory.FireSword,limited[0].Id);Assert.AreEqual(60,limited[0].Power);Assert.AreNotSame(normal[0],band.CardPool.GetCandidates(CardRarity.Normal)[0]);}
            Assert.Throws<ArgumentException>(()=>provider.Resolve(new BattleRewardContext("test_dungeon",encounter,false)));Assert.AreEqual(old,Definitions(cards,deck).RouteHash);CollectionAssert.AreEqual(before,cards.CollectionCards.Select(CollectionDisplay.DefinitionHash));Assert.AreEqual(CatalogHash(legacy),CatalogHash(route.CreateDepartureSession().Definitions));
        }
        [Test] public void 実報酬previewは定義factoryを呼ばずcoldは凍結した全帯と手札を再抽選しない()
        {
            var cards=new SimpleCardFactory();var deck=cards.CreateStarterDeck();var legacy=LegacyCatalog(cards,deck);var route=DungeonCoreFactory.CreateTrialRewardRoute(legacy,cards,new EnemyPoiseDefinition(30,18,180),new EnemyPoiseDefinition(60,18,180));var provider=new TrialRewardCounter(DungeonCoreFactory.CreateTrialRewardProvider(cards));int calls=0;var factory=new DungeonCoreFactory(new SeededBattleRandom(178),new Olca.Tests.Mocks.MockLogger(),()=>{calls++;return cards;},DungeonCoreFactory.CreateTrialCardEnemyAI(),provider);var preview=route.CreateDepartureSession();factory.CreatePreview(route.CreateInitialMap(0),new PlayerCharacter(100),deck,preview);Assert.AreEqual(0,calls);Assert.AreEqual(0,provider.Calls);
            var floor=new FloorSequenceSession(route,new MemoryFloorSequenceStore(route));var checkpoint=route.CreateCheckpointSession(0,floor);var core=factory.Create(new DungeonCoreFactory.Launch{Map=route.CreateInitialMap(0),Player=new PlayerCharacter(100),Deck=deck,Checkpoints=checkpoint});for(int i=0;i<2000&&core.CurrentBattle==null;i++)core.TickFrame(17);Assert.IsNotNull(core.CurrentBattle);Assert.AreEqual(1,provider.Calls);Assert.AreEqual(1,calls);var saved=checkpoint.Store.Read();Assert.AreEqual(4,saved.Battle.EvaluationRewards.Length);Assert.AreEqual("trial-card-rewards-v1",saved.Battle.EvaluationRewardDefinitionId);foreach(var branch in saved.Battle.EvaluationRewards)foreach(var id in branch.RewardCandidates){var card=saved.Cards.Single(c=>c.InstanceId==id);Assert.IsFalse(card.DefinitionKey.StartsWith("fallback/"));}
            var bytes=PortableCheckpointJson.Serialize(saved);var hand=saved.Battle.FirstHand.ToArray();Assert.IsTrue(core.SuspendForCheckpoint());provider.Fail=true;Assert.IsTrue(factory.TryRestore(checkpoint,out var restored,out var error),error);restored.ActivateCheckpoint();Assert.AreEqual(1,provider.Calls);CollectionAssert.AreEqual(hand,checkpoint.Store.Read().Battle.FirstHand);CollectionAssert.AreEqual(bytes,PortableCheckpointJson.Serialize(checkpoint.Store.Read()));Assert.IsTrue(restored.SuspendForCheckpoint());
        }
        [Test] public void 実報酬候補は同IDの旧fallbackと取り違えず保存定義から復元する()
        {
            var cards=new SimpleCardFactory();var deck=cards.CreateStarterDeck();var defs=LegacyCatalog(cards,deck);var pool=DungeonCoreFactory.CreateTrialRewardProvider(cards).Resolve(new BattleRewardContext(DungeonCoreFactory.TrialRewardMapId,new CheckpointBattleDto{ContactCell=3,ParticipantCells=new[]{3},CurrencyAmounts=new[]{10}},false)).Bands[0].CardPool;
            foreach(var rarity in new[]{CardRarity.Normal,CardRarity.Limited})foreach(var card in pool.GetCandidates(rarity)){var dto=defs.CaptureKnownCard("reward",card);Assert.IsFalse(dto.DefinitionKey.StartsWith("fallback/"));Assert.AreEqual(CollectionDisplay.DefinitionHash(cards.CreateById(card.Id)),CollectionDisplay.DefinitionHash(card));}
            Assert.AreNotEqual(CollectionDisplay.DefinitionHash(pool.GetCandidates(CardRarity.Normal).Single(c=>c.Id==SimpleCardFactory.Heal)),CollectionDisplay.DefinitionHash(CardRewardSystem.CreateFallbackCard(SimpleCardFactory.Heal,CardRarity.Normal)));
        }
        [Test] public void 報酬factoryはUI選択indexでなく明示候補を使い外部指定と抑止を守る()
        {
            var go=new UnityEngine.GameObject("reward-choice-test");go.SetActive(false);try{var controller=go.AddComponent<Olca.Application.Dungeon.DungeonBattleController>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;var choiceType=controller.GetType().GetNestedType("DungeonChoice",BindingFlags.NonPublic);var choice=Activator.CreateInstance(choiceType,true);var provider=DungeonCoreFactory.CreateTrialRewardProvider(new SimpleCardFactory());choiceType.GetField("Rewards").SetValue(choice,provider);controller.GetType().GetField("selectedDungeon",flags).SetValue(controller,999);var method=controller.GetType().GetMethod("CreateCoreFactory",flags);var rewardField=typeof(DungeonCoreFactory).GetField("rewards",flags);Assert.AreSame(provider,rewardField.GetValue(method.Invoke(controller,new[]{(object)false,choice})));Assert.IsNull(rewardField.GetValue(method.Invoke(controller,new object[]{false,null})));Assert.IsNull(rewardField.GetValue(method.Invoke(controller,new[]{(object)true,choice})));var external=new TrialRewardCounter(provider);controller.GetType().GetField("evaluationRewardProvider",flags).SetValue(controller,external);Assert.AreSame(external,rewardField.GetValue(method.Invoke(controller,new[]{(object)false,choice})));}finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        private sealed class TrialRewardRejectStore:ICheckpointStore
        {
            private readonly MemoryCheckpointStore inner;public bool Reject;public CheckpointDto Attempt;
            public TrialRewardRejectStore(CheckpointDefinitions definitions){inner=new MemoryCheckpointStore(definitions);}
            public CheckpointDto Read()=>inner.Read();
            public bool TryWrite(CheckpointDto data,out string error){if(Reject){Attempt=data.Copy();error="試験用の開始保存拒否";return false;}return inner.TryWrite(data,out error);}
        }
        [Test] public void 実報酬の開始保存失敗は旧世代を保持し同じ全帯計画を再抽選せず再試行する()
        {
            var cards=new SimpleCardFactory();var deck=cards.CreateStarterDeck();var route=DungeonCoreFactory.CreateTrialRewardRoute(LegacyCatalog(cards,deck),cards,new EnemyPoiseDefinition(30,18,180),new EnemyPoiseDefinition(60,18,180));var defs=route.CreateDepartureSession().Definitions;var store=new TrialRewardRejectStore(defs);var checkpoint=new DungeonCheckpointSession(defs,store);var provider=new TrialRewardCounter(DungeonCoreFactory.CreateTrialRewardProvider(cards));var factory=new DungeonCoreFactory(new SeededBattleRandom(178),new Olca.Tests.Mocks.MockLogger(),()=>cards,DungeonCoreFactory.CreateTrialCardEnemyAI(),provider);var core=factory.Create(new DungeonCoreFactory.Launch{Map=route.CreateInitialMap(0),Player=new PlayerCharacter(100),Deck=deck,Checkpoints=checkpoint});var departure=PortableCheckpointJson.Serialize(store.Read());store.Reject=true;for(int i=0;i<2000&&!core.Dungeon.IsCheckpointBlocked;i++)core.TickFrame(17);Assert.IsTrue(core.Dungeon.IsCheckpointBlocked);Assert.IsNull(core.CurrentBattle);Assert.AreEqual(1,provider.Calls);CollectionAssert.AreEqual(departure,PortableCheckpointJson.Serialize(store.Read()));Assert.AreEqual(4,store.Attempt.Battle.EvaluationRewards.Length);var planned=PortableCheckpointJson.Serialize(store.Attempt);provider.Fail=true;store.Reject=false;Assert.IsTrue(core.Dungeon.RetryCheckpoint());Assert.IsNotNull(core.CurrentBattle);Assert.AreEqual(1,provider.Calls);CollectionAssert.AreEqual(planned,PortableCheckpointJson.Serialize(store.Read()));Assert.IsTrue(core.SuspendForCheckpoint());
        }
        private static string CatalogHash(CheckpointDefinitions value)=>(string)typeof(CheckpointDefinitions).GetProperty("CardCatalogHash",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value);
        [Test] public void 状態試用ルートは旧定義とカードを保持し付与解除と既存敵を別IDへ登録する(){var cards=new SimpleCardFactory();var deck=cards.CreateStarterDeck();var legacy=LegacyCatalog(cards,deck);var old=DungeonCoreFactory.CreateTrialShopRoute(legacy,cards,new EnemyPoiseDefinition(30,18,180),new EnemyPoiseDefinition(60,18,180));var hash=old.RouteHash;var definitions=cards.CollectionCards.Select(CollectionDisplay.DefinitionHash).ToArray();var trial=DungeonCoreFactory.CreateTrialStatusRoute(legacy,cards,new EnemyPoiseDefinition(30,18,180),new EnemyPoiseDefinition(60,18,180));var map=trial.CreateInitialMap(0);Assert.AreEqual(DungeonCoreFactory.TrialStatusRouteId,trial.RouteId);CollectionAssert.AreEqual(new[]{2,6},map.Visits.Select(v=>v.Cell));Assert.AreEqual(180,map.Visits[0].Options[0].StatusTrial.ParalysisFrames);Assert.IsTrue(map.Visits[1].Options[0].StatusTrial.Clear);CollectionAssert.AreEqual(new[]{9,13},map.MapCells.Where(c=>c.Enemy!=null).Select(c=>c.Index));Assert.AreEqual(hash,DungeonCoreFactory.CreateTrialShopRoute(legacy,cards,new EnemyPoiseDefinition(30,18,180),new EnemyPoiseDefinition(60,18,180)).RouteHash);CollectionAssert.AreEqual(definitions,cards.CollectionCards.Select(CollectionDisplay.DefinitionHash));Assert.AreNotEqual(hash,trial.RouteHash);map.ValidateFinalFloorForDeparture();}
        private static CheckpointDefinitions LegacyCatalog(SimpleCardFactory cards,Deck deck){var map=DungeonConfig.CreateTestDungeon(8,100,100);var shop=new DungeonVisitDefinition(1,true,new[]{SimpleCardFactory.Sword,SimpleCardFactory.Bomb,SimpleCardFactory.Heal}.Select(id=>new DungeonVisitOption(id,10,cards.CreateById(id))).ToArray(),3);map=new DungeonConfig(map.DungeonId,map.DungeonName,map.TotalCellCount,map.MapCells,visits:new[]{shop});var defs=DungeonCheckpointSession.CreateDefault(map,deck).Definitions;var hashes=new System.Collections.Generic.HashSet<string>(defs.CollectionDefinitions.Select(CollectionDisplay.DefinitionHash));foreach(var card in cards.CollectionCards)if(hashes.Add(CollectionDisplay.DefinitionHash(card)))defs.RegisterCard("product/catalog/v1/"+CollectionDisplay.DefinitionHash(card),card);return defs;}
        private static FloorSequenceDefinitions Definitions(SimpleCardFactory cards,Deck deck)=>DungeonCoreFactory.CreateTrialRoute(LegacyCatalog(cards,deck),cards,new EnemyPoiseDefinition(30,18,180),new EnemyPoiseDefinition(60,18,180));
        [Test] public void 試用二階層は既存敵性能と固定配置で最終階層だけボスを持つ()
        {
            var cards=new SimpleCardFactory();var deck=cards.CreateStarterDeck();var before=deck.GetAllCards().Select(CollectionDisplay.DefinitionHash).ToArray();var route=Definitions(cards,deck);
            Assert.AreEqual(2,route.FloorCount);Assert.AreEqual("trial-two-floor-v1",route.RouteId);Assert.AreEqual("trial-v1",route.Revision);
            for(int i=0;i<2;i++){var map=route.CreateInitialMap(i);Assert.AreEqual(i==0?14:18,map.TotalCellCount);StringAssert.Contains("カリ",map.DungeonName);CollectionAssert.AreEqual(i==0?new[]{3,9}:new[]{3,9,17},map.MapCells.Where(c=>c.Enemy!=null).Select(c=>c.Index));foreach(var cell in map.MapCells.Where(c=>c.Enemy!=null)){Assert.AreEqual(cell.Type==CellType.Boss?200:50,cell.Enemy.MaxHp);Assert.AreEqual(ElementType.None,cell.Enemy.Element);}Assert.AreEqual(6,map.Visits.Single().Cell);Assert.AreEqual(cards.CreateById(SimpleCardFactory.Heal).Power,map.Visits.Single().Options.Single().Heal);}
            Assert.Throws<ArgumentException>(()=>route.CreateInitialMap(0).ValidateFinalFloorForDeparture());Assert.DoesNotThrow(()=>route.CreateInitialMap(1).ValidateFinalFloorForDeparture());Assert.AreEqual(route.RouteHash,Definitions(cards,deck).RouteHash);CollectionAssert.AreEqual(before,deck.GetAllCards().Select(CollectionDisplay.DefinitionHash));var copy=route.CreateInitialMap(0);copy.MapCells[3].Enemy.TakeDamage(50,ElementType.None);Assert.AreEqual(50,route.CreateInitialMap(0).MapCells[3].Enemy.CurrentHp);
        }
        [TestCase(false)] [TestCase(true)] public void 旧外界三十枚の全領域とwarm個体は試用階層往復とcoldで再採番再抽選しない(bool returnedFixture)
        {
            var factory=new SimpleCardFactory();var initial=factory.CreateStarterDeck();var legacy=LegacyCatalog(factory,initial);string oldMap=legacy.MapHash,oldCatalog=CatalogHash(legacy);var defs=DungeonCoreFactory.CreateTrialRoute(legacy,factory,new EnemyPoiseDefinition(30,18,180),new EnemyPoiseDefinition(60,18,180));
            var first=new[]{SimpleCardFactory.Sword,SimpleCardFactory.Bomb,SimpleCardFactory.Heal}.Select(id=>factory.CreateById(id)).ToArray();var source=first.Concat(factory.CollectionCards.Where(c=>c.Rarity==CardRarity.Normal&&c.ExceedLevel!=ExceedLevel.Lv3&&!first.Any(f=>f.Id==c.Id&&f.ExceedLevel==c.ExceedLevel))).SelectMany(c=>Enumerable.Range(0,4).Select(_=>c.Clone())).Take(30).ToArray();Assert.AreEqual(30,source.Length);var owned=source.GroupBy(c=>(c.Id,c.ExceedLevel)).ToDictionary(g=>g.Key,g=>g.Count());
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"catalog172-"+Guid.NewGuid().ToString("N"));try{var route=new FloorSequenceSession(defs,new FloorSequenceFileStore(defs,dir));for(int floor=0;floor<2;floor++){
                var shared=defs.CreateCheckpointSession(floor,route).Definitions;Assert.AreEqual(oldCatalog,CatalogHash(shared));foreach(var card in factory.CollectionCards)Assert.AreEqual(legacy.CaptureKnownCard("same",card).DefinitionKey,shared.CaptureKnownCard("same",card).DefinitionKey);
                using(var warm=new OutsideExplorationSession())using(var cold=new OutsideExplorationSession()){
                    warm.TryInitializePlayer(()=>new PlayerCharacter(100));warm.Player.SetHp(73);Assert.IsTrue(warm.QueueSelectedDeck("legacy-catalog",source,owned,new SeededBattleRandom(172),out var error),error);for(int i=0;i<400&&warm.Core.Position!=600000;i++){warm.Core.TickFrame(1);warm.AdvanceDeckLocation();}Assert.AreEqual(600000,warm.Core.Position);warm.Cards.TrySelect(2);Assert.IsTrue(warm.Cards.TryConsumeSelected(warm.Cards.SelectedCard,warm.Cards.HandRevision,warm.Core.CardGauge,out _));var runtime=warm.CaptureRuntime(legacy);if(returnedFixture)runtime.Cards.Returned=new[]{Enumerable.Range(0,30).First(i=>!runtime.Cards.Drawn.Contains(i))};runtime.Validate();Assert.IsTrue(runtime.Cards.Cards.Any(c=>c.DefinitionKey.StartsWith("visit/v1/")));var original=PortableCheckpointJson.Serialize(runtime);var actor=OutsidePlayerSaveData.Capture(warm.Player);actor.Id=runtime.Id;warm.RestoreSavedState(actor,runtime,null,legacy);var cards=warm.Cards;var transfer=runtime.Copy();transfer.Id=Guid.NewGuid().ToString("N");var transferred=actor.Copy();transferred.Id=transfer.Id;
                    Assert.IsTrue(warm.RestoreSavedState(transferred,transfer,null,shared));Assert.AreSame(cards,warm.Cards);Assert.AreEqual(runtime.Cards.Key(),warm.Cards.CaptureState(shared).Key());Assert.IsFalse(warm.RestoreSavedState(transferred,transfer,null,shared));Assert.AreSame(cards,warm.Cards);Assert.IsTrue(cold.RestoreSavedState(transferred,transfer,null,shared));Assert.AreEqual(runtime.Cards.Key(),cold.Cards.CaptureState(shared).Key());
                    var back=warm.CaptureRuntime(shared);var backActor=OutsidePlayerSaveData.Capture(warm.Player);backActor.Id=back.Id;Assert.IsTrue(warm.RestoreSavedState(backActor,back,null,legacy));Assert.AreSame(cards,warm.Cards);Assert.AreEqual(runtime.Cards.Key(),warm.Cards.CaptureState(legacy).Key());Assert.IsTrue(warm.Cards.TryConsumeSelected(warm.Cards.SelectedCard,warm.Cards.HandRevision,warm.Core.CardGauge,out _));Assert.IsTrue(cold.Cards.TryConsumeSelected(cold.Cards.SelectedCard,cold.Cards.HandRevision,cold.Core.CardGauge,out _));Assert.AreEqual(warm.Cards.CaptureState(legacy).Key(),cold.Cards.CaptureState(shared).Key());Assert.AreEqual(warm.Core.CardGauge.CurrentUnits,cold.Core.CardGauge.CurrentUnits);var bad=runtime.Cards.Copy();bad.Cards[29].DefinitionKey="visit/v1/unknown";Assert.Throws<ArgumentException>(()=>OutsideExplorationCards.RestoreState(bad,shared));CollectionAssert.AreEqual(original,PortableCheckpointJson.Serialize(runtime));
                }
            }Assert.AreEqual(oldMap,legacy.MapHash);Assert.AreEqual(oldCatalog,CatalogHash(legacy));}finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
        }
        private sealed class TransferIo:CheckpointFileIo
        {
            public string Fault;public int Attempts;public byte[] Before,Plan;
            public override void Replace(string temporary,string destination,string backup){var bytes=System.IO.File.ReadAllBytes(temporary);if(PortableCheckpointJson.DecodeFloor(bytes).FloorIndex==1){Attempts++;Before=System.IO.File.ReadAllBytes(destination);Plan=bytes;if(Fault=="before")throw new System.IO.IOException("試用階層保存失敗fixture");base.Replace(temporary,destination,backup);if(Fault=="after")throw new System.IO.IOException("試用階層保存応答喪失fixture");return;}base.Replace(temporary,destination,backup);}
        }
        private static void CompleteByExplicitFixture(DungeonBattleManager manager)
        {
            // 配置と境界を通す試験。通常の攻撃入力・敵攻略を実証するfixtureとは区別する。
            manager.OnCardRewardPresented+=_=>manager.SelectCardReward(null);
            for(int i=0;i<2000&&!manager.Dungeon.IsFloorCompleted&&!manager.Dungeon.IsCheckpointBlocked&&manager.CurrentPhase!=GamePhase.DungeonCleared;i++){
                manager.TickFrame(17);if(manager.CurrentBattle!=null){var battle=manager.CurrentBattle;if(battle.CustomScreen.IsOpen){battle.CustomScreen.Confirm();battle.CustomScreen.Close();battle.Resume(BattlePauseReason.CustomScreen);}foreach(var e in battle.Enemies.ToArray())if(!e.IsDead)e.TakeDamage(e.MaxHp,ElementType.None);}
                if(manager.Dungeon.ActiveVisit!=null){if(manager.Dungeon.CanChooseVisit(0))Assert.IsTrue(manager.Dungeon.ChooseVisit(0));if(manager.Dungeon.CanExitVisit)manager.Dungeon.ExitVisit();}
                if(manager.Dungeon.PendingCurrencyReward>0)manager.SelectCurrencyReward(true);if(manager.Dungeon.PendingItemReward!=null)manager.SelectItemReward(false);
                if(manager.CurrentPhase==GamePhase.Dungeon&&manager.Dungeon.ActiveVisit==null&&!manager.Dungeon.IsInBattle)manager.ResumeAfterBattle();
            }
            Assert.IsTrue(manager.Dungeon.IsFloorCompleted||manager.Dungeon.IsCheckpointBlocked||manager.CurrentPhase==GamePhase.DungeonCleared,"fixture停止: "+manager.CurrentPhase+" / "+manager.Dungeon.PlayerPosition+" / "+manager.Dungeon.CheckpointError);
        }
        [TestCase(null)] [TestCase("before")] [TestCase("after")] public void 試用実配置の終端から次階層保存と再試行とcoldを経て最終ボスへ進める(string fault)
        {
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"trial172-"+Guid.NewGuid().ToString("N"));
            try{var cards=new SimpleCardFactory();var deck=cards.CreateStarterDeck();var defs=Definitions(cards,deck);var io=new TransferIo{Fault=fault};var store=new FloorSequenceFileStore(defs,dir,io);var run=new FloorSequenceSession(defs,store);var checkpoint=defs.CreateCheckpointSession(0,run);var player=new PlayerCharacter(100);player.SetHp(40);var factory=new DungeonCoreFactory(new SeededBattleRandom(172),new Olca.Tests.Mocks.MockLogger(),()=>cards);var first=factory.Create(new DungeonCoreFactory.Launch{Map=defs.CreateInitialMap(0),Player=player,Deck=deck,Checkpoints=checkpoint,HasNextFloor=true});string runId=run.Current.Snapshot.State.RunId;
                CompleteByExplicitFixture(first);Assert.AreEqual(60,player.CurrentHp,"既存20回復だけで階層間の自動全回復なし");
                if(fault=="before"){Assert.IsTrue(first.Dungeon.IsCheckpointBlocked);Assert.AreEqual(0,run.Current.FloorIndex);Assert.IsTrue(run.HasPendingSave);CollectionAssert.AreEqual(io.Before,System.IO.File.ReadAllBytes(store.ActivePath));io.Fault=null;Assert.IsTrue(first.RetryCheckpoint());}
                Assert.IsFalse(first.Dungeon.IsCheckpointBlocked);Assert.IsTrue(first.Dungeon.IsFloorCompleted);Assert.AreEqual(1,run.Current.FloorIndex);Assert.AreEqual(fault=="before"?2:1,io.Attempts);Assert.IsFalse(run.HasPendingSave);Assert.AreEqual(60,run.Current.State.Player.CurrentHp);Assert.AreEqual(runId,run.Current.Snapshot.State.RunId);Assert.IsFalse(first.RetryCheckpoint());
                var bytes=System.IO.File.ReadAllBytes(store.ActivePath);var cold=new FloorSequenceSession(defs,new FloorSequenceFileStore(defs,dir));Assert.IsTrue(cold.TryLoad(out var error),error);CollectionAssert.AreEqual(bytes,System.IO.File.ReadAllBytes(store.ActivePath));Assert.AreEqual(1,cold.Current.FloorIndex);var final=factory.CreateFloor(cold,defs,out _);final.ActivateCheckpoint();CompleteByExplicitFixture(final);Assert.AreEqual(GamePhase.DungeonCleared,final.CurrentPhase);Assert.AreEqual(80,cold.Current.State.Player.CurrentHp);Assert.AreEqual(CheckpointBoundary.Terminal,cold.Current.Snapshot.State.Boundary);Assert.AreEqual(runId,cold.Current.Snapshot.State.RunId);Assert.IsFalse(final.RetryCheckpoint());
            }finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
        }
        [TestCase("floors.active.json")] [TestCase("floors.backup.json")] public void 計画欠損のrun別階層保存は検出し受領済みrunは書き換えず除外する(string file)
        {
            string root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"orphan172-"+Guid.NewGuid().ToString("N")),id=Guid.NewGuid().ToString("N");try{string dir=System.IO.Path.Combine(root,"runs",id);System.IO.Directory.CreateDirectory(dir);string path=System.IO.Path.Combine(dir,file);var bytes=new byte[]{1,2,3};System.IO.File.WriteAllBytes(path,bytes);Assert.IsTrue(FloorSequenceFileStore.TryFindUnclaimedRunFloors(root,Array.Empty<string>(),out var found,out var error),error);Assert.IsTrue(found);CollectionAssert.AreEqual(bytes,System.IO.File.ReadAllBytes(path));Assert.IsTrue(FloorSequenceFileStore.TryFindUnclaimedRunFloors(root,new[]{id},out found,out error),error);Assert.IsFalse(found);CollectionAssert.AreEqual(bytes,System.IO.File.ReadAllBytes(path));}finally{if(System.IO.Directory.Exists(root))System.IO.Directory.Delete(root,true);}
        }
        [Test] public void 階層保存先がファイルなら探索せず安全に拒否する()
        {
            string root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"bad-runs172-"+Guid.NewGuid().ToString("N"));try{System.IO.Directory.CreateDirectory(root);System.IO.File.WriteAllText(System.IO.Path.Combine(root,"runs"),"fixture");Assert.IsFalse(FloorSequenceFileStore.TryFindUnclaimedRunFloors(root,Array.Empty<string>(),out var found,out var error));Assert.IsFalse(found);Assert.IsNotEmpty(error);Assert.AreEqual("fixture",System.IO.File.ReadAllText(System.IO.Path.Combine(root,"runs")));}finally{if(System.IO.Directory.Exists(root))System.IO.Directory.Delete(root,true);}
        }
    }
}

namespace Olca.Tests.Application
{
    public sealed class DungeonArcher428Tests
    {
        [NUnit.Framework.TestCase(false)] [NUnit.Framework.TestCase(true)]
        public void 弓428の専用連番は256透過枠で構え放ちを論理時計だけで選ぶ(bool authoredPivot)
        {
            var go=new UnityEngine.GameObject("Archer428View");UnityEngine.Texture2D texture=null;UnityEngine.Sprite grunt=null;try{
                var renderer=go.AddComponent<UnityEngine.SpriteRenderer>();var view=go.AddComponent<Olca.Presentation.Battle.EnemyView>();typeof(Olca.Presentation.Battle.EnemyView).GetField("enemyImage",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,renderer);
                if(authoredPivot){texture=new UnityEngine.Texture2D(256,256);grunt=UnityEngine.Sprite.Create(texture,new UnityEngine.Rect(0,0,256,256),new UnityEngine.Vector2(.5f,.22460938f),100);grunt.name="grunt_256";typeof(Olca.Presentation.Battle.EnemyView).GetField("gruntSprite",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,grunt);}
                var enemy=new Enemy(DungeonCoreFactory.TrialArcherEnemyId,"ユミ",60,ElementType.None,new Vector2Int(4,0));view.Initialize(enemy);Assert.IsTrue(view.IsTrialArcher);Assert.IsNotNull(renderer.sprite);Assert.AreEqual(256,renderer.sprite.rect.width);Assert.AreEqual(256,renderer.sprite.rect.height);Assert.AreEqual(UnityEngine.FilterMode.Point,renderer.sprite.texture.filterMode);var body=Olca.Presentation.Effects.DefensiveFieldVisual.GetLocalBodyBounds(renderer.sprite);Assert.AreEqual(authoredPivot?-.375f:0f,body.min.y,.0001f);Assert.AreEqual(1.16f,body.size.y,.0001f);
                view.RenderTrialArcher(true,20,1000);Assert.AreEqual(6*256,renderer.sprite.rect.x);view.RenderTrialArcher(false,0,1500);Assert.AreEqual(7*256,renderer.sprite.rect.x);var released=renderer.sprite;view.RenderTrialArcher(false,0,1500);Assert.AreSame(released,renderer.sprite);view.RenderTrialArcher(false,0,1900);Assert.AreNotSame(released,renderer.sprite);
                view.RenderTrialArcher(true,1,2000);view.RenderTrialArcher(false,0,2050);Assert.Less(renderer.sprite.rect.x,4*256,"発動前の取消を放ちとして表示しない");
            }finally{UnityEngine.Object.DestroyImmediate(go);if(grunt!=null)UnityEngine.Object.DestroyImmediate(grunt);if(texture!=null)UnityEngine.Object.DestroyImmediate(texture);}
        }
        private BattleSystem Battle(out PlayerCharacter player,out Enemy enemy,int column=1)
        {
            player=new PlayerCharacter(100,new Vector2Int(column,0));enemy=new Enemy(DungeonCoreFactory.TrialArcherEnemyId,"ユミ",60,ElementType.None,new Vector2Int(4,0),poiseDefinition:new EnemyPoiseDefinition(10,3));
            var b=new BattleSystem(player,new System.Collections.Generic.List<Enemy>{enemy},new Deck(),customGaugeSpeed:0,randomProvider:new SeededBattleRandom(7),enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());b.ConfigureDefaultHitInvincibility(600);return b;
        }
        [NUnit.Framework.TestCase(false)] [NUnit.Framework.TestCase(true)]
        public void 弓428は実登録AIで開始マスを固定し30境界だけで命中し移動先を追尾しない(bool evade)
        {
            var b=Battle(out var p,out var e);b.TickFrame(17);Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out var locked,out var age,out var total));Assert.AreEqual(new Vector2Int(1,0),locked);Assert.AreEqual(0,age);Assert.AreEqual(30,total);
            if(evade)p.MoveTo(new Vector2Int(2,0));for(int i=0;i<29;i++)b.TickFrame(17);Assert.AreEqual(100,p.CurrentHp);b.TickFrame(17);Assert.AreEqual(evade?100:90,p.CurrentHp);Assert.IsEmpty(b.EnemyAttackTiles);
            for(int i=0;i<71;i++)b.TickFrame(17);Assert.IsFalse(b.TryGetEnemyAttackPreview(e,out _,out _,out _));b.TickFrame(17);Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out _,out _,out _));
        }
        [NUnit.Framework.TestCase(0)] [NUnit.Framework.TestCase(3)]
        public void 弓428は射程外と隣接では発射しない(int column)
        {var b=Battle(out var p,out var e,column);for(int i=0;i<100;i++)b.TickFrame(17);Assert.AreEqual(100,p.CurrentHp);Assert.IsEmpty(b.EnemyAttackTiles);}
        [NUnit.Framework.TestCase(BattlePauseReason.User)] [NUnit.Framework.TestCase(BattlePauseReason.CustomScreen)]
        public void 弓428はポーズ中に予告と残時間を変えない(BattlePauseReason reason)
        {var b=Battle(out var p,out var e);b.TickFrame(17);for(int i=0;i<9;i++)b.TickFrame(17);b.Pause(reason);for(int i=0;i<80;i++)b.TickFrame(17);Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out _,out var elapsed,out _));Assert.AreEqual(9,elapsed);b.Resume(reason);for(int i=0;i<20;i++)b.TickFrame(17);Assert.AreEqual(100,p.CurrentHp);b.TickFrame(17);Assert.AreEqual(90,p.CurrentHp);}
        [NUnit.Framework.TestCase(0)] [NUnit.Framework.TestCase(1)] [NUnit.Framework.TestCase(2)]
        public void 弓428はブレイク麻痺死亡で予約と予告を解除する(int kind)
        {var b=Battle(out var p,out var e);b.TickFrame(17);b.RunLogicalFrame(()=>{if(kind==0)e.TakeDamage(1,ElementType.None,poiseDamage:10);else if(kind==1)e.ApplyStatus(new StatusEffect(StatusEffectType.Paralyze,1000));else e.TakeDamage(10000,ElementType.None);});b.TickFrame(17);Assert.IsEmpty(b.EnemyAttackTiles);for(int i=0;i<31;i++)b.TickFrame(17);Assert.AreEqual(100,p.CurrentHp);}
        [NUnit.Framework.Test]
        public void 弓428は他所有者の同じ予告を解除せず新ルートだけに配置する()
        {
            var p=new PlayerCharacter(100,new Vector2Int(1,0));var e=new Enemy(DungeonCoreFactory.TrialArcherEnemyId,"ユミ1",60,ElementType.None,new Vector2Int(4,0));var other=new Enemy(DungeonCoreFactory.TrialArcherEnemyId,"ユミ2",60,ElementType.None,new Vector2Int(3,0));var b=new BattleSystem(p,new System.Collections.Generic.List<Enemy>{e,other},new Deck(),customGaugeSpeed:0,enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());b.TickFrame(17);Assert.AreEqual(1,b.EnemyAttackTiles.Count);e.TakeDamage(10000,ElementType.None);b.TickFrame(17);Assert.AreEqual(1,b.EnemyAttackTiles.Count);other.TakeDamage(10000,ElementType.None);b.TickFrame(17);Assert.IsEmpty(b.EnemyAttackTiles);
            var cards=new SimpleCardFactory();var legacy=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(20,30,19),cards.CreateStarterDeck()).Definitions;var normal=new EnemyPoiseDefinition(30,18,180);var boss=new EnemyPoiseDefinition(60,18,180);var old=DungeonCoreFactory.CreateTrialCardRoute(legacy,cards,normal,boss).RouteHash;
            var route=DungeonCoreFactory.CreateTrialArcherRoute(legacy,cards,normal,boss);Assert.AreEqual(DungeonCoreFactory.TrialArcherRouteId,route.RouteId);var map=route.CreateInitialMap(0);map.ValidateFinalFloorForDeparture();CollectionAssert.AreEqual(new[]{3,17},map.MapCells.Where(c=>c.Enemy!=null).Select(c=>c.Index));Assert.AreEqual(DungeonCoreFactory.TrialArcherEnemyId,map.MapCells[3].Enemy.EnemyId);Assert.AreEqual(old,DungeonCoreFactory.CreateTrialCardRoute(legacy,cards,normal,boss).RouteHash);
            var cp=route.CreateDepartureSession();var factory=new DungeonCoreFactory(new SeededBattleRandom(7),new UnityLogger(),()=>cards,enemies:DungeonCoreFactory.CreateTrialCardEnemyAI());var game=factory.CreatePreview(map,new PlayerCharacter(100),cards.CreateStarterDeck(),cp);Assert.IsTrue(CheckpointCodec.TryRestore(cp.Store.Read(),cp.Definitions,out var restored,out var error),error);Assert.AreEqual(DungeonCoreFactory.TrialArcherEnemyId,restored.Map.MapCells[3].Enemy.EnemyId);
        }
    }
}

namespace Olca.Tests.Application
{
    public sealed class DungeonArcher429Tests
    {
        private BattleSystem Battle(out PlayerCharacter player,out Enemy enemy,int playerX=1,int enemyX=4)
        {
            player=new PlayerCharacter(100,new Vector2Int(playerX,0));enemy=new Enemy(DungeonStepArcherAction.EnemyId,"ユミ",60,ElementType.None,new Vector2Int(enemyX,0));
            return new BattleSystem(player,new System.Collections.Generic.List<Enemy>{enemy},new Deck(),customGaugeSpeed:0,randomProvider:new SeededBattleRandom(7),enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());
        }
        private static void Frames(BattleSystem b,int count){for(int i=0;i<count;i++)b.TickFrame(17);}
        [TestCase(false)][TestCase(true)]
        public void 隙439は発射後の実待ちだけを副作用なく読み72境界で後退表示から分離する(bool left)
        {
            var b=Battle(out var p,out var e,left?4:1,left?1:4);b.TickFrame(17);Assert.IsFalse(b.TryGetEnemyRecoveryPreview(e,out _,out _));p.MoveTo(new Vector2Int(left?2:3,0));Frames(b,30);
            Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out var elapsed,out var total));Assert.AreEqual(0,elapsed);Assert.AreEqual(72,total);Assert.AreEqual(100,p.CurrentHp);Assert.IsEmpty(b.EnemyAttackTiles);
            for(int i=0;i<100;i++){Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out var same,out _));Assert.AreEqual(elapsed,same);}Assert.AreEqual(left?1:4,e.GridPosition.X);
            Frames(b,71);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out elapsed,out total));Assert.AreEqual(71,elapsed);Frames(b,1);Assert.IsFalse(b.TryGetEnemyRecoveryPreview(e,out _,out _));Assert.AreEqual(left?0:5,e.GridPosition.X);Assert.AreEqual(100,p.CurrentHp);
        }
        [TestCase(BattlePauseReason.User)][TestCase(BattlePauseReason.CustomScreen)]
        public void 隙439はポーズ中に色形と残りを進めず解除後も同じ期限を守る(BattlePauseReason reason)
        {
            var b=Battle(out var p,out var e);b.TickFrame(17);p.MoveTo(new Vector2Int(2,0));Frames(b,40);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out var elapsed,out var total));b.Pause(reason);Frames(b,200);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out var stopped,out _));Assert.AreEqual(elapsed,stopped);b.Resume(reason);Frames(b,total-elapsed);Assert.IsFalse(b.TryGetEnemyRecoveryPreview(e,out _,out _));
        }
        [Test] public void 隙439は未発射の隣接待ちと旧弓と中断死亡を反撃窓と表示しない()
        {
            var b=Battle(out var p,out var e,3);Frames(b,40);Assert.IsFalse(b.TryGetEnemyRecoveryPreview(e,out _,out _));
            b=Battle(out p,out e);b.TickFrame(17);p.MoveTo(new Vector2Int(2,0));Frames(b,30);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out _,out _));e.ApplyStun(10000);Frames(b,1);Assert.IsFalse(b.TryGetEnemyRecoveryPreview(e,out _,out _));e.TakeDamage(1000,ElementType.None);Assert.IsFalse(b.TryGetEnemyRecoveryPreview(e,out _,out _));
            p=new PlayerCharacter(100,new Vector2Int(1,0));e=new Enemy(DungeonCoreFactory.TrialArcherEnemyId,"旧ユミ",60,ElementType.None,new Vector2Int(4,0));b=new BattleSystem(p,new System.Collections.Generic.List<Enemy>{e},new Deck(),customGaugeSpeed:0,enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());Frames(b,40);Assert.IsFalse(b.TryGetEnemyRecoveryPreview(e,out _,out _));
        }
        [TestCase(false)][TestCase(true)]
        public void 隙439の息継ぎは同じ論理時点で静止し予告と期限と無効化では残さない(bool flip)
        {
            var go=new UnityEngine.GameObject("Recovery439");try{
                var renderer=go.AddComponent<UnityEngine.SpriteRenderer>();var view=go.AddComponent<Olca.Presentation.Battle.EnemyView>();typeof(Olca.Presentation.Battle.EnemyView).GetField("enemyImage",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,renderer);view.Initialize(new Enemy(DungeonStepArcherAction.EnemyId,"ユミ",60,ElementType.None,new Vector2Int(4,0)));renderer.flipX=flip;
                var position=renderer.transform.localPosition;var scale=renderer.transform.localScale;view.RenderTrialArcher(false,0,2000,10,72);var line=go.transform.Find("ArcherRecoveryBreath439");
                if(line==null)line=renderer.transform.Find("ArcherRecoveryBreath439");Assert.IsNotNull(line);var cue=line.GetComponent<UnityEngine.LineRenderer>();Assert.IsTrue(cue.enabled);var point=cue.GetPosition(1);var color=cue.startColor;var material=renderer.sharedMaterial;Assert.AreSame(material,cue.sharedMaterial);
                view.RenderTrialArcher(false,0,2000,10,72);Assert.AreEqual(point,cue.GetPosition(1));Assert.AreEqual(color,cue.startColor);Assert.AreEqual(position,renderer.transform.localPosition);Assert.AreEqual(scale,renderer.transform.localScale);
                view.RenderTrialArcher(false,0,2500,20,72);Assert.AreNotEqual(point,cue.GetPosition(1));view.RenderTrialArcher(true,20,2500,20,72);Assert.IsFalse(cue.enabled);view.RenderTrialArcher(false,0,3000,72,72);Assert.IsFalse(cue.enabled);view.RenderTrialArcher(false,0,3000,10,72);Assert.IsTrue(cue.enabled);
                var world=go.AddComponent<Olca.Presentation.Field.WorldEnemyView>();typeof(Olca.Presentation.Field.WorldEnemyView).GetField("enemyView",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(world,view);
                world.Initialize((Enemy)typeof(Olca.Presentation.Battle.EnemyView).GetField("enemy",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(view),0);view.RenderTrialArcher(false,0,3000,10,72);Assert.IsTrue(cue.enabled);
                var field=go.AddComponent<Olca.Presentation.Field.GameFieldView>();var list=(System.Collections.Generic.List<Olca.Presentation.Field.WorldEnemyView>)typeof(Olca.Presentation.Field.GameFieldView).GetField("enemyViews",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(field);list.Add(world);field.ReleasePresentation();Assert.IsFalse(cue.enabled);Assert.IsNotNull(renderer.sprite);Assert.AreSame(material,renderer.sharedMaterial);
                view.RenderTrialArcher(false,0,3000,10,72);world.OnBattleEnded();Assert.IsFalse(cue.enabled);view.RenderTrialArcher(false,0,3000,10,72);view.HideHp();Assert.IsFalse(cue.enabled);
                view.RenderTrialArcher(false,0,3000,10,72);typeof(Olca.Presentation.Battle.EnemyView).GetMethod("OnDisable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.IsFalse(cue.enabled);Assert.IsNotNull(material);
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }

        [TestCase(false)] [TestCase(true)]
        public void 弓429は発射後72フレームを反撃に残し一度だけ後退する(bool left)
        {
            var b=Battle(out var p,out var e,left?4:1,left?1:4);b.TickFrame(17);Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out var target,out _,out _));Assert.AreEqual(p.GridPosition,target);
            p.MoveTo(new Vector2Int(left?2:3,0));Frames(b,30);Assert.AreEqual(100,p.CurrentHp);Assert.IsEmpty(b.EnemyAttackTiles);
            e.TakeDamage(10,ElementType.None);Assert.AreEqual(50,e.CurrentHp);Frames(b,71);Assert.AreEqual(left?1:4,e.GridPosition.X,"反撃時間内は移動しない");
            Frames(b,1);Assert.AreEqual(left?0:5,e.GridPosition.X);Assert.AreEqual(100,p.CurrentHp,"後退自体にダメージなし");
        }
        [TestCase(false)] [TestCase(true)]
        public void 弓429は初期隣接にも猶予を与え追跡されても連続後退しない(bool left)
        {
            var b=Battle(out var p,out var e,left?3:2,left?2:3);Frames(b,72);Assert.AreEqual(left?2:3,e.GridPosition.X);Frames(b,1);Assert.AreEqual(left?1:4,e.GridPosition.X);
            p.MoveTo(new Vector2Int(left?2:3,0));Frames(b,300);Assert.AreEqual(left?1:4,e.GridPosition.X);Assert.AreEqual(100,p.CurrentHp);Assert.IsEmpty(b.EnemyAttackTiles);
        }
        [TestCase(false)] [TestCase(true)]
        public void 弓429は盤面端で止まり反対側へワープしない(bool left)
        {var b=Battle(out var p,out var e,left?1:4,left?0:5);Frames(b,300);Assert.AreEqual(left?0:5,e.GridPosition.X);Assert.AreEqual(100,p.CurrentHp);}
        [Test] public void 弓429は障害物で退けず取り除いても同じ発射分を再試行しない()
        {
            var b=Battle(out var p,out var e,2,3);var obstacle=new FieldObstacle("block",1);b.Field.PlaceObstacle(new Vector2Int(4,0),obstacle);Frames(b,73);Assert.AreEqual(3,e.GridPosition.X);obstacle.TakeDamage(1);Frames(b,200);Assert.AreEqual(3,e.GridPosition.X);Assert.AreEqual(100,p.CurrentHp);
        }
        [Test] public void 弓429は穴へ後退せず地形変更後も連続再試行しない()
        {var b=Battle(out var p,out var e,2,3);b.Field.ChangePanelType(new Vector2Int(4,0),PanelType.Hole);Frames(b,73);Assert.AreEqual(3,e.GridPosition.X);b.Field.ChangePanelType(new Vector2Int(4,0),PanelType.Normal);Frames(b,200);Assert.AreEqual(3,e.GridPosition.X);}
        [Test] public void 弓429は他の生存敵を通過しない()
        {
            var p=new PlayerCharacter(100,new Vector2Int(2,0));var e=new Enemy(DungeonStepArcherAction.EnemyId,"ユミ",60,ElementType.None,new Vector2Int(3,0));var blocker=new Enemy(DungeonCoreFactory.TrialArcherEnemyId,"旧ユミ",60,ElementType.None,new Vector2Int(4,0));
            var b=new BattleSystem(p,new System.Collections.Generic.List<Enemy>{e,blocker},new Deck(),customGaugeSpeed:0,enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());Frames(b,73);Assert.AreEqual(3,e.GridPosition.X);Assert.AreEqual(4,blocker.GridPosition.X);
        }
        [Test] public void 弓429の独立ルートは旧弓のIDと定義を上書きしない()
        {
            var cards=new SimpleCardFactory();var legacy=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(20,30,19),cards.CreateStarterDeck()).Definitions;var normal=new EnemyPoiseDefinition(30,18,180);var boss=new EnemyPoiseDefinition(60,18,180);
            var old=DungeonCoreFactory.CreateTrialArcherRoute(legacy,cards,normal,boss);var before=old.RouteHash;var next=DungeonCoreFactory.CreateTrialStepArcherRoute(legacy,cards,normal,boss);Assert.AreNotEqual(old.RouteId,next.RouteId);Assert.AreNotEqual(old.RouteHash,next.RouteHash);Assert.AreEqual(before,DungeonCoreFactory.CreateTrialArcherRoute(legacy,cards,normal,boss).RouteHash);
            var map=next.CreateInitialMap(0);map.ValidateFinalFloorForDeparture();CollectionAssert.AreEqual(new[]{3,17},map.MapCells.Where(c=>c.Enemy!=null).Select(c=>c.Index));Assert.AreEqual(DungeonStepArcherAction.EnemyId,map.MapCells[3].Enemy.EnemyId);Assert.AreEqual(DungeonCoreFactory.TrialArcherEnemyId,old.CreateInitialMap(0).MapCells[3].Enemy.EnemyId);
        }
        [TestCase(BattlePauseReason.User)] [TestCase(BattlePauseReason.CustomScreen)]
        public void 弓429は反撃待ちをポーズで消費しない(BattlePauseReason reason)
        {var b=Battle(out var p,out var e,3);Frames(b,40);b.Pause(reason);Frames(b,200);Assert.AreEqual(4,e.GridPosition.X);b.Resume(reason);Frames(b,32);Assert.AreEqual(4,e.GridPosition.X);Frames(b,1);Assert.AreEqual(5,e.GridPosition.X);}
        [Test] public void 弓429の表示は12論理フレームで一マス進み時計停止中は動かない()
        {
            var go=new UnityEngine.GameObject("StepArcher429");var gridGo=new UnityEngine.GameObject("Grid429");try{
                var renderer=go.AddComponent<UnityEngine.SpriteRenderer>();var view=go.AddComponent<Olca.Presentation.Battle.EnemyView>();var world=go.AddComponent<Olca.Presentation.Field.WorldEnemyView>();var grid=gridGo.AddComponent<Olca.Presentation.Field.WorldBattleGridView>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                typeof(Olca.Presentation.Battle.EnemyView).GetField("enemyImage",flags).SetValue(view,renderer);typeof(Olca.Presentation.Field.WorldEnemyView).GetField("enemyView",flags).SetValue(world,view);
                var e=new Enemy(DungeonStepArcherAction.EnemyId,"ユミ",60,ElementType.None,new Vector2Int(4,0));world.Initialize(e,0);world.OnBattleStarted(grid);world.SetAttackWindup(false,logicalUnits:1000);float from=go.transform.position.x;e.MoveTo(new Vector2Int(5,0));world.SetAttackWindup(false,logicalUnits:1000);Assert.AreEqual(from,go.transform.position.x,.0001f);world.SetAttackWindup(false,logicalUnits:1300);float middle=go.transform.position.x;Assert.AreEqual((from+grid.GridIndexToWorldX(5))*.5f,middle,.0001f);world.SetAttackWindup(false,logicalUnits:1300);Assert.AreEqual(middle,go.transform.position.x);Assert.AreEqual(5,e.GridPosition.X);world.SetAttackWindup(false,logicalUnits:1600);Assert.AreEqual(grid.GridIndexToWorldX(5),go.transform.position.x,.0001f);
            }finally{UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(gridGo);}
        }
        [Test] public void 弓429は死亡後に後退の予約を残さない()
        {var b=Battle(out var p,out var e,3);Frames(b,40);e.TakeDamage(1000,ElementType.None);Frames(b,100);Assert.AreEqual(4,e.GridPosition.X);Assert.IsEmpty(b.EnemyAttackTiles);}
    }
}

namespace Olca.Tests.Application
{
    public sealed class DungeonPair447Tests
    {
        private static FloorSequenceDefinitions Route(out SimpleCardFactory cards)
        {
            cards=new SimpleCardFactory();var catalog=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(20,30,19),cards.CreateStarterDeck()).Definitions;
            return DungeonCoreFactory.CreateTrialPairRoute447(catalog,cards,new EnemyPoiseDefinition(30,18,180));
        }
        private static BattleSystem Pair(out PlayerCharacter p,out Enemy archer,out Enemy sword,int column=2,int swordStartupFrames=0)
        {
            p=new PlayerCharacter(1000,new Vector2Int(column,0));archer=new Enemy("boss",DungeonStepArcherAction.PairTrialBossName,60,ElementType.None,new Vector2Int(4,0));sword=new Enemy(DungeonCoreFactory.TrialSwordEnemyId,"ソードスライム（カリ）",50,ElementType.None,new Vector2Int(3,0));
            return new BattleSystem(p,new System.Collections.Generic.List<Enemy>{archer,sword},new Deck(),customGaugeSpeed:0,cardDatabase:new SimpleCardFactory(cardTimings:new System.Collections.Generic.Dictionary<string,PlayerAttackTiming>{{SimpleCardFactory.Sword,new PlayerAttackTiming(swordStartupFrames,0)}}),enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());
        }
        private static void Frames(BattleSystem b,int count){for(int n=0;n<count;n++)b.TickFrame(17);}
        [Test] public void 連携447は二体だけの別ルートで旧ルートと通常ボスAIを変更せず保存復元できる()
        {
            var route=Route(out var cards);var legacy=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(20,30,19),cards.CreateStarterDeck()).Definitions;var normal=new EnemyPoiseDefinition(30,18,180);var boss=new EnemyPoiseDefinition(60,18,180);var before=DungeonCoreFactory.CreateTrialStepArcherRoute(legacy,cards,normal,boss).RouteHash;
            var map=route.CreateInitialMap(0);map.ValidateFinalFloorForDeparture();Assert.AreEqual(8,map.TotalCellCount);Assert.AreEqual(2,map.MapCells.Count(c=>c.Enemy!=null));Assert.AreEqual(CellType.Boss,map.MapCells[3].Type);Assert.IsTrue(DungeonStepArcherAction.IsPairTrialBoss(map.MapCells[3].Enemy));Assert.AreEqual(DungeonCoreFactory.TrialSwordEnemyId,map.MapCells[4].Enemy.EnemyId);Assert.AreEqual(before,DungeonCoreFactory.CreateTrialStepArcherRoute(legacy,cards,normal,boss).RouteHash);
            var provider=DungeonCoreFactory.CreateTrialCardEnemyAI();Assert.IsNull(provider.Create(new Enemy("boss","ボス",200,ElementType.None,new Vector2Int(4,0)),cards));Assert.IsNull(provider.Create(new Enemy("boss",DungeonStepArcherAction.PairTrialBossName+"X",60,ElementType.None,new Vector2Int(4,0)),cards));Assert.IsNotNull(provider.Create(map.MapCells[3].Enemy,cards));Assert.IsNull(provider.Create(new Enemy("boss",DungeonStepArcherAction.PairTrialBossName,61,ElementType.None,new Vector2Int(4,0)),cards));Assert.IsNull(provider.Create(new Enemy("boss",DungeonStepArcherAction.PairTrialBossName,60,ElementType.Fire,new Vector2Int(4,0)),cards));Assert.IsNull(provider.Create(new Enemy("other",DungeonStepArcherAction.PairTrialBossName,60,ElementType.None,new Vector2Int(4,0)),cards));Assert.IsNull(provider.Create(new Enemy("boss",DungeonStepArcherAction.PairTrialBossName,60,ElementType.None,new Vector2Int(4,0),isSummoned:true),cards));Assert.IsNotNull(provider.Create(new Enemy("boss",DungeonStepArcherAction.PairTrialBossName,60,ElementType.None,new Vector2Int(4,0),poiseDefinition:new EnemyPoiseDefinition(45,21,210)),cards),"強靭は既存の通常調整を許し、IDと名義と固定HP属性で行動を識別する");
            var cp=route.CreateDepartureSession();var factory=new DungeonCoreFactory(new SeededBattleRandom(447),new UnityLogger(),()=>cards,enemies:provider);var manager=factory.Create(new DungeonCoreFactory.Launch{Map=map,Player=new PlayerCharacter(100),Deck=cards.CreateStarterDeck(),Checkpoints=cp});
            Assert.IsTrue(CheckpointCodec.TryRestore(cp.Store.Read(),cp.Definitions,out var restored,out var error),error);Assert.IsTrue(DungeonStepArcherAction.IsPairTrialBoss(restored.Map.MapCells[3].Enemy));Assert.AreEqual(CellType.Boss,restored.Map.MapCells[3].Type);Assert.AreEqual(2,restored.Map.MapCells.Count(c=>c.Enemy!=null));
        }
        [Test] public void 連携447は通常歩行接触で視界内の二体が参加し前衛三と弓四と主人公一へ配置する()
        {
            var route=Route(out var cards);var map=route.CreateInitialMap(0);var cp=route.CreateDepartureSession();var factory=new DungeonCoreFactory(new SeededBattleRandom(447),new UnityLogger(),()=>cards,enemies:DungeonCoreFactory.CreateTrialCardEnemyAI());var manager=factory.Create(new DungeonCoreFactory.Launch{Map=map,Player=new PlayerCharacter(100),Deck=cards.CreateStarterDeck(),Checkpoints=cp});
            for(int n=0;n<1200&&manager.CurrentBattle==null;n++)manager.TickFrame(17);var battle=manager.CurrentBattle;Assert.IsNotNull(battle,"接触を直接呼ばず通常の歩行から開始する");Assert.AreEqual(2,battle.Enemies.Count);Assert.AreEqual(1,battle.Player.GridPosition.X);Assert.AreEqual(4,battle.Enemies.Single(DungeonStepArcherAction.IsPairTrialBoss).GridPosition.X);Assert.AreEqual(3,battle.Enemies.Single(e=>e.EnemyId==DungeonCoreFactory.TrialSwordEnemyId).GridPosition.X);
        }
        [TestCase(true)][TestCase(false)] public void 連携447の実登録AIを検証用12frame前隙で重ね片方の死亡でも他方の印を保つ(bool cancelArcher)
        {
            var b=Pair(out var p,out var a,out var s,swordStartupFrames:12);var field=typeof(BattleSystem).GetField("enemyAttackTelegraphs",BindingFlags.Instance|BindingFlags.NonPublic);
            int Owners()=>((System.Collections.IDictionary)field.GetValue(b)).Count;
            for(int n=0;n<50&&Owners()<2;n++)b.TickFrame(17);Assert.AreEqual(2,Owners());Assert.Contains(new Vector2Int(2,0),b.EnemyAttackTiles.ToList());Assert.AreEqual(1,b.EnemyAttackTiles.Count,"重なっても表示マスは一つ");
            (cancelArcher?a:s).TakeDamage(10000,ElementType.None);b.TickFrame(17);Assert.AreEqual(1,Owners());Assert.Contains(new Vector2Int(2,0),b.EnemyAttackTiles.ToList());(cancelArcher?s:a).TakeDamage(10000,ElementType.None);b.TickFrame(17);Assert.IsEmpty(b.EnemyAttackTiles);
        }
        [Test] public void 連携447は既定の即時ソード攻撃で同じマスの持続する弓予告を消さない()
        {
            var b=Pair(out var p,out var a,out var s);b.TickFrame(17);Assert.AreEqual(1000,p.CurrentHp);Assert.Contains(new Vector2Int(2,0),b.EnemyAttackTiles.ToList());b.TickFrame(17);Assert.AreEqual(970,p.CurrentHp);Assert.Contains(new Vector2Int(2,0),b.EnemyAttackTiles.ToList());Assert.IsTrue(b.TryGetEnemyAttackPreview(a,out var target,out _,out _));Assert.AreEqual(new Vector2Int(2,0),target);s.TakeDamage(10000,ElementType.None);b.TickFrame(17);Assert.Contains(target,b.EnemyAttackTiles.ToList());a.TakeDamage(10000,ElementType.None);b.TickFrame(17);Assert.IsEmpty(b.EnemyAttackTiles);
        }
        [TestCase(false)][TestCase(true)] public void 連携447はどちらを先に倒しても二体撃破後だけ通常勝利とクリアを保存する(bool archerFirst)
        {
            var route=Route(out var cards);var cp=route.CreateDepartureSession();var factory=new DungeonCoreFactory(new SeededBattleRandom(447),new UnityLogger(),()=>cards,enemies:DungeonCoreFactory.CreateTrialCardEnemyAI());var manager=factory.Create(new DungeonCoreFactory.Launch{Map=route.CreateInitialMap(0),Player=new PlayerCharacter(100),Deck=cards.CreateStarterDeck(),Checkpoints=cp});manager.OnCardRewardPresented+=_=>manager.SelectCardReward(null);
            for(int n=0;n<1200&&manager.CurrentBattle==null;n++)manager.TickFrame(17);var b=manager.CurrentBattle;Assert.IsNotNull(b);if(b.CustomScreen.IsOpen){b.CustomScreen.Confirm();b.CustomScreen.Close();b.Resume(BattlePauseReason.CustomScreen);}var archer=b.Enemies.Single(DungeonStepArcherAction.IsPairTrialBoss);var sword=b.Enemies.Single(e=>e.EnemyId==DungeonCoreFactory.TrialSwordEnemyId);
            (archerFirst?archer:sword).TakeDamage(10000,ElementType.None);manager.TickFrame(17);Assert.IsFalse(b.IsGameOver);Assert.IsFalse(manager.Dungeon.IsDungeonCleared,"区間終了対象が先に死んでも残敵がいる間はクリアしない");(archerFirst?sword:archer).TakeDamage(10000,ElementType.None);
            for(int n=0;n<2000&&manager.CurrentPhase!=GamePhase.DungeonCleared;n++){
                manager.TickFrame(17);if(manager.IsBattleEndPresentationPending)manager.CompleteBattleEndPresentation();if(manager.Dungeon.PendingCurrencyReward>0)manager.SelectCurrencyReward(true);if(manager.Dungeon.PendingItemReward!=null)manager.SelectItemReward(false);if(manager.CurrentPhase==GamePhase.Dungeon&&!manager.Dungeon.IsInBattle)manager.ResumeAfterBattle();
            }
            Assert.AreEqual(GamePhase.DungeonCleared,manager.CurrentPhase);Assert.IsTrue(manager.Dungeon.IsDungeonCleared);Assert.IsTrue(CheckpointCodec.TryRestore(cp.Store.Read(),cp.Definitions,out var restored,out var error),error);Assert.IsNull(restored.Map.MapCells[3].Enemy);Assert.IsNull(restored.Map.MapCells[4].Enemy);
        }
        [TestCase(false)][TestCase(true)] public void 連携447は既存ソードとボムの実使用で当たる相手を変え性能を変更しない(bool bomb)
        {
            var b=Pair(out var p,out var a,out var s,bomb?1:2);var cards=new SimpleCardFactory();b.CardUsage.EnqueueCards(new System.Collections.Generic.List<Card>{cards.CreateById(bomb?SimpleCardFactory.Bomb:SimpleCardFactory.Sword)});Assert.IsTrue(b.UseCurrentCard());for(int n=0;n<120&&s.CurrentHp==50;n++)b.TickFrame(17);
            Assert.AreEqual(bomb?10:20,s.CurrentHp);Assert.AreEqual(bomb?20:60,a.CurrentHp,"範囲外や未命中を複数命中と扱わない");
        }
        [Test] public void 連携447の区間ボスだけが既存の後退弓連番を表示し通常ボス表示を維持する()
        {
            var go=new UnityEngine.GameObject("PairArcher447");try{var renderer=go.AddComponent<UnityEngine.SpriteRenderer>();var view=go.AddComponent<Olca.Presentation.Battle.EnemyView>();typeof(Olca.Presentation.Battle.EnemyView).GetField("enemyImage",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,renderer);view.Initialize(new Enemy("boss",DungeonStepArcherAction.PairTrialBossName,60,ElementType.None,new Vector2Int(4,0)));Assert.IsTrue(view.IsTrialArcher&&view.IsStepArcher&&view.IsBossGauge);Assert.AreEqual(256,renderer.sprite.rect.width);view.RenderTrialArcher(true,20,1000);Assert.AreEqual(6*256,renderer.sprite.rect.x);view.Initialize(new Enemy("boss","ボス",200,ElementType.None,new Vector2Int(4,0)));Assert.IsFalse(view.IsTrialArcher||view.IsStepArcher);Assert.IsTrue(view.IsBossGauge);}finally{UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}

namespace Olca.Tests.Application
{
    public sealed class DungeonFlying455Tests
    {
        private BattleSystem Battle(out PlayerCharacter p,out Enemy e,int column=1)
        {
            p=new PlayerCharacter(100,new Vector2Int(column,0));e=new Enemy("boss",DungeonFlyingDive455.BossName,40,ElementType.None,new Vector2Int(4,0));
            return new BattleSystem(p,new System.Collections.Generic.List<Enemy>{e},new Deck(),customGaugeSpeed:0,randomProvider:new SeededBattleRandom(7),enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());
        }
        private static void Frames(BattleSystem b,int n){for(int k=0;k<n;k++)b.TickFrame(17);}
        [TestCase(0)][TestCase(2)]
        public void 飛行455は実登録AIの固定マスを避けると空いた旧位置へ着地して反撃窓を作る(int dodge)
        {
            var b=Battle(out var p,out var e);b.TickFrame(17);Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out var locked,out var age,out var total));Assert.AreEqual(new Vector2Int(1,0),locked);Assert.AreEqual(42,total);
            p.MoveTo(new Vector2Int(dodge,0));Frames(b,41);Assert.AreEqual(4,e.GridPosition.X);Assert.AreEqual(100,p.CurrentHp);Assert.IsTrue(b.EnemyAttackTiles.Contains(locked));
            Frames(b,1);Assert.AreEqual(1,e.GridPosition.X);Assert.AreEqual(100,p.CurrentHp);Assert.IsEmpty(b.EnemyAttackTiles);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out age,out total));Assert.AreEqual(0,age);Assert.AreEqual(90,total);
            Frames(b,89);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out age,out total));Assert.AreEqual(89,age);Frames(b,1);Assert.IsFalse(b.TryGetEnemyRecoveryPreview(e,out _,out _));
        }
        [Test]
        public void 飛行455は予告に残ると一度10被弾し占有マスへ重ならず元位置で待つ()
        {
            var b=Battle(out var p,out var e);b.TickFrame(17);Frames(b,42);Assert.AreEqual(90,p.CurrentHp);Assert.AreEqual(4,e.GridPosition.X);Frames(b,60);Assert.AreEqual(90,p.CurrentHp);Assert.IsEmpty(b.EnemyAttackTiles);
        }
        [TestCase(BattlePauseReason.User)][TestCase(BattlePauseReason.CustomScreen)]
        public void 飛行455は予告と反撃窓を一括停止し読取では進めない(BattlePauseReason reason)
        {
            var b=Battle(out var p,out var e);b.TickFrame(17);Frames(b,12);Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out var tile,out var before,out _));b.Pause(reason);Frames(b,120);Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out var same,out var stopped,out _));Assert.AreEqual(tile,same);Assert.AreEqual(before,stopped);b.Resume(reason);p.MoveTo(new Vector2Int(2,0));Frames(b,42-before);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out before,out _));b.Pause(reason);Frames(b,120);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out stopped,out _));Assert.AreEqual(before,stopped);
        }
        [Test] public void 飛行455は中断死亡で自分の予告だけを消す()
        {
            var p=new PlayerCharacter(100,new Vector2Int(1,0));var e=new Enemy("boss",DungeonFlyingDive455.BossName,40,ElementType.None,new Vector2Int(4,0));var other=new Enemy("boss",DungeonFlyingDive455.BossName,40,ElementType.None,new Vector2Int(3,0));var b=new BattleSystem(p,new System.Collections.Generic.List<Enemy>{e,other},new Deck(),customGaugeSpeed:0,enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());b.TickFrame(17);e.TakeDamage(1000,ElementType.None);Frames(b,1);Assert.IsTrue(b.EnemyAttackTiles.Contains(new Vector2Int(1,0)));other.TakeDamage(1000,ElementType.None);Frames(b,1);Assert.IsEmpty(b.EnemyAttackTiles);Assert.AreEqual(100,p.CurrentHp);
        }
        [Test] public void 飛行455は予告後に穴になった着地点へ移動せず別マスを攻撃しない()
        {
            var b=Battle(out var p,out var e);b.TickFrame(17);p.MoveTo(new Vector2Int(2,0));b.Field.ChangePanelType(new Vector2Int(1,0),PanelType.Hole);Frames(b,42);Assert.AreEqual(4,e.GridPosition.X);Assert.AreEqual(100,p.CurrentHp);Assert.IsEmpty(b.EnemyAttackTiles);
        }
        [Test] public void 飛行455は他敵が着地点を占有すると重ならず元位置に留まる()
        {
            var p=new PlayerCharacter(100,new Vector2Int(1,0));var e=new Enemy("boss",DungeonFlyingDive455.BossName,40,ElementType.None,new Vector2Int(4,0));var other=new Enemy("blocker455","障害",40,ElementType.None,new Vector2Int(3,0));other.ApplyStun(10000);var b=new BattleSystem(p,new System.Collections.Generic.List<Enemy>{e,other},new Deck(),customGaugeSpeed:0,enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());b.TickFrame(17);p.MoveTo(new Vector2Int(2,0));other.MoveTo(new Vector2Int(1,0));Frames(b,42);Assert.AreEqual(4,e.GridPosition.X);Assert.AreEqual(1,other.GridPosition.X);Assert.AreEqual(100,p.CurrentHp);
        }
        [Test] public void 飛行455の共用絵は別AIの読取姿勢だけを描き旧敵を変えない()
        {
            var go=new UnityEngine.GameObject("Flying455View");try{
                var renderer=go.AddComponent<UnityEngine.SpriteRenderer>();var view=go.AddComponent<Olca.Presentation.Battle.EnemyView>();typeof(Olca.Presentation.Battle.EnemyView).GetField("enemyImage",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,renderer);var e=new Enemy("boss",DungeonFlyingDive455.BossName,40,ElementType.None,new Vector2Int(4,0));view.Initialize(e);Assert.IsTrue(view.IsTrialFlying455);Assert.IsFalse(view.IsTrialArcher);view.RenderTrialFlying455(true,31,1550);var body=view.BodyRenderer;Assert.AreEqual("trial_fly454_2",body.sprite.name);Assert.AreEqual(256,body.sprite.rect.width);Assert.AreEqual(UnityEngine.FilterMode.Point,body.sprite.texture.filterMode);var origin=body.transform.localPosition;for(int n=0;n<20;n++)view.RenderTrialFlying455(true,31,1550);Assert.AreEqual(origin,body.transform.localPosition);Assert.AreEqual(4,e.GridPosition.X);view.RenderTrialFlying455(false,0,2100,0,90,1);Assert.IsFalse(body.flipX);Assert.AreEqual("trial_fly454_3",body.sprite.name);Assert.Less(body.transform.localPosition.y,origin.y);
                view.Initialize(new Enemy("boss","ボス",200,ElementType.None,new Vector2Int(4,0)));Assert.IsFalse(view.IsTrialFlying455);var previous=body.transform.localPosition;view.RenderTrialFlying455(true,31,1550);Assert.AreEqual(previous,body.transform.localPosition);
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test] public void 飛行455の新出撃は旧定義と保存契約を変えず一体だけの最終階層を復元する()
        {
            var cards=new SimpleCardFactory();var normal=new EnemyPoiseDefinition(45,21,210);var boss=new EnemyPoiseDefinition(90,21,210);var legacy=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(20,30,19),cards.CreateStarterDeck()).Definitions;
            var old=DungeonCoreFactory.CreateTrialPairRoute447(legacy,cards,normal).RouteHash;var route=DungeonCoreFactory.CreateTrialFlying455(legacy,cards,normal);Assert.AreEqual(DungeonCoreFactory.TrialFlyingRoute455,route.RouteId);var initial=route.CreateInitialMap(0);initial.ValidateFinalFloorForDeparture();Assert.AreEqual(1,initial.MapCells.Count(c=>c.Enemy!=null));Assert.IsTrue(DungeonFlyingDive455.Matches(initial.MapCells[3].Enemy));Assert.AreEqual(old,DungeonCoreFactory.CreateTrialPairRoute447(legacy,cards,normal).RouteHash);
            Assert.IsFalse(DungeonFlyingDive455.Matches(new Enemy("boss","ボス",40,ElementType.None,new Vector2Int(4,0))));Assert.IsFalse(DungeonFlyingDive455.Matches(new Enemy("boss",DungeonFlyingDive455.BossName,41,ElementType.None,new Vector2Int(4,0))));
            var go=new UnityEngine.GameObject("Flying455Entry");go.SetActive(false);try{var controller=go.AddComponent<Olca.Application.Dungeon.DungeonBattleController>();controller.ConfigureDungeonSelection(new[]{DungeonCoreFactory.CreateTrialPairRoute447(legacy,cards,normal),route});Assert.IsTrue((bool)typeof(Olca.Application.Dungeon.DungeonBattleController).GetMethod("DungeonUnlocked",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(controller,new object[]{1}),"新しい任意試用だけはクリア履歴なしで通常選択できる");}finally{UnityEngine.Object.DestroyImmediate(go);}
            var cp=route.CreateDepartureSession();var factory=new DungeonCoreFactory(new SeededBattleRandom(7),new UnityLogger(),()=>cards,enemies:DungeonCoreFactory.CreateTrialCardEnemyAI());var game=factory.CreatePreview(initial,new PlayerCharacter(100),cards.CreateStarterDeck(),cp);Assert.IsTrue(CheckpointCodec.TryRestore(cp.Store.Read(),cp.Definitions,out var restored,out var error),error);Assert.IsTrue(DungeonFlyingDive455.Matches(restored.Map.MapCells[3].Enemy));
        }
    }
}

namespace Olca.Tests.Application
{
    public sealed class DungeonSequence456Tests
    {
        private static FloorSequenceDefinitions Route(out SimpleCardFactory cards,out EnemyPoiseDefinition normal,out CheckpointDefinitions legacy)
        {
            cards=new SimpleCardFactory();normal=new EnemyPoiseDefinition(45,21,210);
            legacy=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(20,30,19),cards.CreateStarterDeck()).Definitions;
            return DungeonCoreFactory.CreateTrialSequence456(legacy,cards,normal);
        }
        [Test] public void 連戦456は旧単体の定義を保ち二体から飛行への独立した任意出撃を作る()
        {
            var route=Route(out var cards,out var normal,out var legacy);
            Assert.AreEqual(DungeonCoreFactory.TrialSequenceRoute456,route.RouteId);Assert.AreEqual(2,route.FloorCount);
            var first=route.CreateInitialMap(0);var second=route.CreateInitialMap(1);
            Assert.AreEqual(2,first.MapCells.Count(c=>c.Enemy!=null));Assert.IsTrue(DungeonStepArcherAction.IsPairTrialBoss(first.MapCells[3].Enemy));
            Assert.AreEqual(DungeonCoreFactory.TrialSwordEnemyId,first.MapCells[4].Enemy.EnemyId);
            Assert.AreEqual(1,second.MapCells.Count(c=>c.Enemy!=null));Assert.IsTrue(DungeonFlyingDive455.Matches(second.MapCells[3].Enemy));second.ValidateFinalFloorForDeparture();
            Assert.AreEqual(DungeonCoreFactory.CreateTrialPairRoute447(legacy,cards,normal).CreateInitialMap(0).MapCells[3].Enemy.MaxHp,first.MapCells[3].Enemy.MaxHp);
            var go=new UnityEngine.GameObject("Sequence456Entry");go.SetActive(false);try{
                var c=go.AddComponent<Olca.Application.Dungeon.DungeonBattleController>();c.ConfigureDungeonSelection(new[]{DungeonCoreFactory.CreateTrialFlying455(legacy,cards,normal),route});
                Assert.IsTrue((bool)c.GetType().GetMethod("DungeonUnlocked",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(c,new object[]{1}));
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test] public void 連戦456の階層移動と再読込はHPと攻略デッキを保持し敵だけ初期化する()
        {
            var route=Route(out var cards,out var normal,out var legacy);var cp=route.CreateDepartureSession();
            var factory=new DungeonCoreFactory(new SeededBattleRandom(7),new UnityLogger(),()=>cards,enemies:DungeonCoreFactory.CreateTrialCardEnemyAI());
            factory.CreatePreview(route.CreateInitialMap(0),new PlayerCharacter(100),cards.CreateStarterDeck(),cp);
            var store=new MemoryFloorSequenceStore(route);var run=new FloorSequenceSession(route,store);Assert.IsTrue(run.TryStart(cp.Store.Read(),out var error),error);
            var completed=run.Current.Snapshot.State.Copy();completed.Sequence++;completed.Boundary=CheckpointBoundary.Terminal;completed.Player.Hp=37;foreach(var enemy in completed.Enemies)enemy.Hp=0;
            Assert.IsTrue(run.TryTransferToNextFloor(0,completed,out error),error);Assert.AreEqual(1,run.Current.FloorIndex);Assert.AreEqual(37,run.Current.State.Player.CurrentHp);
            CollectionAssert.AreEqual(completed.DeckOrder,run.Current.Snapshot.State.DeckOrder);Assert.AreEqual(40,run.Current.Snapshot.State.Enemies.Single().Hp);
            var reopened=new FloorSequenceSession(route,store);Assert.IsTrue(reopened.TryLoad(out error),error);Assert.AreEqual(37,reopened.Current.State.Player.CurrentHp);Assert.AreEqual(1,reopened.Current.FloorIndex);
            Assert.IsFalse(reopened.TryTransferToNextFloor(1,completed,out _));
        }
    }
}

namespace Olca.Tests.Application
{
    public sealed class DungeonMixed462Tests
    {
        private static FloorSequenceDefinitions Route(out SimpleCardFactory cards,out CheckpointDefinitions legacy)
        {cards=new SimpleCardFactory();legacy=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(20,30,19),cards.CreateStarterDeck()).Definitions;return DungeonCoreFactory.CreateTrialMixed462(legacy,cards,new EnemyPoiseDefinition(30,18,180));}
        private static BattleSystem Battle(out PlayerCharacter p,out Enemy rear,out Enemy front,int column=2)
        {
            p=new PlayerCharacter(1000,new Vector2Int(column,0));rear=new Enemy("boss",DungeonMixedPriority462.RearName,40,ElementType.None,new Vector2Int(4,0));front=new Enemy(DungeonMixedPriority462.FrontId,DungeonMixedPriority462.FrontName,50,ElementType.None,new Vector2Int(3,0),poiseDefinition:new EnemyPoiseDefinition(30,18,180));
            return new BattleSystem(p,new System.Collections.Generic.List<Enemy>{rear,front},new Deck(),customGaugeSpeed:0,cardDatabase:new SimpleCardFactory(),enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());
        }
        private static long Units462(BattleSystem b)=>(long)typeof(BattleSystem).GetProperty("ActionPresentationTimeUnits",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(b);
        private static void Frames(BattleSystem b,int count){for(int n=0;n<count;n++)b.TickFrame(17);}
        [Test] public void 混成462は独立した任意出撃で旧定義と保存を保ち通常接触で二体が参加する()
        {
            var route=Route(out var cards,out var legacy);var normal=new EnemyPoiseDefinition(30,18,180);string old=DungeonCoreFactory.CreateTrialPairRoute447(legacy,cards,normal).RouteHash;var map=route.CreateInitialMap(0);map.ValidateFinalFloorForDeparture();Assert.AreEqual(DungeonCoreFactory.TrialMixedRoute462,route.RouteId);Assert.AreEqual(1,route.FloorCount);Assert.AreEqual(2,map.MapCells.Count(c=>c.Enemy!=null));Assert.IsTrue(DungeonMixedPriority462.IsRear(map.MapCells[3].Enemy));Assert.IsTrue(DungeonMixedPriority462.IsFront(map.MapCells[4].Enemy));Assert.AreNotEqual(old,route.RouteHash);Assert.AreEqual(old,DungeonCoreFactory.CreateTrialPairRoute447(legacy,cards,normal).RouteHash);
            var go=new UnityEngine.GameObject("Mixed462Entry");go.SetActive(false);try{var c=go.AddComponent<Olca.Application.Dungeon.DungeonBattleController>();c.ConfigureDungeonSelection(new[]{DungeonCoreFactory.CreateTrialSequence456(legacy,cards,normal),route});Assert.IsTrue((bool)c.GetType().GetMethod("DungeonUnlocked",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(c,new object[]{1}));}finally{UnityEngine.Object.DestroyImmediate(go);}
            var provider=DungeonCoreFactory.CreateTrialCardEnemyAI();Assert.IsNull(provider.Create(new Enemy("boss",DungeonMixedPriority462.RearName,60,ElementType.None,new Vector2Int(4,0)),cards));Assert.IsNull(provider.Create(new Enemy("boss","ボス",40,ElementType.None,new Vector2Int(4,0)),cards));Assert.IsNull(provider.Create(new Enemy(DungeonMixedPriority462.FrontId,DungeonMixedPriority462.FrontName,51,ElementType.None,new Vector2Int(3,0)),cards));Assert.IsNull(provider.Create(new Enemy("boss",DungeonMixedPriority462.RearName,40,ElementType.None,new Vector2Int(4,0),isSummoned:true),cards));
            var cp=route.CreateDepartureSession();var factory=new DungeonCoreFactory(new SeededBattleRandom(462),new UnityLogger(),()=>cards,enemies:provider);var core=factory.Create(new DungeonCoreFactory.Launch{Map=map,Player=new PlayerCharacter(100),Deck=cards.CreateStarterDeck(),Checkpoints=cp});Assert.IsTrue(CheckpointCodec.TryRestore(cp.Store.Read(),cp.Definitions,out var restored,out var error),error);Assert.IsTrue(DungeonMixedPriority462.IsRear(restored.Map.MapCells[3].Enemy));
            for(int n=0;n<1200&&core.CurrentBattle==null;n++)core.TickFrame(17);var battle=core.CurrentBattle;Assert.IsNotNull(battle);Assert.AreEqual(2,battle.Enemies.Count);Assert.AreEqual(1,battle.Player.GridPosition.X);Assert.AreEqual(3,battle.Enemies.Single(DungeonMixedPriority462.IsFront).GridPosition.X);Assert.AreEqual(4,battle.Enemies.Single(DungeonMixedPriority462.IsRear).GridPosition.X);
        }
        [TestCase(false,0)][TestCase(true,0)][TestCase(false,600)][TestCase(true,600)] public void 混成462は実登録の二つの固定予告を通常瞬間移動で避け反撃できる(bool dodge,int invincibilityMs)
        {
            var b=Battle(out var p,out var rear,out var front);b.ConfigureDefaultHitInvincibility(invincibilityMs);b.TickFrame(17);Assert.IsTrue(b.TryGetEnemyAttackPreview(front,out var tile,out _,out var total));Assert.AreEqual(24,total);Assert.IsTrue(b.TryGetEnemyAttackPreview(rear,out var other,out _,out total));Assert.AreEqual(30,total);Assert.AreEqual(tile,other);Assert.AreEqual(new Vector2Int(2,0),tile);
            if(dodge)Assert.IsTrue(b.PlayerMovement.TryStartNormalMove(new Vector2Int(-1,0),b.Enemies.ToList()));Frames(b,30);Assert.AreEqual(dodge?1000:invincibilityMs==0?960:970,p.CurrentHp);Assert.IsEmpty(b.EnemyAttackTiles);
            if(dodge){Assert.IsTrue(b.PlayerMovement.TryStartNormalMove(new Vector2Int(1,0),b.Enemies.ToList()));Frames(b,9);b.CardUsage.EnqueueCards(new System.Collections.Generic.List<Card>{new SimpleCardFactory().CreateById(SimpleCardFactory.Sword)});Assert.IsTrue(b.UseCurrentCard());Frames(b,2);Assert.AreEqual(20,front.CurrentHp);Assert.AreEqual(40,rear.CurrentHp);}
        }
        [Test] public void 混成462はソードで前衛をよろけさせても後衛の固定予告を消さない()
        {
            var b=Battle(out var p,out var rear,out var front);front.TakeDamage(1,ElementType.None,poiseDamage:15);b.TickFrame(17);Assert.IsTrue(b.TryGetEnemyAttackPreview(front,out _,out _,out _));b.CardUsage.EnqueueCards(new System.Collections.Generic.List<Card>{new SimpleCardFactory().CreateById(SimpleCardFactory.Sword)});Assert.IsTrue(b.UseCurrentCard());Frames(b,2);Assert.AreEqual(19,front.CurrentHp);Assert.IsTrue(front.IsStaggered);Assert.IsFalse(b.TryGetEnemyAttackPreview(front,out _,out _,out _));Assert.IsTrue(b.TryGetEnemyAttackPreview(rear,out var target,out _,out _));Assert.Contains(target,b.EnemyAttackTiles.ToList());
        }
        [TestCase(BattlePauseReason.User)][TestCase(BattlePauseReason.CustomScreen)] public void 混成462はCustomと通常停止で両予告と全時計を停止する(BattlePauseReason reason)
        {
            var b=Battle(out var p,out var rear,out var front);b.TickFrame(17);Frames(b,9);Assert.IsTrue(b.TryGetEnemyAttackPreview(front,out var target,out var age,out _));var frame=b.LogicalFrame;var units=Units462(b);b.Pause(reason);Frames(b,120);Assert.AreEqual(frame,b.LogicalFrame);Assert.AreEqual(units,Units462(b));Assert.IsTrue(b.TryGetEnemyAttackPreview(front,out var same,out var elapsed,out _));Assert.AreEqual(target,same);Assert.AreEqual(age,elapsed);Assert.IsTrue(b.TryGetEnemyAttackPreview(rear,out same,out elapsed,out _));Assert.AreEqual(age,elapsed);Assert.AreEqual(1000,p.CurrentHp);b.Resume(reason);
        }
        [TestCase(false)][TestCase(true)] public void 混成462は重なる予告の片方を倒しても他方の印を消さない(bool rearFirst)
        {
            var b=Battle(out var p,out var rear,out var front);b.TickFrame(17);Assert.AreEqual(1,b.EnemyAttackTiles.Count);(rearFirst?rear:front).TakeDamage(10000,ElementType.None);b.TickFrame(17);Assert.Contains(new Vector2Int(2,0),b.EnemyAttackTiles.ToList());Assert.IsTrue(b.TryGetEnemyAttackPreview(rearFirst?front:rear,out _,out _,out _));(rearFirst?front:rear).TakeDamage(10000,ElementType.None);b.TickFrame(17);Assert.IsEmpty(b.EnemyAttackTiles);
        }
        [TestCase(false)][TestCase(true)] public void 混成462は既存ソードなら前衛だけボムなら後衛を先に撃破する(bool bomb)
        {
            var b=Battle(out var p,out var rear,out var front,bomb?1:2);var cards=new SimpleCardFactory();var card=cards.CreateById(bomb?SimpleCardFactory.Bomb:SimpleCardFactory.Sword);b.CardUsage.EnqueueCards(new System.Collections.Generic.List<Card>{card});Assert.IsTrue(b.UseCurrentCard());for(int n=0;n<120&&front.CurrentHp==50;n++)b.TickFrame(17);Assert.AreEqual(bomb?10:20,front.CurrentHp);Assert.AreEqual(bomb?0:40,rear.CurrentHp);Assert.AreEqual(bomb?40:30,card.GetFinalPower(p.AttackPower));
        }
        [TestCase(false)][TestCase(true)] public void 混成462はどちらの撃破順でも全員撃破後だけクリアし保存を復元できる(bool rearFirst)
        {
            var route=Route(out var cards,out _);var cp=route.CreateDepartureSession();var factory=new DungeonCoreFactory(new SeededBattleRandom(462),new UnityLogger(),()=>cards,enemies:DungeonCoreFactory.CreateTrialCardEnemyAI());var manager=factory.Create(new DungeonCoreFactory.Launch{Map=route.CreateInitialMap(0),Player=new PlayerCharacter(100),Deck=cards.CreateStarterDeck(),Checkpoints=cp});manager.OnCardRewardPresented+=_=>manager.SelectCardReward(null);for(int n=0;n<1200&&manager.CurrentBattle==null;n++)manager.TickFrame(17);var b=manager.CurrentBattle;Assert.IsNotNull(b);if(b.CustomScreen.IsOpen){b.CustomScreen.Confirm();b.CustomScreen.Close();b.Resume(BattlePauseReason.CustomScreen);}var rear=b.Enemies.Single(DungeonMixedPriority462.IsRear);var front=b.Enemies.Single(DungeonMixedPriority462.IsFront);(rearFirst?rear:front).TakeDamage(10000,ElementType.None);manager.TickFrame(17);Assert.IsFalse(b.IsGameOver);Assert.IsFalse(manager.Dungeon.IsDungeonCleared);(rearFirst?front:rear).TakeDamage(10000,ElementType.None);
            for(int n=0;n<2000&&manager.CurrentPhase!=GamePhase.DungeonCleared;n++){manager.TickFrame(17);if(manager.IsBattleEndPresentationPending)manager.CompleteBattleEndPresentation();if(manager.Dungeon.PendingCurrencyReward>0)manager.SelectCurrencyReward(true);if(manager.Dungeon.PendingItemReward!=null)manager.SelectItemReward(false);if(manager.CurrentPhase==GamePhase.Dungeon&&!manager.Dungeon.IsInBattle)manager.ResumeAfterBattle();}Assert.AreEqual(GamePhase.DungeonCleared,manager.CurrentPhase);Assert.IsTrue(CheckpointCodec.TryRestore(cp.Store.Read(),cp.Definitions,out var restored,out var error),error);Assert.IsNull(restored.Map.MapCells[3].Enemy);Assert.IsNull(restored.Map.MapCells[4].Enemy);
        }
        [Test] public void 混成462の後衛だけが既存の弓素材を使い前衛と旧ボス表示を変えない()
        {
            var go=new UnityEngine.GameObject("Mixed462Art");try{var image=go.AddComponent<UnityEngine.SpriteRenderer>();var view=go.AddComponent<Olca.Presentation.Battle.EnemyView>();typeof(Olca.Presentation.Battle.EnemyView).GetField("enemyImage",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,image);view.Initialize(new Enemy("boss",DungeonMixedPriority462.RearName,40,ElementType.None,new Vector2Int(4,0)));Assert.IsTrue(view.IsTrialArcher&&view.IsStepArcher&&view.IsBossGauge);view.RenderTrialArcher(true,20,1000);Assert.AreEqual(6*256,image.sprite.rect.x);view.Initialize(new Enemy(DungeonMixedPriority462.FrontId,DungeonMixedPriority462.FrontName,50,ElementType.None,new Vector2Int(3,0)));Assert.IsFalse(view.IsTrialArcher||view.IsBossGauge);view.Initialize(new Enemy("boss","ボス",200,ElementType.None,new Vector2Int(4,0)));Assert.IsFalse(view.IsTrialArcher);Assert.IsTrue(view.IsBossGauge);}finally{UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}

namespace Olca.Tests.Application
{
    public sealed class DungeonMortar473Tests
    {
        private static BattleSystem Battle(out PlayerCharacter p,out Enemy e,int enemyColumn=4,int playerColumn=1)
        {
            p=new PlayerCharacter(100,new Vector2Int(playerColumn,0));e=new Enemy("boss",DungeonReaimCannon473.BossName,60,ElementType.None,new Vector2Int(enemyColumn,0));
            var b=new BattleSystem(p,new System.Collections.Generic.List<Enemy>{e},new Deck(),customGaugeSpeed:0,randomProvider:new SeededBattleRandom(7),enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());b.ConfigureDefaultHitInvincibility(600);return b;
        }
        private static void Frames(BattleSystem b,int count){for(int n=0;n<count;n++)b.TickFrame(17);}
        [Test]
        public void 砲台473は二射を各予告30fで撃ち既存36f無敵を越えた二射後に排熱する()
        {
            var b=Battle(out var p,out var e);b.TickFrame(17);Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out var tile,out var age,out var total));Assert.AreEqual(new Vector2Int(1,0),tile);Assert.AreEqual(30,total);Assert.AreEqual(0,age);
            Frames(b,29);Assert.AreEqual(100,p.CurrentHp);Frames(b,1);Assert.AreEqual(90,p.CurrentHp);Assert.IsEmpty(b.EnemyAttackTiles);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out age,out total));Assert.AreEqual(0,age);Assert.AreEqual(12,total);
            Frames(b,11);Assert.IsEmpty(b.EnemyAttackTiles);Frames(b,1);Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out tile,out age,out total));Assert.AreEqual(0,age);Assert.AreEqual(30,total);Frames(b,29);Assert.AreEqual(90,p.CurrentHp);Frames(b,1);Assert.AreEqual(80,p.CurrentHp);
            Assert.IsEmpty(b.EnemyAttackTiles);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out age,out total));Assert.AreEqual(90,total);Assert.AreEqual(0,age);Frames(b,89);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out age,out _));Assert.AreEqual(89,age);Frames(b,1);Assert.IsFalse(b.TryGetEnemyRecoveryPreview(e,out _,out _));Assert.AreEqual(4,e.GridPosition.X);
        }
        [TestCase(false,90)][TestCase(true,100)]
        public void 砲台473は一射目だけの回避では再照準に当たり二射目も動くと避けられる(bool secondDodge,int hp)
        {
            var b=Battle(out var p,out var e);b.TickFrame(17);p.MoveTo(new Vector2Int(0,0));Frames(b,30);Assert.AreEqual(100,p.CurrentHp);Frames(b,12);CollectionAssert.AreEquivalent(new[]{new Vector2Int(0,0)},b.EnemyAttackTiles);Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out var tile,out _,out _));Assert.AreEqual(new Vector2Int(0,0),tile);
            if(secondDodge)p.MoveTo(new Vector2Int(1,0));Frames(b,30);Assert.AreEqual(hp,p.CurrentHp);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out _,out var total));Assert.AreEqual(90,total);
        }
        [Test]
        public void 砲台473は各射の予告中には追尾せず二射目開始時だけ方向を選び直す()
        {
            var b=Battle(out var p,out var e);b.TickFrame(17);p.MoveTo(new Vector2Int(5,0));Frames(b,29);CollectionAssert.AreEquivalent(new[]{new Vector2Int(1,0)},b.EnemyAttackTiles);Frames(b,13);Assert.AreEqual(100,p.CurrentHp);CollectionAssert.AreEquivalent(new[]{new Vector2Int(5,0)},b.EnemyAttackTiles);
            p.MoveTo(new Vector2Int(2,0));Frames(b,29);CollectionAssert.AreEquivalent(new[]{new Vector2Int(5,0)},b.EnemyAttackTiles);Frames(b,1);Assert.AreEqual(100,p.CurrentHp);Assert.AreEqual(4,e.GridPosition.X);
        }
        [Test]
        public void 砲台473は右側と盤面端でも範囲外を警告せず二度の移動を判定する()
        {
            var b=Battle(out var p,out var e,1,4);b.TickFrame(17);p.MoveTo(new Vector2Int(5,0));Frames(b,42);CollectionAssert.AreEquivalent(new[]{new Vector2Int(5,0)},b.EnemyAttackTiles);p.MoveTo(new Vector2Int(4,0));Frames(b,30);Assert.AreEqual(100,p.CurrentHp);
            var near=Battle(out p,out e,4,3);Frames(near,180);Assert.IsEmpty(near.EnemyAttackTiles);Assert.AreEqual(100,p.CurrentHp);var far=Battle(out p,out e,5,0);Frames(far,180);Assert.IsEmpty(far.EnemyAttackTiles);Assert.AreEqual(100,p.CurrentHp);
        }
        [TestCase(BattlePauseReason.User,0)][TestCase(BattlePauseReason.User,1)][TestCase(BattlePauseReason.User,2)][TestCase(BattlePauseReason.User,3)]
        [TestCase(BattlePauseReason.CustomScreen,0)][TestCase(BattlePauseReason.CustomScreen,1)][TestCase(BattlePauseReason.CustomScreen,2)][TestCase(BattlePauseReason.CustomScreen,3)]
        public void 砲台473は一射目前後と二射目前後を一括停止し読取で時間を進めない(BattlePauseReason reason,int phase)
        {
            var b=Battle(out var p,out var e);b.TickFrame(17);Frames(b,phase==0?5:phase==1?30:phase==2?42:72);bool warning=phase==0||phase==2;int before;
            if(warning){Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out _,out before,out _));}else Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out before,out _));
            int hp=p.CurrentHp;b.Pause(reason);Frames(b,120);
            for(int n=0;n<10;n++){
                int stopped;if(warning)Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out _,out stopped,out _));else Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out stopped,out _));Assert.AreEqual(before,stopped);
            }
            Assert.AreEqual(hp,p.CurrentHp);
        }
        [Test]
        public void 砲台473は死亡で自分の予告だけを消し同じマスの別個体を保持する()
        {
            var p=new PlayerCharacter(100,new Vector2Int(1,0));var e=new Enemy("boss",DungeonReaimCannon473.BossName,60,ElementType.None,new Vector2Int(4,0));var other=new Enemy("boss",DungeonReaimCannon473.BossName,60,ElementType.None,new Vector2Int(5,0));var b=new BattleSystem(p,new System.Collections.Generic.List<Enemy>{e,other},new Deck(),customGaugeSpeed:0,enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());b.TickFrame(17);e.TakeDamage(1000,ElementType.None);Frames(b,1);CollectionAssert.AreEquivalent(new[]{new Vector2Int(1,0)},b.EnemyAttackTiles);other.TakeDamage(1000,ElementType.None);Frames(b,1);Assert.IsEmpty(b.EnemyAttackTiles);Assert.AreEqual(100,p.CurrentHp);
        }
        [Test]
        public void 砲台473は一射後の中断で二射目を残さない()
        {
            var b=Battle(out var p,out var e);b.TickFrame(17);Frames(b,30);Assert.AreEqual(90,p.CurrentHp);e.ApplyStun(10000);Frames(b,100);Assert.IsEmpty(b.EnemyAttackTiles);Assert.AreEqual(90,p.CurrentHp);Assert.IsFalse(b.TryGetEnemyAttackPreview(e,out _,out _,out _));
        }
        [Test]
        public void 砲台473は二射後の隣接で既存通常攻撃による反撃を受ける()
        {
            var b=Battle(out var p,out var e);b.ConfigureBasicAttackTiming(CheckpointBattleFactory.ProductBasicTiming);b.TickFrame(17);p.MoveTo(new Vector2Int(0,0));Frames(b,42);p.MoveTo(new Vector2Int(1,0));Frames(b,30);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out _,out var total));Assert.AreEqual(90,total);p.MoveTo(new Vector2Int(3,0));Assert.IsTrue(b.TryStartPlayerBasicAttack(false));Frames(b,45);Assert.AreEqual(50,e.CurrentHp);Assert.AreEqual(100,p.CurrentHp);
        }
        [Test]
        public void 砲台473は独立routeだけに登録し旧定義を維持して保存復元する()
        {
            var cards=new SimpleCardFactory();var normal=new EnemyPoiseDefinition(30,18,180);var legacy=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(20,30,19),cards.CreateStarterDeck()).Definitions;var old=DungeonCoreFactory.CreateTrialMixed462(legacy,cards,normal).RouteHash;var route=DungeonCoreFactory.CreateTrialMortar473(legacy,cards,normal);Assert.AreEqual(DungeonCoreFactory.TrialMortarRoute473,route.RouteId);var map=route.CreateInitialMap(0);map.ValidateFinalFloorForDeparture();Assert.AreEqual(1,map.MapCells.Count(c=>c.Enemy!=null));Assert.IsTrue(DungeonReaimCannon473.Matches(map.MapCells[3].Enemy));Assert.AreEqual(old,DungeonCoreFactory.CreateTrialMixed462(legacy,cards,normal).RouteHash);
            Assert.IsFalse(DungeonReaimCannon473.Matches(new Enemy("boss","ボス",60,ElementType.None,new Vector2Int(4,0))));Assert.IsFalse(DungeonReaimCannon473.Matches(new Enemy("boss",DungeonReaimCannon473.BossName,61,ElementType.None,new Vector2Int(4,0))));
            var cp=route.CreateDepartureSession();var factory=new DungeonCoreFactory(new SeededBattleRandom(7),new UnityLogger(),()=>cards,enemies:DungeonCoreFactory.CreateTrialCardEnemyAI());factory.CreatePreview(map,new PlayerCharacter(100),cards.CreateStarterDeck(),cp);Assert.IsTrue(CheckpointCodec.TryRestore(cp.Store.Read(),cp.Definitions,out var restored,out var error),error);Assert.IsTrue(DungeonReaimCannon473.Matches(restored.Map.MapCells[3].Enemy));
            var root=new UnityEngine.GameObject("Mortar473Entry");root.SetActive(false);try{var controller=root.AddComponent<Olca.Application.Dungeon.DungeonBattleController>();controller.ConfigureDungeonSelection(new[]{DungeonCoreFactory.CreateTrialMixed462(legacy,cards,normal),route});Assert.IsTrue((bool)typeof(Olca.Application.Dungeon.DungeonBattleController).GetMethod("DungeonUnlocked",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(controller,new object[]{1}));}finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        [Test]
        public void 砲台473の自作姿勢は透過256と足元を保持し固定方向と排熱を読み分ける()
        {
            var root=new UnityEngine.GameObject("Mortar473Art");try{
                var renderer=root.AddComponent<UnityEngine.SpriteRenderer>();var view=root.AddComponent<Olca.Presentation.Battle.EnemyView>();typeof(Olca.Presentation.Battle.EnemyView).GetField("enemyImage",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,renderer);var enemy=new Enemy("boss",DungeonReaimCannon473.BossName,60,ElementType.None,new Vector2Int(4,0));view.Initialize(enemy);Assert.IsTrue(view.IsTrialMortar473);Assert.IsFalse(view.IsTrialArcher);Assert.IsFalse(view.IsTrialFlying455);
                view.RenderTrialMortar473(true,12,-1,0,-1);var body=view.BodyRenderer;var start=body.transform.localPosition;var scale=body.transform.localScale;var pivot=body.sprite.pivot;Assert.AreEqual("original_twin_mortar473_1",body.sprite.name);Assert.IsTrue(body.flipX);Assert.AreEqual(256,body.sprite.texture.width);Assert.AreEqual(256,body.sprite.texture.height);Assert.AreEqual(UnityEngine.FilterMode.Point,body.sprite.texture.filterMode);var resolve=typeof(Olca.Presentation.Battle.EnemyView).GetMethod("MortarSprite473",BindingFlags.Instance|BindingFlags.NonPublic);
                for(int pose=0;pose<4;pose++){
                    var image=(UnityEngine.Sprite)resolve.Invoke(view,new object[]{pose});var pixels=image.texture.GetPixels32();int minY=256;bool transparent=false;
                    for(int y=0;y<256;y++)for(int x=0;x<256;x++){if(pixels[y*256+x].a==0)transparent=true;else{minY=System.Math.Min(minY,y);Assert.GreaterOrEqual(x,60);Assert.Less(y,192);}}
                    Assert.IsTrue(transparent);Assert.AreEqual(24,minY);Assert.AreEqual(0,(minY-image.pivot.y)/image.pixelsPerUnit,0.001);
                }
                var calibrated=(UnityEngine.Bounds)typeof(Olca.Presentation.Battle.EnemyView).GetMethod("GaugeBodyBounds",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual(0,calibrated.min.y,0.001);
                view.RenderTrialMortar473(false,0,0,90,1);Assert.AreEqual("original_twin_mortar473_2",body.sprite.name);Assert.IsTrue(body.flipX,"発射後は固定済みの方向を保つ");view.RenderTrialMortar473(false,0,6,90,1);Assert.AreEqual("original_twin_mortar473_3",body.sprite.name);Assert.AreEqual(pivot,body.sprite.pivot);Assert.AreEqual(start,body.transform.localPosition);Assert.AreEqual(scale,body.transform.localScale);view.RenderTrialMortar473(true,1,-1,0,1);Assert.IsFalse(body.flipX);Assert.AreEqual(60,enemy.CurrentHp);Assert.AreEqual(4,enemy.GridPosition.X);
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}

namespace Olca.Tests.Application
{
    public sealed class DungeonCrossfire477Tests
    {
        private static FloorSequenceDefinitions Route(out SimpleCardFactory cards,out CheckpointDefinitions legacy)
        {cards=new SimpleCardFactory();legacy=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(20,30,19),cards.CreateStarterDeck()).Definitions;return DungeonCoreFactory.CreateTrialCrossfire477(legacy,cards,new EnemyPoiseDefinition(30,18,180));}
        private static BattleSystem Battle(out PlayerCharacter player,out Enemy cannon,out Enemy front)
        {
            player=new PlayerCharacter(100,new Vector2Int(1,0));cannon=new Enemy("boss",DungeonReaimCannon473.BossName,60,ElementType.None,new Vector2Int(4,0),poiseDefinition:new EnemyPoiseDefinition(30,18,180));front=new Enemy(DungeonMixedPriority462.FrontId,DungeonMixedPriority462.FrontName,50,ElementType.None,new Vector2Int(3,0),poiseDefinition:new EnemyPoiseDefinition(30,18,180));
            var b=new BattleSystem(player,new System.Collections.Generic.List<Enemy>{cannon,front},new Deck(),customGaugeSpeed:0,cardDatabase:new SimpleCardFactory(),enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());b.ConfigureDefaultHitInvincibility(600);return b;
        }
        private static void Frames(BattleSystem b,int n){for(int i=0;i<n;i++)b.TickFrame(17);}
        private static void Move(BattleSystem b,int direction,int frames){Assert.IsTrue(b.PlayerMovement.TryStartNormalMove(new Vector2Int(direction,0),b.Enemies.ToList()));Frames(b,frames);}
        [Test] public void 混成477は独立任意IDで単体砲台と旧混成の定義を変えず通常接触と保存を使う()
        {
            var route=Route(out var cards,out var legacy);var normal=new EnemyPoiseDefinition(30,18,180);string solo=DungeonCoreFactory.CreateTrialMortar473(legacy,cards,normal).RouteHash,old=DungeonCoreFactory.CreateTrialMixed462(legacy,cards,normal).RouteHash;var map=route.CreateInitialMap(0);map.ValidateFinalFloorForDeparture();Assert.AreEqual(DungeonCoreFactory.TrialCrossfireRoute477,route.RouteId);Assert.AreEqual(2,map.MapCells.Count(c=>c.Enemy!=null));Assert.IsTrue(DungeonReaimCannon473.Matches(map.MapCells[3].Enemy));Assert.IsTrue(DungeonMixedPriority462.IsFront(map.MapCells[4].Enemy));Assert.AreEqual(solo,DungeonCoreFactory.CreateTrialMortar473(legacy,cards,normal).RouteHash);Assert.AreEqual(old,DungeonCoreFactory.CreateTrialMixed462(legacy,cards,normal).RouteHash);
            var cp=route.CreateDepartureSession();var core=new DungeonCoreFactory(new SeededBattleRandom(477),new UnityLogger(),()=>cards,enemies:DungeonCoreFactory.CreateTrialCardEnemyAI()).Create(new DungeonCoreFactory.Launch{Map=map,Player=new PlayerCharacter(100),Deck=cards.CreateStarterDeck(),Checkpoints=cp});Assert.IsTrue(CheckpointCodec.TryRestore(cp.Store.Read(),cp.Definitions,out var restored,out var error),error);Assert.IsTrue(DungeonReaimCannon473.Matches(restored.Map.MapCells[3].Enemy));
            for(int n=0;n<1200&&core.CurrentBattle==null;n++)core.TickFrame(17);Assert.IsNotNull(core.CurrentBattle);Assert.AreEqual(2,core.CurrentBattle.Enemies.Count);Assert.AreEqual(1,core.CurrentBattle.Player.GridPosition.X);Assert.AreEqual(3,core.CurrentBattle.Enemies.Single(DungeonMixedPriority462.IsFront).GridPosition.X);Assert.AreEqual(4,core.CurrentBattle.Enemies.Single(DungeonReaimCannon473.Matches).GridPosition.X);
            var go=new UnityEngine.GameObject("Crossfire477Entry");go.SetActive(false);try{var controller=go.AddComponent<Olca.Application.Dungeon.DungeonBattleController>();controller.ConfigureDungeonSelection(new[]{DungeonCoreFactory.CreateTrialMortar473(legacy,cards,normal),route});Assert.IsTrue((bool)controller.GetType().GetMethod("DungeonUnlocked",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(controller,new object[]{1}));}finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [TestCase(false,60)][TestCase(true,100)]
        public void 混成477は前衛を誘って一射後に位置を選び直し二体存命のままソードを返せる(bool dodge,int hp)
        {
            var b=Battle(out var p,out var cannon,out var front);b.TickFrame(17);Assert.IsTrue(b.TryGetEnemyAttackPreview(cannon,out var first,out _,out _));Assert.AreEqual(new Vector2Int(1,0),first);
            Move(b,1,9);Assert.AreEqual(2,p.GridPosition.X);Assert.IsTrue(b.TryGetEnemyAttackPreview(front,out var melee,out _,out var length));Assert.AreEqual(24,length);Assert.AreEqual(new Vector2Int(2,0),melee);CollectionAssert.AreEquivalent(new[]{first,melee},b.EnemyAttackTiles);
            // 前衛の予告は2、一射目は1。0へ抜ける時間があり、二射目はそこで再照準する。
            if(dodge){Move(b,-1,9);Move(b,-1,12);}else Frames(b,21);
            Frames(b,12);Assert.IsTrue(b.TryGetEnemyAttackPreview(cannon,out var second,out _,out _));Assert.AreEqual(new Vector2Int(dodge?0:2,0),second);Assert.AreNotEqual(first,second);
            if(dodge)Move(b,1,30);else Frames(b,30);Assert.AreEqual(hp,p.CurrentHp);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(cannon,out _,out var rest));Assert.AreEqual(90,rest);Assert.AreEqual(50,front.CurrentHp);Assert.AreEqual(60,cannon.CurrentHp);
            if(dodge){Move(b,1,9);b.CardUsage.EnqueueCards(new System.Collections.Generic.List<Card>{new SimpleCardFactory().CreateById(SimpleCardFactory.Sword)});Assert.IsTrue(b.UseCurrentCard());Frames(b,2);Assert.AreEqual(20,front.CurrentHp);Assert.AreEqual(60,cannon.CurrentHp);Assert.IsFalse(front.IsDead||cannon.IsDead);Assert.AreEqual(100,p.CurrentHp);}
        }
        [TestCase(BattlePauseReason.User)][TestCase(BattlePauseReason.CustomScreen)]
        public void 混成477は違う二つの予告と両時計を完全停止する(BattlePauseReason reason)
        {
            var b=Battle(out var p,out var cannon,out var front);b.TickFrame(17);Move(b,1,9);Assert.IsTrue(b.TryGetEnemyAttackPreview(cannon,out var target,out var age,out _));Assert.IsTrue(b.TryGetEnemyAttackPreview(front,out var near,out var nearAge,out _));var frame=b.LogicalFrame;b.Pause(reason);Frames(b,120);Assert.AreEqual(frame,b.LogicalFrame);Assert.IsTrue(b.TryGetEnemyAttackPreview(cannon,out var same,out var elapsed,out _));Assert.AreEqual(target,same);Assert.AreEqual(age,elapsed);Assert.IsTrue(b.TryGetEnemyAttackPreview(front,out same,out elapsed,out _));Assert.AreEqual(near,same);Assert.AreEqual(nearAge,elapsed);Assert.AreEqual(100,p.CurrentHp);
        }
        [TestCase(true)][TestCase(false)]
        public void 混成477は一体を倒しても他方の予告を消さず二体撃破後だけ終了する(bool cannonFirst)
        {
            var b=Battle(out var p,out var cannon,out var front);b.TickFrame(17);Move(b,1,9);var survivor=cannonFirst?front:cannon;Assert.IsTrue(b.TryGetEnemyAttackPreview(survivor,out var target,out _,out _));(cannonFirst?cannon:front).TakeDamage(1000,ElementType.None);Frames(b,1);Assert.IsFalse(b.IsGameOver);Assert.Contains(target,b.EnemyAttackTiles.ToList());survivor.TakeDamage(1000,ElementType.None);Frames(b,1);Assert.AreEqual(BattleState.Victory,b.State);Assert.IsEmpty(b.EnemyAttackTiles);
        }
    }
}

namespace Olca.Tests.Application
{
    public sealed class DungeonGuard488Tests
    {
        private static BattleSystem Battle(out PlayerCharacter p,out Enemy e,int column=3)
        {
            p=new PlayerCharacter(100,new Vector2Int(1,0));e=new Enemy("boss",DungeonGuard488.BossName,60,ElementType.None,new Vector2Int(column,0));return new BattleSystem(p,new System.Collections.Generic.List<Enemy>{e},new Deck(),customGaugeSpeed:0,enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());
        }
        private static void Frames(BattleSystem b,int n){for(int i=0;i<n;i++)b.TickFrame(17);}
        [Test]
        public void 盾488は一歩接近して防御90f後に盾を下ろし固定一マスへ30f後に攻撃する()
        {
            var b=Battle(out var p,out var e);Frames(b,1);Assert.AreEqual(2,e.GridPosition.X);Frames(b,1);Assert.IsTrue(e.Guard.IsActive);e.TakeDamage(10,ElementType.None);Assert.AreEqual(60,e.CurrentHp);
            Frames(b,89);Assert.IsTrue(e.Guard.IsActive);Assert.IsEmpty(b.EnemyAttackTiles);Frames(b,1);Assert.IsFalse(e.Guard.IsActive);Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out var tile,out var age,out var total));Assert.AreEqual(new Vector2Int(1,0),tile);Assert.AreEqual(0,age);Assert.AreEqual(30,total);
            Frames(b,29);Assert.AreEqual(100,p.CurrentHp);Frames(b,1);Assert.AreEqual(90,p.CurrentHp);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out age,out total));Assert.AreEqual(0,age);Assert.AreEqual(60,total);Assert.IsFalse(e.Guard.IsActive);
        }
        [Test]
        public void 盾488は予告を外して詰め直すとガードを張り直す前に通常攻撃が通る()
        {
            var b=Battle(out var p,out var e);b.ConfigureBasicAttackTiming(CheckpointBattleFactory.ProductBasicTiming);Frames(b,92);p.MoveTo(new Vector2Int(0,0));Frames(b,30);Assert.AreEqual(100,p.CurrentHp);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out _,out _));p.MoveTo(new Vector2Int(1,0));Assert.IsTrue(b.TryStartPlayerBasicAttack(false));Frames(b,30);Assert.AreEqual(50,e.CurrentHp);Assert.AreEqual(100,p.CurrentHp);
        }
        [TestCase(BattlePauseReason.CustomScreen,2)][TestCase(BattlePauseReason.User,92)][TestCase(BattlePauseReason.CustomScreen,122)]
        public void 盾488は防御と予告と後隙で停止中のフレームを消費しない(BattlePauseReason reason,int phase)
        {
            var b=Battle(out var p,out var e);Frames(b,phase);bool guard=e.Guard.IsActive;bool warning=b.TryGetEnemyAttackPreview(e,out var tile,out var age,out var total);bool recovery=b.TryGetEnemyRecoveryPreview(e,out var elapsed,out var length);int hp=p.CurrentHp;b.Pause(reason);Frames(b,180);Assert.AreEqual(guard,e.Guard.IsActive);Assert.AreEqual(hp,p.CurrentHp);Assert.AreEqual(warning,b.TryGetEnemyAttackPreview(e,out var t,out var a,out var n));Assert.AreEqual(recovery,b.TryGetEnemyRecoveryPreview(e,out var x,out var y));if(warning){Assert.AreEqual(tile,t);Assert.AreEqual(age,a);Assert.AreEqual(total,n);}if(recovery){Assert.AreEqual(elapsed,x);Assert.AreEqual(length,y);}
        }
        [Test]
        public void 盾488は中断と死亡でガードと自身予告を解放する()
        {
            var b=Battle(out var p,out var e);Frames(b,2);Assert.IsTrue(e.Guard.IsActive);e.ApplyStun(10000);Frames(b,1);Assert.IsFalse(e.Guard.IsActive);Assert.IsEmpty(b.EnemyAttackTiles);
            p=new PlayerCharacter(100,new Vector2Int(1,0));e=new Enemy("boss",DungeonGuard488.BossName,60,ElementType.None,new Vector2Int(3,0));var survivor=new Enemy("guard488-other","other",60,ElementType.None,new Vector2Int(5,0));b=new BattleSystem(p,new System.Collections.Generic.List<Enemy>{e,survivor},new Deck(),customGaugeSpeed:0,enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());Frames(b,92);var other=new object();typeof(BattleSystem).GetMethod("SetEnemyAttackTelegraph",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(b,new object[]{other,new[]{new Vector2Int(1,0)}});e.TakeDamage(1000,ElementType.None);Frames(b,1);Assert.IsFalse(e.Guard.IsActive);CollectionAssert.AreEquivalent(new[]{new Vector2Int(1,0)},b.EnemyAttackTiles);
        }
        [Test]
        public void 盾488は独立routeであり旧砲台と弓の定義を置換しない()
        {
            var cards=new SimpleCardFactory();var normal=new EnemyPoiseDefinition(10,30,120);var legacy=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(20,30,19),cards.CreateStarterDeck()).Definitions;var old=DungeonCoreFactory.CreateTrialMortar473(legacy,cards,normal).RouteHash;var route=DungeonCoreFactory.CreateTrialGuard488(legacy,cards,normal);var map=route.CreateInitialMap(0);map.ValidateFinalFloorForDeparture();Assert.AreEqual(1,map.MapCells.Count(c=>c.Enemy!=null));Assert.IsTrue(DungeonGuard488.Matches(map.MapCells[3].Enemy));Assert.AreEqual(old,DungeonCoreFactory.CreateTrialMortar473(legacy,cards,normal).RouteHash);Assert.IsFalse(DungeonGuard488.Matches(new Enemy("boss",DungeonReaimCannon473.BossName,60,ElementType.None,new Vector2Int(3,0))));var cp=route.CreateDepartureSession();var factory=new DungeonCoreFactory(new SeededBattleRandom(7),new UnityLogger(),()=>cards,enemies:DungeonCoreFactory.CreateTrialCardEnemyAI());factory.CreatePreview(map,new PlayerCharacter(100),cards.CreateStarterDeck(),cp);Assert.IsTrue(CheckpointCodec.TryRestore(cp.Store.Read(),cp.Definitions,out var restored,out var error),error);Assert.IsTrue(DungeonGuard488.Matches(restored.Map.MapCells[3].Enemy));Assert.IsFalse(restored.Map.MapCells[3].Enemy.Guard.IsActive);
        }
    }
}

namespace Olca.Tests.Application { public sealed class DungeonGuard488BoundaryTests {
    [Test] public void 盾488は防御中に離れても隣接一マスだけを予告する(){var p=new PlayerCharacter(100,new Vector2Int(1,0));var e=new Enemy("boss",DungeonGuard488.BossName,60,ElementType.None,new Vector2Int(3,0));var b=new BattleSystem(p,new System.Collections.Generic.List<Enemy>{e},new Deck(),customGaugeSpeed:0,enemyAIProvider:DungeonCoreFactory.CreateTrialCardEnemyAI());b.TickFrame(17);b.TickFrame(17);p.MoveTo(new Vector2Int(5,0));for(int i=0;i<90;i++)b.TickFrame(17);Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out var tile,out _,out _));Assert.AreEqual(new Vector2Int(3,0),tile);for(int i=0;i<30;i++)b.TickFrame(17);Assert.AreEqual(100,p.CurrentHp);}
    [Test] public void 盾488の任意出撃は前の編成のクリアを要求しない(){var cards=new SimpleCardFactory();var normal=new EnemyPoiseDefinition(30,18,180);var legacy=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(20,30,19),cards.CreateStarterDeck()).Definitions;var go=new UnityEngine.GameObject("Guard488Entry");go.SetActive(false);try{var controller=go.AddComponent<Olca.Application.Dungeon.DungeonBattleController>();controller.ConfigureDungeonSelection(new[]{DungeonCoreFactory.CreateTrialMortar473(legacy,cards,normal),DungeonCoreFactory.CreateTrialGuard488(legacy,cards,normal)});Assert.IsTrue((bool)typeof(Olca.Application.Dungeon.DungeonBattleController).GetMethod("DungeonUnlocked",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(controller,new object[]{1}));}finally{UnityEngine.Object.DestroyImmediate(go);}}
} }

namespace Olca.Tests.Application { public sealed class DungeonGuard488ArtTests {
 [Test] public void 盾488は透過256と足元校正を保ち防御と振りかぶりと回復姿勢を分ける(){var go=new UnityEngine.GameObject("Guard488Art");try{var renderer=go.AddComponent<UnityEngine.SpriteRenderer>();var view=go.AddComponent<Olca.Presentation.Battle.EnemyView>();typeof(Olca.Presentation.Battle.EnemyView).GetField("enemyImage",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,renderer);var enemy=new Enemy("boss",DungeonGuard488.BossName,60,ElementType.None,new Vector2Int(2,0));view.Initialize(enemy);Assert.IsTrue(view.IsTrialGuard488);enemy.Guard.Set(true,true);view.RenderTrialGuard488(false,-1,-1);var body=view.BodyRenderer;Assert.AreEqual("original_guard488_0",body.sprite.name);var pivot=body.sprite.pivot;var position=body.transform.localPosition;var resolve=typeof(Olca.Presentation.Battle.EnemyView).GetMethod("GuardSprite488",BindingFlags.Instance|BindingFlags.NonPublic);
 for(int i=0;i<4;i++){var sprite=(UnityEngine.Sprite)resolve.Invoke(view,new object[]{i});Assert.AreEqual(256,sprite.texture.width);Assert.AreEqual(256,sprite.texture.height);Assert.AreEqual(UnityEngine.FilterMode.Point,sprite.texture.filterMode);var pixels=sprite.texture.GetPixels32();Assert.AreEqual(0,pixels[0].a);int minY=256;for(int y=0;y<256;y++)for(int x=0;x<256;x++)if(pixels[y*256+x].a>0)minY=Math.Min(minY,y);Assert.AreEqual(24,minY);Assert.AreEqual(0,(minY-sprite.pivot.y)/sprite.pixelsPerUnit,.001);}
 enemy.Guard.Clear();view.RenderTrialGuard488(true,-1,-1);Assert.AreEqual("original_guard488_1",body.sprite.name);view.RenderTrialGuard488(false,0,1);Assert.AreEqual("original_guard488_2",body.sprite.name);Assert.IsTrue(body.flipX);view.RenderTrialGuard488(false,10,1);Assert.AreEqual("original_guard488_3",body.sprite.name);Assert.IsTrue(body.flipX);Assert.AreEqual(pivot,body.sprite.pivot);Assert.AreEqual(position,body.transform.localPosition);var bounds=(UnityEngine.Bounds)typeof(Olca.Presentation.Battle.EnemyView).GetMethod("GaugeBodyBounds",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual(0,bounds.min.y,.001);
 }finally{UnityEngine.Object.DestroyImmediate(go);}}
} }

namespace Olca.Tests.Application
{
    public sealed class DungeonSlime503Tests
    {
        private static void Frames(BattleSystem b,int count){for(int i=0;i<count;i++)b.TickFrame(17);}
        private static BattleSystem Start(out PlayerCharacter p,out Enemy e,bool hole=false)
        {
            p=new PlayerCharacter(100,new Vector2Int(1,0));p.TerrainState.IsFloating=hole;e=new Enemy("boss",DungeonSlimePulse503.BossName,60,ElementType.None,new Vector2Int(4,0));
            var b=new BattleSystem(p,new System.Collections.Generic.List<Enemy>{e},new Deck(),customGaugeSpeed:0,randomProvider:new SeededBattleRandom(7),enemyAIProvider:DungeonOptionalEnemyDefinitions.CreateEnemyAI(),initialPermanentHoles:hole?new[]{new Vector2Int(2,0)}:null);
            for(int i=0;i<10&&!b.TryGetEnemyAttackPreview(e,out _,out _,out _);i++)b.TickFrame(17);
            Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out _,out var age,out _));Assert.AreEqual(0,age);return b;
        }
        [TestCase(0,100)][TestCase(1,90)][TestCase(2,90)][TestCase(4,90)][TestCase(5,90)]
        public void 地面503は自分中心の複数マスを固定し範囲内の横移動では避けられない(int destination,int hp)
        {
            var b=Start(out var p,out var e);Assert.AreEqual(3,e.GridPosition.X);CollectionAssert.AreEquivalent(Enumerable.Range(1,5).Select(x=>new Vector2Int(x,0)),b.EnemyAttackTiles);
            p.MoveTo(new Vector2Int(destination,0));Frames(b,59);Assert.AreEqual(100,p.CurrentHp);CollectionAssert.AreEquivalent(Enumerable.Range(1,5).Select(x=>new Vector2Int(x,0)),b.EnemyAttackTiles);
            Frames(b,1);Assert.AreEqual(hp,p.CurrentHp);Assert.AreEqual(3,e.GridPosition.X);Assert.IsEmpty(b.EnemyAttackTiles);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out var age,out var total));Assert.AreEqual(0,age);Assert.AreEqual(90,total);
            Frames(b,89);Assert.AreEqual(hp,p.CurrentHp);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out age,out _));Assert.AreEqual(89,age);Frames(b,1);Assert.IsFalse(b.TryGetEnemyRecoveryPreview(e,out _,out _));
        }
        [TestCase(BattlePauseReason.User)][TestCase(BattlePauseReason.CustomScreen)]
        public void 地面503の予告と着地後は停止し読取で進まない(BattlePauseReason reason)
        {
            var b=Start(out var p,out var e);Frames(b,17);Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out var tile,out var age,out _));b.Pause(reason);Frames(b,120);Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out var same,out var frozen,out _));Assert.AreEqual(tile,same);Assert.AreEqual(age,frozen);Assert.AreEqual(100,p.CurrentHp);b.Resume(reason);p.MoveTo(new Vector2Int(0,0));Frames(b,60-age);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out age,out _));b.Pause(reason);Frames(b,120);Assert.IsTrue(b.TryGetEnemyRecoveryPreview(e,out frozen,out _));Assert.AreEqual(age,frozen);
        }
        [Test]
        public void 地面503は退避後に既存ソードで反撃し初期60を30に減らす()
        {
            var b=Start(out var p,out var e);p.MoveTo(new Vector2Int(0,0));Frames(b,60);p.MoveTo(new Vector2Int(2,0));var sword=new SimpleCardFactory().CreateById(SimpleCardFactory.Sword);b.CardUsage.EnqueueCards(new System.Collections.Generic.List<Card>{sword});Assert.IsTrue(b.UseCurrentCard());Frames(b,45);Assert.AreEqual(30,e.CurrentHp);Assert.AreEqual(100,p.CurrentHp);
        }
        [Test]
        public void 地面503の中断死亡は他所有者の同じ予告を消さず一度も発動しない()
        {
            var b=Start(out var p,out var e);var tile=new Vector2Int(1,0);var other=new object();typeof(BattleSystem).GetMethod("SetEnemyAttackTelegraph",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(b,new object[]{other,new[]{tile}});e.ApplyStun(10000);Frames(b,70);CollectionAssert.AreEquivalent(new[]{tile},b.EnemyAttackTiles);Assert.AreEqual(100,p.CurrentHp);typeof(BattleSystem).GetMethod("ClearEnemyAttackTelegraph",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(b,new object[]{other});Assert.IsEmpty(b.EnemyAttackTiles);e.TakeDamage(1000,ElementType.None);Frames(b,1);Assert.AreEqual(100,p.CurrentHp);
        }
        [Test]
        public void 地面503は穴のマスを予告せず既存浮遊で穴上にいる相手へ地面攻撃しない()
        {
            var b=Start(out var p,out var e,true);Assert.IsTrue(b.Field.IsHole(new Vector2Int(2,0)));Assert.IsFalse(b.EnemyAttackTiles.Contains(new Vector2Int(2,0)));p.MoveTo(new Vector2Int(2,0));Frames(b,60);Assert.AreEqual(100,p.CurrentHp);Assert.IsEmpty(b.EnemyAttackTiles);
        }
        [Test]
        public void 地面503は次の周期でも端の退避場所へ追い詰めず同じ固定範囲を使う()
        {
            var b=Start(out var p,out var e);p.MoveTo(new Vector2Int(0,0));Frames(b,250);Assert.AreEqual(100,p.CurrentHp);Assert.AreEqual(3,e.GridPosition.X);Assert.IsTrue(b.TryGetEnemyAttackPreview(e,out var tile,out _,out _));Assert.AreEqual(new Vector2Int(3,0),tile);CollectionAssert.AreEquivalent(Enumerable.Range(1,5).Select(x=>new Vector2Int(x,0)),b.EnemyAttackTiles);
        }
        [Test]
        public void 地面503の共通スライム絵と足元は維持し名札だけ小跳躍より上へ置く()
        {
            var root=new UnityEngine.GameObject("Pulse503View");var tex=new UnityEngine.Texture2D(256,256);var sprite=UnityEngine.Sprite.Create(tex,new UnityEngine.Rect(0,0,256,256),UnityEngine.Vector2.one*.5f,100);
            try{var body=root.AddComponent<UnityEngine.SpriteRenderer>();var view=root.AddComponent<Olca.Presentation.Battle.EnemyView>();var name=new UnityEngine.GameObject("Name",typeof(UnityEngine.TextMesh));name.transform.SetParent(root.transform,false);var text=name.GetComponent<UnityEngine.TextMesh>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                typeof(Olca.Presentation.Battle.EnemyView).GetField("enemyImage",flags).SetValue(view,body);typeof(Olca.Presentation.Battle.EnemyView).GetField("enemyNameText",flags).SetValue(view,text);typeof(Olca.Presentation.Battle.EnemyView).GetField("gruntSprite",flags).SetValue(view,sprite);typeof(Olca.Presentation.Battle.EnemyView).GetField("bossSprite",flags).SetValue(view,sprite);
                view.Initialize(new Enemy("boss",DungeonSlimePulse503.BossName,60,ElementType.None,new Vector2Int(4,0)));Assert.AreSame(sprite,body.sprite);Assert.IsTrue(view.IsTrialSlime503);var position=body.transform.position;var scale=body.transform.localScale;float raised=text.transform.position.y;
                view.Initialize(new Enemy("boss","ボス",60,ElementType.None,new Vector2Int(4,0)));Assert.IsFalse(view.IsTrialSlime503);Assert.AreEqual(position,body.transform.position);Assert.AreEqual(scale,body.transform.localScale);Assert.AreSame(sprite,body.sprite);Assert.AreEqual(.8f,raised-text.transform.position.y,.0001f);
            }finally{UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(sprite);UnityEngine.Object.DestroyImmediate(tex);}
        }
        [Test]
        public void 地面503の独立出撃は通常保存復元と共有登録を使い旧ルートを保持する()
        {
            var cards=new SimpleCardFactory();var normal=new EnemyPoiseDefinition(30,18,180);var legacy=DungeonCheckpointSession.CreateDefault(DungeonConfig.CreateTestDungeon(20,30,19),cards.CreateStarterDeck()).Definitions;
            var old=DungeonCoreFactory.CreateTrialGuard488(legacy,cards,normal).RouteHash;var route=DungeonCoreFactory.CreateTrialSlimePulse503(legacy,cards,normal);Assert.AreEqual(DungeonCoreFactory.TrialSlimePulseRoute503,route.RouteId);var map=route.CreateInitialMap(0);map.ValidateFinalFloorForDeparture();Assert.AreEqual(1,map.MapCells.Count(c=>c.Enemy!=null));Assert.IsTrue(DungeonSlimePulse503.Matches(map.MapCells[3].Enemy));Assert.AreEqual(old,DungeonCoreFactory.CreateTrialGuard488(legacy,cards,normal).RouteHash);
            Assert.IsFalse(DungeonSlimePulse503.Matches(new Enemy("boss","ボス",60,ElementType.None,new Vector2Int(4,0))));Assert.IsFalse(DungeonSlimePulse503.Matches(new Enemy("boss",DungeonSlimePulse503.BossName,61,ElementType.None,new Vector2Int(4,0))));
            var cp=route.CreateDepartureSession();var factory=new DungeonCoreFactory(new SeededBattleRandom(7),new UnityLogger(),()=>cards,enemies:DungeonOptionalEnemyDefinitions.CreateEnemyAI());factory.CreatePreview(map,new PlayerCharacter(100),cards.CreateStarterDeck(),cp);Assert.IsTrue(CheckpointCodec.TryRestore(cp.Store.Read(),cp.Definitions,out var restored,out var error),error);Assert.IsTrue(DungeonSlimePulse503.Matches(restored.Map.MapCells[3].Enemy));
            var root=new UnityEngine.GameObject("Pulse503Entry");root.SetActive(false);try{var controller=root.AddComponent<Olca.Application.Dungeon.DungeonBattleController>();controller.ConfigureDungeonSelection(new[]{DungeonCoreFactory.CreateTrialGuard488(legacy,cards,normal),route});Assert.IsTrue((bool)typeof(Olca.Application.Dungeon.DungeonBattleController).GetMethod("DungeonUnlocked",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(controller,new object[]{1}));}finally{UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}
