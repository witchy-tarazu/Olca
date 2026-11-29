using Olca.Application.Management;using System;using System.IO;using System.Linq;using System.Reflection;using Olca.Core.Domain;using Olca.Core.Logic.Battle;using Olca.Core.Logic.Dungeon;using Olca.Application.Battle;using Olca.Application.Dungeon;using Olca.Unity;using UnityEditor.SceneManagement;
public static class ExportProductBattle {
 // Mainはこの作業の専用コピーを使う再現入口。別保存ではExportの引数を明示して呼ぶ。
 public static string Main()=>Export("Assets/Scenes/DungeonScene.unity","/workspace/work/Olca-portable-product-proof-20261022/checkpoint-copy.json","/workspace/work/Olca-portable-product-proof-20261022",123);
 public static string Export(string scenePath,string source,string root,uint seed){
  var guard=new ValidationStorageGuard(root,Path.Combine(UnityEngine.Application.persistentDataPath,"Olca"));var io=new CheckpointFileIo(guard);string input=root+"/checkpoint-copy.json",output=root+"/product-battle.json";io.RequireWritable(input,output);Directory.CreateDirectory(root);
  var bytes=File.ReadAllBytes(source);if(File.Exists(input)){if(!File.ReadAllBytes(input).SequenceEqual(bytes))throw new Exception("source copy mismatch");}else io.WriteAndFlush(input,bytes);
  var scene=EditorSceneManager.OpenPreviewScene(scenePath);
  try {var controller=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<DungeonBattleController>(true)).Single();controller.enabled=false;
   controller.ConfigureCheckpointDirectory(root+"/never-start/checkpoint");controller.ConfigureProgressDirectory(root+"/never-start/progress");controller.ConfigureGameplaySettingsDirectory(root+"/never-start/settings");
   var type=controller.GetType();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
   object Call(string name,params object[] args)=>type.GetMethod(name,flags).Invoke(controller,args);
   var factory=(SimpleCardFactory)Call("CreateCardFactory");var map=(DungeonConfig)Call("CreateDefaultDungeon",false);var defs=(CheckpointDefinitions)Call("CreateSingleDefinitions",map,factory.CreateStarterDeck());
   var rules=CaptureRules(controller);
   var package=CaptureProductCheckpoint(controller,defs,factory,File.ReadAllBytes(input),rules,seed);
   package.Processing=PortableProcessingCatalog.Capture("product/processing","v1",factory.FusionCards.Concat(package.Cards.Select(c=>c.Restore())),factory,new SimpleFusionRecipeProvider(factory).FusionDefinitions,factory.GetTuningDefinition);
   package.Restore(out _);var packed=PortableCheckpointJson.Serialize(package);
   // 実際のBCLシリアライズ復元後にも全定義・保存を再検証する。
   var reread=PortableCheckpointJson.Deserialize<PortableBattlePackage>(packed);var restored=reread.Restore(out _);
   if(File.Exists(output)){if(!File.ReadAllBytes(output).SequenceEqual(packed))throw new Exception("existing export differs");}else io.WriteAndFlush(output,packed);
   return "product scene="+scenePath+"; map="+package.MapHash+"; cards="+package.Cards.Length+"; boundary="+restored.Snapshot.Boundary+"; firstHand="+restored.FirstHand.Count+"; source SHA256="+PortableCheckpointJson.Hash(bytes)+"; replay seed="+reread.ReplaySeed+"; saved RNG="+(restored.Snapshot.Battle.Random!=null);
  }finally{EditorSceneManager.ClosePreviewScene(scene);}
 }
 // 実保存のrouteを正規の出撃定義で照合する。未知routeや指紋違いを既定単階へ読み替えない。
 public static PortableBattlePackage CaptureProductCheckpoint(DungeonBattleController controller,CheckpointDefinitions single,SimpleCardFactory cards,byte[] checkpoint,PortableBattleRules rules,uint seed){
  var floor=PortableCheckpointJson.DecodeFloor(checkpoint);
  if(floor.RouteId==null)return PortableBattlePackage.Capture(single,checkpoint,rules,seed);
  int Value(string name)=>(int)controller.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(controller);
  var normal=new EnemyPoiseDefinition(Value("normalEnemyPoise"),Value("battleStaggerFrames"),Value("enemyPoiseRecoveryFrames"));
  var boss=new EnemyPoiseDefinition(Value("bossEnemyPoise"),Value("battleStaggerFrames"),Value("enemyPoiseRecoveryFrames"));
  var names=new[]{"CreateTrialRoute","CreateTrialCardRoute","CreateTrialRewardRoute","CreateTrialShopRoute","CreateTrialStatusRoute","CreateTrialFloatRoute","CreateTrialCarryStatusRoute","CreateTrialArcherRoute","CreateTrialStepArcherRoute","CreateTrialPairRoute447","CreateTrialFlying455","CreateTrialSequence456","CreateTrialMixed462","CreateTrialMortar473","CreateTrialCrossfire477","CreateTrialGuard488","CreateTrialSlimePulse503"};
  var runtime=(CheckpointDefinitions)controller.GetType().GetMethod("CreateSingleDefinitions",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(controller,new object[]{single.CreateInitialMap(),controller.GetType().GetMethod("CreateInitialDeck",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(controller,null)});
  var expanded=(CheckpointDefinitions)controller.GetType().GetMethod("CreateSingleDefinitions",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(controller,new object[]{single.CreateInitialMap(),controller.GetType().GetMethod("CreateInitialDeck",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(controller,null)});
  var registered=new System.Collections.Generic.HashSet<string>(expanded.CollectionDefinitions.Select(CollectionDisplay.DefinitionHash));
  foreach(var card in cards.CollectionCards.Where(c=>TrialInitialCardDefinitions.IsId(c.Id))){var hash=CollectionDisplay.DefinitionHash(card);if(registered.Add(hash))expanded.RegisterCard("product/catalog/v1/"+hash,card);}
  var catalogs=new[]{single,runtime,expanded,(CheckpointDefinitions)controller.GetType().GetMethod("CreateSingleDefinitions",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(controller,new object[]{single.CreateInitialMap(),new Deck(cards.CreateTrialInitialLoadout().Dungeon.ToList())})};
  foreach(var catalog in catalogs)foreach(var name in names){
   var method=typeof(DungeonCoreFactory).GetMethod(name,BindingFlags.Public|BindingFlags.Static);
   var args=method.GetParameters().Length==4?new object[]{catalog,cards,normal,boss}:new object[]{catalog,cards,normal};
   var route=(FloorSequenceDefinitions)method.Invoke(null,args);
   if(route.RouteId==floor.RouteId&&route.Revision==floor.Revision&&route.RouteHash==floor.RouteHash)return PortableBattlePackage.Capture(route,checkpoint,rules,seed);
  }
  throw new InvalidDataException("この製品出撃の定義がありません: "+floor.RouteId);
 }
 public static PortableBattleRules CaptureRules(DungeonBattleController controller){
  int Value(string name)=>(int)controller.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(controller);
  var t=CheckpointBattleFactory.ProductBasicTiming;
  var rules=new PortableBattleRules{ChargeMultiplierVersion=1,ChargeMultiplier=Value("basicAttackChargeMultiplier"),ExplorationNormalSpeedMilliPerSecond=Value("explorationNormalSpeedMilliPerSecond"),ChargeFrames=Value("basicAttackChargeFrames"),IntervalFrames=Value("basicAttackIntervalFrames"),HitInvincibilityMs=Value("commonHitInvincibilityMs"),StartupFrames=t.StartupFrames,RecoveryFrames=t.RecoveryFrames,CancelAfterFrames=t.CancelAfterFrames,GaugeSpeed=CheckpointBattleFactory.DefaultGaugeSpeed};rules.Validate();return rules;
 }
}
