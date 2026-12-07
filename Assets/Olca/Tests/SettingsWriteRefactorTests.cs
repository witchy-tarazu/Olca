using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using Olca.Unity;
using Olca.Core.Domain;
using Olca.Core.Logic.Integration;
using Olca.Application.Management;
using Olca.Core.Logic.Battle;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using System.Reflection;

namespace Olca.Tests
{
    public class SettingsWriteRefactorTests
    {
        [TestCase(false)] [TestCase(true)]
        public void 外界643の調べると固有攻撃はPad実イベント捕捉で対称交換する(bool reverse)
        {
            var prior=Gamepad.current;var keyboard=InputSystem.AddDevice<Gamepad>("Outside643Capture");var go=new UnityEngine.GameObject("Outside643Settings",typeof(UnityEngine.RectTransform));var wheel=("gamepad","outside","InteractionPrimary");var attack=("gamepad","battle","AttackPrimary");var original=UnityInputProvider.CreateDefaultGamepadProfile();InputBindingProfile saved=null;var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            try{var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{saved=p;return null;},true);view.Open(original);view.BeginCapture(reverse?attack:wheel);var update=view.GetType().GetMethod("Update",flags);InputSystem.QueueStateEvent(keyboard,new GamepadState());InputSystem.Update();update.Invoke(view,null);InputSystem.QueueStateEvent(keyboard,new GamepadState().WithButton(reverse?GamepadButton.East:GamepadButton.West));InputSystem.Update();update.Invoke(view,null);InputSystem.QueueStateEvent(keyboard,new GamepadState());InputSystem.Update();view.GetType().GetMethod("Save",flags).Invoke(view,null);Assert.NotNull(saved);Assert.AreEqual("West",saved.Bindings[wheel]);Assert.AreEqual("East",saved.Bindings[attack]);foreach(var pair in original.Bindings)if(pair.Key!=wheel&&pair.Key!=attack)Assert.AreEqual(pair.Value,saved.Bindings[pair.Key],pair.Key.ToString());Assert.IsTrue(UnityInputProvider.ValidateGamepadProfile(saved,out var error),error);Assert.IsTrue(UnityInputProvider.OutsideAttackJumpEditingConflict(("gamepad","outside","InteractionPrimary"),("gamepad","battle","AttackPrimary")),"643でPadも実証済み");
            }finally{UnityEngine.Object.DestroyImmediate(go);InputSystem.QueueStateEvent(keyboard,new GamepadState());InputSystem.Update();InputSystem.RemoveDevice(keyboard);if(prior!=null&&prior.added)prior.MakeCurrent();}
        }
        [Test] public void 外界643のPad調べる交換は押出し第三枠の新競合を原子的に拒否する(){var wheel=("gamepad","outside","InteractionPrimary");var attack=("gamepad","battle","AttackPrimary");var dash=("gamepad","outside","DashPrimary");var edit=UnityInputProvider.CreateDefaultGamepadProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(wheel,"West",out _));Assert.IsTrue(edit.TryAssign(dash,"RightStick",out _));var old=edit.Preview();edit=old.BeginEdit();Assert.IsFalse(edit.TryAssign(wheel,"RightStick",out _,UnityInputProvider.OutsideAttackJumpEditingConflict));CollectionAssert.AreEquivalent(old.Bindings,edit.Draft);Assert.IsTrue(edit.TryAssign(wheel,"West",out _,UnityInputProvider.OutsideAttackJumpEditingConflict));CollectionAssert.AreEquivalent(old.Bindings,edit.Draft);}
        [TestCase(false)] [TestCase(true)]
        public void 外界643の旧調べる攻撃重複は読込取消と無関係保存でも維持する(bool saveUnrelated)
        {
            var originalActive=UnityInputProvider.ActiveGamepadProfile;var slot=("gamepad","outside","InteractionPrimary");var edit=UnityInputProvider.CreateDefaultGamepadProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(slot,"West",out _));Assert.IsTrue(edit.TryAssign(("gamepad","exploration","DashPrimary"),"Select",out _));var old=edit.Preview();string dir=Path.Combine(Path.GetTempPath(),"outside643-"+Guid.NewGuid().ToString("N"));var store=new GamepadBindingFileStore(dir);var go=new UnityEngine.GameObject("Outside643Legacy",typeof(UnityEngine.RectTransform));
            try{Assert.IsTrue(store.TrySave(old,out var error),error);var bytes=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryRead(out var loaded,out error),error);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));using(var provider=new UnityInputProvider()){Assert.IsTrue(provider.TryRestoreGamepadProfile(loaded,out error),error);Assert.AreEqual("West",provider.GamepadProfile.Bindings[slot]);Assert.AreEqual("Select",provider.GamepadProfile.Bindings[("gamepad","exploration","DashPrimary")]);}int writes=0;var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{writes++;return store.TrySave(p,out var e)?null:e;},true);view.Open(loaded);view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{("gamepad","menu","Details"),"LeftStick"});if(saveUnrelated)view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);view.DiscardAndClose();Assert.AreEqual(saveUnrelated?1:0,writes);if(!saveUnrelated)CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));Assert.IsTrue(store.TryRead(out var reread,out error),error);Assert.AreEqual("West",reread.Bindings[slot]);Assert.AreEqual("West",reread.Bindings[("gamepad","battle","AttackPrimary")]);Assert.AreEqual("Select",reread.Bindings[("gamepad","exploration","DashPrimary")]);Assert.AreEqual(saveUnrelated?"LeftStick":old.Bindings[("gamepad","menu","Details")],reread.Bindings[("gamepad","menu","Details")]);
            }finally{using(var restore=new UnityInputProvider())Assert.IsTrue(restore.TryRestoreGamepadProfile(originalActive,out _));UnityEngine.Object.DestroyImmediate(go);if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
 sealed class Outside643Store:IClearReturnStore,INewClearReturnStore{public bool IsNewProfile=>Value.Revision==0;public ClearReturnProfile Value;public ClearReturnProfile Read(out string error){error=null;return Value.Copy();}public bool TryWrite(long expected,ClearReturnProfile next,out string error){if(expected!=Value.Revision)throw new Exception("revision");ClearReturnProfile.Validate(next);Value=next.Copy();error=null;return true;}}
 [Test] public void 外界643のPad調査競合は実Runtimeと実カード箱取得を分離する(){var results=new List<object>();var originalActive=UnityInputProvider.ActiveGamepadProfile;var prior=Gamepad.current;var pad=InputSystem.AddDevice<Gamepad>("Stage638Virtual");var flags=BindingFlags.Instance|BindingFlags.NonPublic;try{foreach(int slot in new[]{0})foreach(int mode in new[]{0,1,2,3,4}){
 var original=UnityInputProvider.CreateDefaultGamepadProfile();if(mode>=2){var ed=original.BeginEdit();Assert.IsTrue(ed.TryAssign(("gamepad","outside","InteractionPrimary"),"West",out _,mode>=3?UnityInputProvider.OutsideAttackJumpEditingConflict:null));original=ed.Preview();}InputBindingProfile profile=original;var go=new UnityEngine.GameObject("Stage637Settings",typeof(UnityEngine.RectTransform));int writes=0;try{var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{writes++;profile=p;return null;},true);view.Open(original);if(mode>=3){view.BeginCapture(("gamepad","outside","InteractionPrimary"));InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();view.GetType().GetMethod("Update",flags).Invoke(view,null);InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.West));InputSystem.Update();view.GetType().GetMethod("Update",flags).Invoke(view,null);InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();}view.GetType().GetMethod("Save",flags).Invoke(view,null);if(writes!=1)throw new Exception("settings not saved");}finally{UnityEngine.Object.DestroyImmediate(go);}
 var button=mode==1||mode==3?GamepadButton.East:GamepadButton.West;
 using(var world=new OutsideExplorationSession())using(var input=new UnityInputProvider())using(var runtime=new OutsideExplorationRuntime(world)){
 world.TryInitializePlayer(()=>new PlayerCharacter(100));world.Player.SetHp(90);world.EnableTrialNormalKick();var state=world.Core.CaptureState();state.Position=OutsideTrialRoute.CardSupplyX;world.Core.GetType().GetMethod("RestoreState",flags).Invoke(world.Core,new object[]{state});var item=OutsideRecoveryItemDefinition.Provisional;var shortcuts=new string[4];shortcuts[slot]=item.Id;var store=new Outside643Store{Value=new ClearReturnProfile{OutsideInventory=new OutsideInventoryData{Items=new[]{new OutsideItemCount{Id=item.Id,Count=2}},Shortcuts=shortcuts}}};var factory=new Olca.Application.Battle.SimpleCardFactory();var save=new ClearReturnSession(store,definitions:factory.CollectionCards);if(!save.InitializeStarter(factory.CreateStarterDeck().GetAllCards().ToArray()))throw new Exception("starter");int ownedBefore=save.Snapshot.Owned.Sum(o=>o.Count),claimed=0;
 using(var lease=world.AttachPresentation()){
 GameplayPause.SetPaused(false);GameplayPause.UpdateInputBarrier(false);GameplayPause.AdvanceLogicalFrame();GameplayPause.AdvanceLogicalFrame();input.GamepadContext=()=>"outside";input.GamepadGameplayActive=()=>true;if(!input.TryRestoreGamepadProfile(profile,out var error))throw new Exception(error);int calls=0;var owner=new object();runtime.Attach(owner,input,n=>{if(n!=slot)throw new Exception("wrong slot");if(!world.TryUseRecoveryItem(save,item,null,out var e))throw new Exception(e);calls++;});long now=0;var loop=(UnityLogicalLoop)typeof(OutsideExplorationRuntime).GetField("loop",flags).GetValue(runtime);typeof(UnityLogicalLoop).GetField("readTimestamp",flags).SetValue(loop,(Func<long>)(()=>now));typeof(UnityLogicalLoop).GetField("observed",flags).SetValue(loop,0L);loop.StartNewTimeline();input.StartEventCapture();InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();input.CaptureTimestamped();runtime.Pump(owner,true);
 int masks=0;bool press=false,release=false;void Step(bool held){InputSystem.QueueStateEvent(pad,held?new GamepadState().WithButton(button):new GamepadState());InputSystem.Update();bool inspect=input.OutsideInteractionPressed(owner);input.QueueSnapshot();var samples=input.CaptureTimestamped().Where(x=>x.Input!=null).Select(x=>x.Input).ToArray();var sample=samples.FirstOrDefault(x=>x.BasicAttackButtonDown||x.BasicAttackButtonUp||x.OutsideItemDownMask!=0)??samples.LastOrDefault();if(sample==null)throw new Exception("no sample");masks|=sample.OutsideItemDownMask;press|=sample.BasicAttackButtonDown;release|=sample.BasicAttackButtonUp;var events=(List<TimestampedLogicalInput>)typeof(UnityInputProvider).GetField("events",flags).GetValue(input);events.Add(new TimestampedLogicalInput(now,sample));now+=(System.Diagnostics.Stopwatch.Frequency+59)/60;if(inspect&&OutsideTrialRoute.CanClaimCardSupply(world.Core)&&!save.HasClaimedOutsideSupply(OutsideTrialRoute.CardSupplyId)){runtime.Pump(owner,false);if(!save.TryClaimTrialExplorationCards(new ClearReturnSettings(),out _,out _,out var claimError))throw new Exception(claimError);claimed++;}else runtime.Pump(owner,true);}
 for(int n=0;n<3;n++)Step(false);if(!(bool)typeof(OutsideExplorationRuntime).GetField("armed",flags).GetValue(runtime)||world.IsDeckEditingLocation||!world.CanPerformAttack||world.Player.IsStaggered||world.ItemCooldownRemaining(item.Id)!=0)throw new Exception("precondition");long before=world.Core.Frame;for(int n=0;n<15;n++)Step(true);int hp=world.Player.CurrentHp,count=save.OutsideInventorySnapshot.Items.Single(x=>x.Id==item.Id).Count,cd=world.ItemCooldownRemaining(item.Id);bool attack=world.IsAttacking;Step(false);bool uses=mode==1||mode==2||mode==4,kicks=mode==0||mode==3;if(hp!=90||count!=2||attack||world.IsAttacking!=kicks||claimed!=(uses?1:0)||save.HasClaimedOutsideSupply(OutsideTrialRoute.CardSupplyId)!=uses)throw new Exception("result mode"+mode+" attacking"+world.IsAttacking+" claimed"+claimed);
 results.Add(new{slot,mode,button=button.ToString(),settingsItem=profile.Bindings[("gamepad","outside","InteractionPrimary")],settingsAttack=profile.Bindings[("gamepad","battle","AttackPrimary")],holdTicks=15,claimed,ownedBefore,ownedAfter=save.Snapshot.Owned.Sum(o=>o.Count),canClaim=OutsideTrialRoute.CanClaimCardSupply(world.Core),canAttack=world.CanPerformAttack,required=world.ChargeRequiredFrames,hp,count,cd,calls,masks,press,release,attackBeforeRelease=attack,attackAfterRelease=world.IsAttacking,kind=world.NormalKick.Kind.ToString(),realRuntime=true,retimestamped=true});runtime.Detach(owner);
 }
 }
 InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();}
 }finally{InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();InputSystem.RemoveDevice(pad);using(var restore=new UnityInputProvider())if(!restore.TryRestoreGamepadProfile(originalActive,out _))throw new Exception("profile restore");if(prior!=null&&prior.added)prior.MakeCurrent();GameplayPause.SetPaused(false);GameplayPause.UpdateInputBarrier(false);GameplayPause.AdvanceLogicalFrame();GameplayPause.AdvanceLogicalFrame();}Assert.AreEqual(5,results.Count);}
        [TestCase(false)] [TestCase(true)]
        public void 外界642のホイールと固有攻撃はPad実イベント捕捉で対称交換する(bool reverse)
        {
            var prior=Gamepad.current;var keyboard=InputSystem.AddDevice<Gamepad>("Outside642Capture");var go=new UnityEngine.GameObject("Outside642Settings",typeof(UnityEngine.RectTransform));var wheel=("gamepad","outside","WheelPrimary");var attack=("gamepad","battle","AttackPrimary");var original=UnityInputProvider.CreateDefaultGamepadProfile();InputBindingProfile saved=null;var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            try{var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{saved=p;return null;},true);view.Open(original);view.BeginCapture(reverse?attack:wheel);var update=view.GetType().GetMethod("Update",flags);InputSystem.QueueStateEvent(keyboard,new GamepadState());InputSystem.Update();update.Invoke(view,null);InputSystem.QueueStateEvent(keyboard,new GamepadState().WithButton(reverse?GamepadButton.LeftShoulder:GamepadButton.West));InputSystem.Update();update.Invoke(view,null);InputSystem.QueueStateEvent(keyboard,new GamepadState());InputSystem.Update();view.GetType().GetMethod("Save",flags).Invoke(view,null);Assert.NotNull(saved);Assert.AreEqual("West",saved.Bindings[wheel]);Assert.AreEqual("LeftShoulder",saved.Bindings[attack]);foreach(var pair in original.Bindings)if(pair.Key!=wheel&&pair.Key!=attack)Assert.AreEqual(pair.Value,saved.Bindings[pair.Key],pair.Key.ToString());Assert.IsTrue(UnityInputProvider.ValidateGamepadProfile(saved,out var error),error);Assert.IsTrue(UnityInputProvider.OutsideAttackJumpEditingConflict(("gamepad","outside","WheelPrimary"),("gamepad","battle","AttackPrimary")),"642でPadも実証済み");
            }finally{UnityEngine.Object.DestroyImmediate(go);InputSystem.QueueStateEvent(keyboard,new GamepadState());InputSystem.Update();InputSystem.RemoveDevice(keyboard);if(prior!=null&&prior.added)prior.MakeCurrent();}
        }
        [Test] public void 外界642のPadホイール交換は押出し第三枠の新競合を原子的に拒否する(){var wheel=("gamepad","outside","WheelPrimary");var attack=("gamepad","battle","AttackPrimary");var dash=("gamepad","outside","DashPrimary");var edit=UnityInputProvider.CreateDefaultGamepadProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(wheel,"West",out _));Assert.IsTrue(edit.TryAssign(dash,"RightStick",out _));var old=edit.Preview();edit=old.BeginEdit();Assert.IsFalse(edit.TryAssign(wheel,"RightStick",out _,UnityInputProvider.OutsideAttackJumpEditingConflict));CollectionAssert.AreEquivalent(old.Bindings,edit.Draft);Assert.IsTrue(edit.TryAssign(wheel,"West",out _,UnityInputProvider.OutsideAttackJumpEditingConflict));CollectionAssert.AreEquivalent(old.Bindings,edit.Draft);}
        [TestCase(false)] [TestCase(true)]
        public void 外界642の旧ホイール攻撃重複は読込取消と無関係保存でも維持する(bool saveUnrelated)
        {
            var originalActive=UnityInputProvider.ActiveGamepadProfile;var slot=("gamepad","outside","WheelPrimary");var edit=UnityInputProvider.CreateDefaultGamepadProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(slot,"West",out _));Assert.IsTrue(edit.TryAssign(("gamepad","exploration","DashPrimary"),"Select",out _));var old=edit.Preview();string dir=Path.Combine(Path.GetTempPath(),"outside642-"+Guid.NewGuid().ToString("N"));var store=new GamepadBindingFileStore(dir);var go=new UnityEngine.GameObject("Outside642Legacy",typeof(UnityEngine.RectTransform));
            try{Assert.IsTrue(store.TrySave(old,out var error),error);var bytes=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryRead(out var loaded,out error),error);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));using(var provider=new UnityInputProvider()){Assert.IsTrue(provider.TryRestoreGamepadProfile(loaded,out error),error);Assert.AreEqual("West",provider.GamepadProfile.Bindings[slot]);Assert.AreEqual("Select",provider.GamepadProfile.Bindings[("gamepad","exploration","DashPrimary")]);}int writes=0;var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{writes++;return store.TrySave(p,out var e)?null:e;},true);view.Open(loaded);view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{("gamepad","menu","Details"),"LeftStick"});if(saveUnrelated)view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);view.DiscardAndClose();Assert.AreEqual(saveUnrelated?1:0,writes);if(!saveUnrelated)CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));Assert.IsTrue(store.TryRead(out var reread,out error),error);Assert.AreEqual("West",reread.Bindings[slot]);Assert.AreEqual("West",reread.Bindings[("gamepad","battle","AttackPrimary")]);Assert.AreEqual("Select",reread.Bindings[("gamepad","exploration","DashPrimary")]);Assert.AreEqual(saveUnrelated?"LeftStick":old.Bindings[("gamepad","menu","Details")],reread.Bindings[("gamepad","menu","Details")]);
            }finally{using(var restore=new UnityInputProvider())Assert.IsTrue(restore.TryRestoreGamepadProfile(originalActive,out _));UnityEngine.Object.DestroyImmediate(go);if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
 [Test] public void 外界642のPadホイール競合と交換は実Runtimeの停止境界で独立する(){var results=new List<object>();var originalActive=UnityInputProvider.ActiveGamepadProfile;var prior=Gamepad.current;var pad=InputSystem.AddDevice<Gamepad>("Stage638Virtual");var flags=BindingFlags.Instance|BindingFlags.NonPublic;try{foreach(int slot in new[]{0})foreach(int mode in new[]{0,1,2,3,4}){
 var original=UnityInputProvider.CreateDefaultGamepadProfile();if(mode==2){var legacy=original.BeginEdit();Assert.IsTrue(legacy.TryAssign(("gamepad","outside","WheelPrimary"),"West",out _));original=legacy.Preview();}if(mode>=3){var e=original.BeginEdit();Assert.IsTrue(e.TryAssign(("gamepad","outside","WheelPrimary"),"West",out _,UnityInputProvider.OutsideAttackJumpEditingConflict));original=e.Preview();}InputBindingProfile profile=original;var go=new UnityEngine.GameObject("Stage637Settings",typeof(UnityEngine.RectTransform));int writes=0;try{var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{writes++;profile=p;return null;},true);view.Open(original);if(mode>=3){view.BeginCapture(("gamepad","outside","WheelPrimary"));InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();view.GetType().GetMethod("Update",flags).Invoke(view,null);InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.West));InputSystem.Update();view.GetType().GetMethod("Update",flags).Invoke(view,null);InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();}view.GetType().GetMethod("Save",flags).Invoke(view,null);if(writes!=1)throw new Exception("settings not saved");}finally{UnityEngine.Object.DestroyImmediate(go);}
 var button=mode==1||mode==3?GamepadButton.LeftShoulder:GamepadButton.West;
 using(var world=new OutsideExplorationSession())using(var input=new UnityInputProvider())using(var runtime=new OutsideExplorationRuntime(world)){
 world.TryInitializePlayer(()=>new PlayerCharacter(100));world.Player.SetHp(90);world.EnableTrialNormalKick();var state=world.Core.CaptureState();state.Position=20*60000;world.Core.GetType().GetMethod("RestoreState",flags).Invoke(world.Core,new object[]{state});var item=OutsideRecoveryItemDefinition.Provisional;var shortcuts=new string[4];shortcuts[slot]=item.Id;var store=new Outside637Store{Value=new ClearReturnProfile{OutsideInventory=new OutsideInventoryData{Items=new[]{new OutsideItemCount{Id=item.Id,Count=2}},Shortcuts=shortcuts}}};var save=new ClearReturnSession(store);
 using(var lease=world.AttachPresentation()){
 GameplayPause.SetPaused(false);GameplayPause.UpdateInputBarrier(false);GameplayPause.AdvanceLogicalFrame();GameplayPause.AdvanceLogicalFrame();input.GamepadContext=()=>"outside";input.GamepadGameplayActive=()=>true;if(!input.TryRestoreGamepadProfile(profile,out var error))throw new Exception(error);int calls=0;var owner=new object();runtime.Attach(owner,input,n=>{if(n!=slot)throw new Exception("wrong slot");if(!world.TryUseRecoveryItem(save,item,null,out var e))throw new Exception(e);calls++;});long now=0;var loop=(UnityLogicalLoop)typeof(OutsideExplorationRuntime).GetField("loop",flags).GetValue(runtime);typeof(UnityLogicalLoop).GetField("readTimestamp",flags).SetValue(loop,(Func<long>)(()=>now));typeof(UnityLogicalLoop).GetField("observed",flags).SetValue(loop,0L);loop.StartNewTimeline();input.StartEventCapture();InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();input.CaptureTimestamped();runtime.Pump(owner,true);
 int masks=0;bool press=false,release=false;int wheelPad=-1;bool wheelOpen=false,seenWheel=false;void Step(bool held){InputSystem.QueueStateEvent(pad,held?new GamepadState().WithButton(button):new GamepadState());InputSystem.Update();if(input.ReadOutsideWheel(wheelPad,out var foundPad,out var wheelHeld,out _,out _)){if(wheelHeld){wheelOpen=true;seenWheel=true;wheelPad=foundPad;}else{wheelOpen=false;wheelPad=-1;}}else if(wheelOpen){wheelOpen=false;wheelPad=-1;}input.QueueSnapshot();var samples=input.CaptureTimestamped().Where(x=>x.Input!=null).Select(x=>x.Input).ToArray();var sample=samples.FirstOrDefault(x=>x.BasicAttackButtonDown||x.BasicAttackButtonUp||x.OutsideItemDownMask!=0)??samples.LastOrDefault();if(sample==null)throw new Exception("no sample");masks|=sample.OutsideItemDownMask;press|=sample.BasicAttackButtonDown;release|=sample.BasicAttackButtonUp;var events=(List<TimestampedLogicalInput>)typeof(UnityInputProvider).GetField("events",flags).GetValue(input);events.Add(new TimestampedLogicalInput(now,sample));now+=(System.Diagnostics.Stopwatch.Frequency+59)/60;runtime.Pump(owner,!wheelOpen);}
 for(int n=0;n<3;n++)Step(false);if(!(bool)typeof(OutsideExplorationRuntime).GetField("armed",flags).GetValue(runtime)||world.IsDeckEditingLocation||!world.CanPerformAttack||world.Player.IsStaggered||world.ItemCooldownRemaining(item.Id)!=0)throw new Exception("precondition");long before=world.Core.Frame;for(int n=0;n<15;n++)Step(true);if(world.Core.Frame-before!=(mode==0||mode==3?15:0))throw new Exception("tick count "+(world.Core.Frame-before));int hp=world.Player.CurrentHp,count=save.OutsideInventorySnapshot.Items.Single(x=>x.Id==item.Id).Count,cd=world.ItemCooldownRemaining(item.Id);bool attack=world.IsAttacking;Step(false);bool kicks=mode==0||mode==3;if(hp!=90||count!=2||attack||world.IsAttacking!=kicks||calls!=0||cd!=0||seenWheel!=(!kicks))throw new Exception("result mode"+mode+" hp"+hp+" count"+count+" cd"+cd+" masks"+masks+" calls"+calls+" attacking"+world.IsAttacking+" wheel"+seenWheel);
 results.Add(new{slot,mode,button=button.ToString(),settingsItem=profile.Bindings[("gamepad","outside","WheelPrimary")],settingsAttack=profile.Bindings[("gamepad","battle","AttackPrimary")],holdTicks=15,seenWheel,wheelOpen,required=world.ChargeRequiredFrames,hp,count,cd,calls,masks,press,release,attackBeforeRelease=attack,attackAfterRelease=world.IsAttacking,kind=world.NormalKick.Kind.ToString(),realRuntime=true,retimestamped=true});runtime.Detach(owner);
 }
 }
 InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();}
 }finally{InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();InputSystem.RemoveDevice(pad);using(var restore=new UnityInputProvider())if(!restore.TryRestoreGamepadProfile(originalActive,out _))throw new Exception("profile restore");if(prior!=null&&prior.added)prior.MakeCurrent();GameplayPause.SetPaused(false);GameplayPause.UpdateInputBarrier(false);GameplayPause.AdvanceLogicalFrame();GameplayPause.AdvanceLogicalFrame();}Assert.AreEqual(5,results.Count);}

        [TestCase(false)] [TestCase(true)]
        public void 外界641のホイールと固有攻撃は実キー捕捉で対称交換する(bool reverse)
        {
            var prior=Keyboard.current;var keyboard=InputSystem.AddDevice<Keyboard>("Outside641Capture");var go=new UnityEngine.GameObject("Outside641Settings",typeof(UnityEngine.RectTransform));var wheel=("keyboard","outside","WheelPrimary");var attack=("keyboard","battle","AttackPrimary");var original=UnityInputProvider.CreateDefaultKeyboardProfile();InputBindingProfile saved=null;var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            try{var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{saved=p;return null;});view.Open(original);view.BeginCapture(reverse?attack:wheel);var update=view.GetType().GetMethod("Update",flags);InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();update.Invoke(view,null);InputSystem.QueueStateEvent(keyboard,new KeyboardState(reverse?Key.Tab:Key.Z));InputSystem.Update();update.Invoke(view,null);InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();view.GetType().GetMethod("Save",flags).Invoke(view,null);Assert.NotNull(saved);Assert.AreEqual("Z",saved.Bindings[wheel]);Assert.AreEqual("Tab",saved.Bindings[attack]);foreach(var pair in original.Bindings)if(pair.Key!=wheel&&pair.Key!=attack)Assert.AreEqual(pair.Value,saved.Bindings[pair.Key],pair.Key.ToString());Assert.IsTrue(UnityInputProvider.ValidateKeyboardProfile(saved,out var error),error);Assert.IsTrue(UnityInputProvider.OutsideAttackJumpEditingConflict(("gamepad","outside","WheelPrimary"),("gamepad","battle","AttackPrimary")),"642でPadも実証済み");
            }finally{UnityEngine.Object.DestroyImmediate(go);InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();InputSystem.RemoveDevice(keyboard);if(prior!=null&&prior.added)prior.MakeCurrent();}
        }
        [Test] public void 外界641のホイール交換は第三枠への新規重複を原子的に拒否する()
        {
            var wheel=("keyboard","outside","WheelPrimary");var attack=("keyboard","battle","AttackPrimary");var jump=("keyboard","exploration","JumpPrimary");var edit=UnityInputProvider.CreateDefaultKeyboardProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(jump,"K",out _));Assert.IsTrue(edit.TryAssign(wheel,"J",out _));Assert.IsTrue(edit.TryAssign(attack,"J",out _));var old=edit.Preview();edit=old.BeginEdit();Assert.IsFalse(edit.TryAssign(wheel,"K",out _,UnityInputProvider.OutsideAttackJumpEditingConflict));CollectionAssert.AreEquivalent(old.Bindings,edit.Draft);Assert.IsTrue(edit.TryAssign(wheel,"J",out _,UnityInputProvider.OutsideAttackJumpEditingConflict));CollectionAssert.AreEquivalent(old.Bindings,edit.Draft);
        }
        [TestCase("Space")] [TestCase("Escape")]
        public void 外界641のホイールは交換追加後も固定予約キーを編集で拒否する(string key)
        {
            var original=UnityInputProvider.CreateDefaultKeyboardProfile();var go=new UnityEngine.GameObject("Outside641Reserved",typeof(UnityEngine.RectTransform));InputBindingProfile saved=null;
            try{var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{saved=p;return null;});view.Open(original);view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{("keyboard","outside","WheelPrimary"),key});view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.NotNull(saved);CollectionAssert.AreEquivalent(original.Bindings,saved.Bindings);
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [TestCase(false)] [TestCase(true)]
        public void 外界641の旧ホイール攻撃重複は読込取消と無関係保存でも維持する(bool saveUnrelated)
        {
            var slot=("keyboard","outside","WheelPrimary");var edit=UnityInputProvider.CreateDefaultKeyboardProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(slot,"Z",out _));Assert.IsTrue(edit.TryAssign(("keyboard","exploration","DashPrimary"),"F12",out _));var old=edit.Preview();string dir=Path.Combine(Path.GetTempPath(),"outside641-"+Guid.NewGuid().ToString("N"));var store=new KeyboardBindingFileStore(dir);var go=new UnityEngine.GameObject("Outside641Legacy",typeof(UnityEngine.RectTransform));
            try{Assert.IsTrue(store.TrySave(old,out var error),error);var bytes=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryRead(out var loaded,out error),error);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));using(var provider=new UnityInputProvider()){Assert.IsTrue(provider.TryRestoreKeyboardProfile(loaded,out error),error);Assert.AreEqual("Z",provider.KeyboardProfile.Bindings[slot]);Assert.AreEqual("F12",provider.KeyboardProfile.Bindings[("keyboard","exploration","DashPrimary")]);}int writes=0;var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{writes++;return store.TrySave(p,out var e)?null:e;});view.Open(loaded);view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{("keyboard","battle","DownSecondary"),"F11"});if(saveUnrelated)view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);view.DiscardAndClose();Assert.AreEqual(saveUnrelated?1:0,writes);if(!saveUnrelated)CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));Assert.IsTrue(store.TryRead(out var reread,out error),error);Assert.AreEqual("Z",reread.Bindings[slot]);Assert.AreEqual("Z",reread.Bindings[("keyboard","battle","AttackPrimary")]);Assert.AreEqual("F12",reread.Bindings[("keyboard","exploration","DashPrimary")]);Assert.AreEqual(saveUnrelated?"F11":"S",reread.Bindings[("keyboard","battle","DownSecondary")]);
            }finally{UnityEngine.Object.DestroyImmediate(go);if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
        // 実Keyboardの単一キー捕捉→通常View編集→保存を通し、固定Pauseとの新規競合だけ拒否する。
        [TestCase("Z","Escape","Z")] [TestCase("K","Escape","K")]
        [TestCase("Z","K","K")] [TestCase("Escape","K","K")]
        [TestCase("Escape","Escape","Escape")]
        public void 戦闘639の固有攻撃は固定Escapeへの新規編集だけ拒否する(string initial,string pressed,string expected)
        {
            var prior=Keyboard.current;var keyboard=InputSystem.AddDevice<Keyboard>("Battle639Capture");var go=new UnityEngine.GameObject("Battle639Settings",typeof(UnityEngine.RectTransform));var slot=("keyboard","battle","AttackPrimary");var edit=UnityInputProvider.CreateDefaultKeyboardProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(slot,initial,out _));var original=edit.Preview();InputBindingProfile saved=null;var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            try{var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{saved=p;return null;});view.Open(original);view.BeginCapture(slot);var update=view.GetType().GetMethod("Update",flags);InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();update.Invoke(view,null);InputSystem.QueueStateEvent(keyboard,new KeyboardState(Enum.Parse<Key>(pressed)));InputSystem.Update();update.Invoke(view,null);InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();view.GetType().GetMethod("Save",flags).Invoke(view,null);Assert.NotNull(saved);Assert.AreEqual(expected,saved.Bindings[slot]);foreach(var pair in original.Bindings)if(pair.Key!=slot)Assert.AreEqual(pair.Value,saved.Bindings[pair.Key],pair.Key.ToString());Assert.IsTrue(UnityInputProvider.ValidateKeyboardProfile(saved,out var error),error);
            }finally{UnityEngine.Object.DestroyImmediate(go);InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();InputSystem.RemoveDevice(keyboard);if(prior!=null&&prior.added)prior.MakeCurrent();}
        }
        [TestCase(false)] [TestCase(true)]
        public void 戦闘639の旧Escape攻撃は読込取消と無関係保存でも既定化しない(bool saveUnrelated)
        {
            var slot=("keyboard","battle","AttackPrimary");var edit=UnityInputProvider.CreateDefaultKeyboardProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(slot,"Escape",out _));Assert.IsTrue(edit.TryAssign(("keyboard","exploration","DashPrimary"),"F12",out _));var old=edit.Preview();string dir=Path.Combine(Path.GetTempPath(),"battle639-"+Guid.NewGuid().ToString("N"));var store=new KeyboardBindingFileStore(dir);var go=new UnityEngine.GameObject("Battle639Legacy",typeof(UnityEngine.RectTransform));
            try{Assert.IsTrue(store.TrySave(old,out var error),error);var bytes=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryRead(out var loaded,out error),error);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));using(var provider=new UnityInputProvider()){Assert.IsTrue(provider.TryRestoreKeyboardProfile(loaded,out error),error);Assert.AreEqual("Escape",provider.KeyboardProfile.Bindings[slot]);Assert.AreEqual("F12",provider.KeyboardProfile.Bindings[("keyboard","exploration","DashPrimary")]);}int writes=0;var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{writes++;return store.TrySave(p,out var e)?null:e;});view.Open(loaded);view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{("keyboard","battle","DownSecondary"),"F11"});if(saveUnrelated)view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);view.DiscardAndClose();Assert.AreEqual(saveUnrelated?1:0,writes);if(!saveUnrelated)CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));Assert.IsTrue(store.TryRead(out var reread,out error),error);Assert.AreEqual("Escape",reread.Bindings[slot]);Assert.AreEqual("F12",reread.Bindings[("keyboard","exploration","DashPrimary")]);Assert.AreEqual(saveUnrelated?"F11":"S",reread.Bindings[("keyboard","battle","DownSecondary")]);
            }finally{UnityEngine.Object.DestroyImmediate(go);if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
        // 仮想Padの実イベントで通常の割当捕捉を通す。物理機器/通常Playerの証拠とは分ける。
        private static void Capture638(Olca.Presentation.Field.GameplayKeyboardSettingsView view,Gamepad pad,(string Device,string Context,string Action) slot,GamepadButton button)
        {
            view.BeginCapture(slot);var update=view.GetType().GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic);
            InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();update.Invoke(view,null);
            InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(button));InputSystem.Update();update.Invoke(view,null);
            InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();
        }
        [TestCase(0,0)] [TestCase(1,0)] [TestCase(2,0)] [TestCase(3,0)]
        [TestCase(0,1)] [TestCase(1,1)] [TestCase(2,1)] [TestCase(3,1)]
        [TestCase(0,2)] [TestCase(1,2)] [TestCase(2,2)] [TestCase(3,2)]
        [TestCase(0,3)] [TestCase(1,3)] [TestCase(2,3)] [TestCase(3,3)]
        public void 外界638のPad四枠は合法交換だけ保存し既定十字への押出しは拒否する(int slot,int mode)
        {
            var active=UnityInputProvider.ActiveGamepadProfile;var prior=Gamepad.current;var pad=InputSystem.AddDevice<Gamepad>("Outside638Capture");var go=new UnityEngine.GameObject("Outside638Settings",typeof(UnityEngine.RectTransform));var original=UnityInputProvider.CreateDefaultGamepadProfile();var item=("gamepad","outside",UnityInputProvider.OutsideItemAction(slot));var attack=("gamepad","battle","AttackPrimary");InputBindingProfile saved=null;
            try{var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{saved=p;return null;},true);view.Open(original);
                if(mode>=2)Capture638(view,pad,item,GamepadButton.RightStick);
                Capture638(view,pad,mode==1||mode==3?attack:item,mode==1?new[]{GamepadButton.DpadUp,GamepadButton.DpadRight,GamepadButton.DpadDown,GamepadButton.DpadLeft}[slot]:mode==3?GamepadButton.RightStick:GamepadButton.West);
                view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.NotNull(saved);
                Assert.AreEqual(mode>=2?"West":original.Bindings[item],saved.Bindings[item]);Assert.AreEqual(mode>=2?"RightStick":"West",saved.Bindings[attack]);
                foreach(var pair in original.Bindings)if(pair.Key!=item&&pair.Key!=attack)Assert.AreEqual(pair.Value,saved.Bindings[pair.Key],pair.Key.ToString());Assert.IsTrue(UnityInputProvider.ValidateGamepadProfile(saved,out var error),error);
            }finally{UnityEngine.Object.DestroyImmediate(go);InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();InputSystem.RemoveDevice(pad);if(prior!=null&&prior.added)prior.MakeCurrent();using(var input=new UnityInputProvider())input.TryRestoreGamepadProfile(active,out _);}
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void 外界638のPad旧重複は読込取消と無関係保存で維持する(int slot)
        {
            var item=("gamepad","outside",UnityInputProvider.OutsideItemAction(slot));var attack=("gamepad","battle","AttackPrimary");var edit=UnityInputProvider.CreateDefaultGamepadProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(item,"West",out _));Assert.IsTrue(edit.TryAssign(("gamepad","exploration","DashPrimary"),"Select",out _));var old=edit.Preview();string dir=Path.Combine(Path.GetTempPath(),"outside638-"+Guid.NewGuid().ToString("N"));var store=new GamepadBindingFileStore(dir);var go=new UnityEngine.GameObject("Outside638Legacy",typeof(UnityEngine.RectTransform));
            try{Assert.IsTrue(store.TrySave(old,out var error),error);var bytes=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryRead(out var loaded,out error),error);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));int writes=0;var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{writes++;return store.TrySave(p,out var e)?null:e;},true);var assign=view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic);var unrelated=("gamepad","menu","Details");view.Open(loaded);assign.Invoke(view,new object[]{unrelated,"LeftStick"});view.DiscardAndClose();Assert.AreEqual(0,writes);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));view.Open(loaded);assign.Invoke(view,new object[]{unrelated,"LeftStick"});view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual(1,writes);Assert.IsTrue(store.TryRead(out var reread,out error),error);Assert.AreEqual("West",reread.Bindings[item]);Assert.AreEqual("West",reread.Bindings[attack]);Assert.AreEqual("Select",reread.Bindings[("gamepad","exploration","DashPrimary")]);Assert.AreEqual("LeftStick",reread.Bindings[unrelated]);
            }finally{UnityEngine.Object.DestroyImmediate(go);if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void 外界638のPad四枠交換は第三枠への新重複を原子的に拒否する(int slot)
        {
            var item=("gamepad","outside",UnityInputProvider.OutsideItemAction(slot));var attack=("gamepad","battle","AttackPrimary");var dash=("gamepad","outside","DashPrimary");var edit=UnityInputProvider.CreateDefaultGamepadProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(item,"West",out _));Assert.IsTrue(edit.TryAssign(dash,"RightStick",out _));var old=edit.Preview();edit=old.BeginEdit();Assert.IsFalse(edit.TryAssign(item,"RightStick",out _,UnityInputProvider.OutsideAttackJumpEditingConflict));CollectionAssert.AreEquivalent(old.Bindings,edit.Draft);Assert.IsTrue(edit.TryAssign(item,"West",out _,UnityInputProvider.OutsideAttackJumpEditingConflict));CollectionAssert.AreEquivalent(old.Bindings,edit.Draft);
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void 外界638のPad四枠は実Runtimeで独立し旧重複だけ押下で誤消費する(int slot){var results=new List<object>();var originalActive=UnityInputProvider.ActiveGamepadProfile;var prior=Gamepad.current;var pad=InputSystem.AddDevice<Gamepad>("Outside638Runtime");var flags=BindingFlags.Instance|BindingFlags.NonPublic;try{foreach(int mode in new[]{0,1,2,3,4}){
 var profile=UnityInputProvider.CreateDefaultGamepadProfile();var itemSlot=("gamepad","outside",UnityInputProvider.OutsideItemAction(slot));if(mode>=2){var edit=profile.BeginEdit();if(mode>=3)Assert.IsTrue(edit.TryAssign(itemSlot,"RightStick",out _,UnityInputProvider.OutsideAttackJumpEditingConflict));Assert.IsTrue(edit.TryAssign(itemSlot,"West",out _,mode>=3?UnityInputProvider.OutsideAttackJumpEditingConflict:null));profile=edit.Preview();}
 var button=mode==1?new[]{GamepadButton.DpadUp,GamepadButton.DpadRight,GamepadButton.DpadDown,GamepadButton.DpadLeft}[slot]:mode==3?GamepadButton.RightStick:GamepadButton.West;
 using(var world=new OutsideExplorationSession())using(var input=new UnityInputProvider())using(var runtime=new OutsideExplorationRuntime(world)){
 world.TryInitializePlayer(()=>new PlayerCharacter(100));world.Player.SetHp(90);world.EnableTrialNormalKick();var state=world.Core.CaptureState();state.Position=20*60000;world.Core.GetType().GetMethod("RestoreState",flags).Invoke(world.Core,new object[]{state});var item=OutsideRecoveryItemDefinition.Provisional;var shortcuts=new string[4];shortcuts[slot]=item.Id;var store=new Outside637Store{Value=new ClearReturnProfile{OutsideInventory=new OutsideInventoryData{Items=new[]{new OutsideItemCount{Id=item.Id,Count=2}},Shortcuts=shortcuts}}};var save=new ClearReturnSession(store);
 using(var lease=world.AttachPresentation()){
 GameplayPause.SetPaused(false);GameplayPause.UpdateInputBarrier(false);GameplayPause.AdvanceLogicalFrame();GameplayPause.AdvanceLogicalFrame();input.GamepadContext=()=>"outside";input.GamepadGameplayActive=()=>true;if(!input.TryRestoreGamepadProfile(profile,out var error))throw new Exception(error);int calls=0;var owner=new object();runtime.Attach(owner,input,n=>{if(n!=slot)throw new Exception("wrong slot");if(!world.TryUseRecoveryItem(save,item,null,out var e))throw new Exception(e);calls++;});long now=0;var loop=(UnityLogicalLoop)typeof(OutsideExplorationRuntime).GetField("loop",flags).GetValue(runtime);typeof(UnityLogicalLoop).GetField("readTimestamp",flags).SetValue(loop,(Func<long>)(()=>now));typeof(UnityLogicalLoop).GetField("observed",flags).SetValue(loop,0L);loop.StartNewTimeline();input.StartEventCapture();InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();input.CaptureTimestamped();runtime.Pump(owner,true);
 int masks=0;bool press=false,release=false;void Step(bool held){InputSystem.QueueStateEvent(pad,held?new GamepadState().WithButton(button):new GamepadState());InputSystem.Update();input.QueueSnapshot();var samples=input.CaptureTimestamped().Where(x=>x.Input!=null).Select(x=>x.Input).ToArray();var sample=samples.FirstOrDefault(x=>x.BasicAttackButtonDown||x.BasicAttackButtonUp||x.OutsideItemDownMask!=0)??samples.LastOrDefault();if(sample==null)throw new Exception("no sample");masks|=sample.OutsideItemDownMask;press|=sample.BasicAttackButtonDown;release|=sample.BasicAttackButtonUp;var events=(List<TimestampedLogicalInput>)typeof(UnityInputProvider).GetField("events",flags).GetValue(input);events.Add(new TimestampedLogicalInput(now,sample));now+=(System.Diagnostics.Stopwatch.Frequency+59)/60;runtime.Pump(owner,true);}
 for(int n=0;n<3;n++)Step(false);if(!(bool)typeof(OutsideExplorationRuntime).GetField("armed",flags).GetValue(runtime)||world.IsDeckEditingLocation||!world.CanPerformAttack||world.Player.IsStaggered||world.ItemCooldownRemaining(item.Id)!=0)throw new Exception("precondition");long before=world.Core.Frame;for(int n=0;n<15;n++)Step(true);if(world.Core.Frame-before!=15)throw new Exception("tick count");int hp=world.Player.CurrentHp,count=save.OutsideInventorySnapshot.Items.Single(x=>x.Id==item.Id).Count,cd=world.ItemCooldownRemaining(item.Id);bool attack=world.IsAttacking;Step(false);bool uses=mode==1||mode==2||mode==4,kicks=mode==0||mode==2||mode==3;if(hp!=(uses?100:90)||count!=(uses?1:2)||attack||world.IsAttacking!=kicks||calls!=(uses?1:0)||cd!=(uses?166:0)||masks!=(uses?1<<slot:0))throw new Exception("result slot"+slot+" mode"+mode+" hp"+hp+" count"+count+" cd"+cd+" masks"+masks+" calls"+calls+" attacking"+world.IsAttacking);
 results.Add(new{slot,mode,button=button.ToString(),settingsItem=profile.Bindings[("gamepad","outside",UnityInputProvider.OutsideItemAction(slot))],settingsAttack=profile.Bindings[("gamepad","battle","AttackPrimary")],holdTicks=15,required=world.ChargeRequiredFrames,hp,count,cd,calls,masks,press,release,attackBeforeRelease=attack,attackAfterRelease=world.IsAttacking,kind=world.NormalKick.Kind.ToString(),realRuntime=true,retimestamped=true});runtime.Detach(owner);
 }
 }

 InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();}
 }finally{InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();InputSystem.RemoveDevice(pad);using(var input=new UnityInputProvider())Assert.IsTrue(input.TryRestoreGamepadProfile(originalActive,out _));if(prior!=null&&prior.added)prior.MakeCurrent();GameplayPause.SetPaused(false);GameplayPause.UpdateInputBarrier(false);GameplayPause.AdvanceLogicalFrame();GameplayPause.AdvanceLogicalFrame();}Assert.AreEqual(5,results.Count);}
        [TestCase("ItemRight","Digit2",false)] [TestCase("ItemRight","Digit2",true)]
        [TestCase("ItemDown","Digit3",false)] [TestCase("ItemDown","Digit3",true)]
        [TestCase("ItemLeft","Digit4",false)] [TestCase("ItemLeft","Digit4",true)]
        public void 外界637の残りアイテム枠と固有攻撃は明示編集だけで対称交換する(string action,string key,bool reverse)
        {
            var original=UnityInputProvider.CreateDefaultKeyboardProfile();var inspect=("keyboard","outside",action);var attack=("keyboard","battle","AttackPrimary");var go=new UnityEngine.GameObject("Outside637Settings",typeof(UnityEngine.RectTransform));InputBindingProfile saved=null;
            try{var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),value=>{saved=value;return null;});view.Open(original);view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{reverse?attack:inspect,reverse?key:"Z"});view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual("Z",saved.Bindings[inspect]);Assert.AreEqual(key,saved.Bindings[attack]);Assert.IsTrue(UnityInputProvider.ValidateKeyboardProfile(saved,out var error),error);foreach(var pair in original.Bindings)if(pair.Key!=inspect&&pair.Key!=attack)Assert.AreEqual(pair.Value,saved.Bindings[pair.Key]);
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [TestCase("ItemRight")] [TestCase("ItemDown")] [TestCase("ItemLeft")] public void 外界637の旧残りアイテム枠攻撃重複は読込取消と無関係保存で維持する(string action)
        {
            var inspect=("keyboard","outside",action);var attack=("keyboard","battle","AttackPrimary");var edit=UnityInputProvider.CreateDefaultKeyboardProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(inspect,"Z",out _));Assert.IsTrue(edit.TryAssign(("keyboard","exploration","DashPrimary"),"F12",out _));var old=edit.Preview();string dir=Path.Combine(Path.GetTempPath(),"outside637-"+Guid.NewGuid().ToString("N"));var store=new KeyboardBindingFileStore(dir);var go=new UnityEngine.GameObject("Outside637Legacy",typeof(UnityEngine.RectTransform));
            try{Assert.IsTrue(store.TrySave(old,out var error),error);var bytes=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryRead(out var loaded,out error),error);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));int writes=0;var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),value=>{writes++;return store.TrySave(value,out var e)?null:e;});var assign=view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic);var unrelated=("keyboard","battle","DownSecondary");view.Open(loaded);assign.Invoke(view,new object[]{unrelated,"F11"});view.DiscardAndClose();Assert.AreEqual(0,writes);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));view.Open(loaded);assign.Invoke(view,new object[]{unrelated,"F11"});view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual(1,writes);Assert.IsTrue(store.TryRead(out var reread,out error),error);Assert.AreEqual("Z",reread.Bindings[inspect]);Assert.AreEqual("Z",reread.Bindings[attack]);Assert.AreEqual("F12",reread.Bindings[("keyboard","exploration","DashPrimary")]);Assert.AreEqual("F11",reread.Bindings[unrelated]);
            }finally{UnityEngine.Object.DestroyImmediate(go);if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
        [TestCase("ItemRight")] [TestCase("ItemDown")] [TestCase("ItemLeft")] public void 外界637の残りアイテム枠交換は新しい押出し重複を原子的に拒否する(string action)
        {
            var inspect=("keyboard","outside",action);var attack=("keyboard","battle","AttackPrimary");var jump=("keyboard","exploration","JumpPrimary");var edit=UnityInputProvider.CreateDefaultKeyboardProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(jump,"K",out _));Assert.IsTrue(edit.TryAssign(inspect,"J",out _));Assert.IsTrue(edit.TryAssign(attack,"J",out _));var old=edit.Preview();edit=old.BeginEdit();Assert.IsFalse(edit.TryAssign(inspect,"K",out _,UnityInputProvider.OutsideAttackJumpEditingConflict));CollectionAssert.AreEquivalent(old.Bindings,edit.Draft);
            Assert.IsTrue(UnityInputProvider.OutsideAttackJumpEditingConflict(("gamepad","outside",action),("gamepad","battle","AttackPrimary")));
        }
 private sealed class Outside637Store:IClearReturnStore{public ClearReturnProfile Value;public ClearReturnProfile Read(out string error){error=null;return Value.Copy();}public bool TryWrite(long expected,ClearReturnProfile next,out string error){if(expected!=Value.Revision)throw new Exception("revision");ClearReturnProfile.Validate(next);Value=next.Copy();error=null;return true;}}
        // 仮想機器の実sampleだけを論理時計へ置き直し、実Runtimeの保持/解放/アイテム保存を対照する。
        [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void 外界637の残りアイテム枠は実Runtimeで固有攻撃と独立し旧重複だけ誤消費を再現する(int slot){var results=new List<object>();var prior=Keyboard.current;var keyboard=InputSystem.AddDevice<Keyboard>("Stage637Virtual");var flags=BindingFlags.Instance|BindingFlags.NonPublic;try{foreach(int mode in new[]{0,1,2,3,4}){
 var profile=UnityInputProvider.CreateDefaultKeyboardProfile();if(mode>=2){var edit=profile.BeginEdit();if(!edit.TryAssign(("keyboard","outside",UnityInputProvider.OutsideItemAction(slot)),"Z",out var error,mode>=3?UnityInputProvider.OutsideAttackJumpEditingConflict:null))throw new Exception(error);profile=edit.Preview();}
 var key=mode==1||mode==3?new[]{Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4}[slot]:Key.Z;
 using(var world=new OutsideExplorationSession())using(var input=new UnityInputProvider())using(var runtime=new OutsideExplorationRuntime(world)){
 world.TryInitializePlayer(()=>new PlayerCharacter(100));world.Player.SetHp(90);world.EnableTrialNormalKick();var state=world.Core.CaptureState();state.Position=20*60000;world.Core.GetType().GetMethod("RestoreState",flags).Invoke(world.Core,new object[]{state});var item=OutsideRecoveryItemDefinition.Provisional;var shortcuts=new string[4];shortcuts[slot]=item.Id;var store=new Outside637Store{Value=new ClearReturnProfile{OutsideInventory=new OutsideInventoryData{Items=new[]{new OutsideItemCount{Id=item.Id,Count=2}},Shortcuts=shortcuts}}};var save=new ClearReturnSession(store);
 using(var lease=world.AttachPresentation()){
 GameplayPause.SetPaused(false);GameplayPause.UpdateInputBarrier(false);GameplayPause.AdvanceLogicalFrame();GameplayPause.AdvanceLogicalFrame();input.GamepadContext=()=>"outside";input.GamepadGameplayActive=()=>true;if(!input.TryRestoreKeyboardProfile(profile,out var error))throw new Exception(error);int calls=0;var owner=new object();runtime.Attach(owner,input,n=>{if(n!=slot)throw new Exception("wrong slot");if(!world.TryUseRecoveryItem(save,item,null,out var e))throw new Exception(e);calls++;});long now=0;var loop=(UnityLogicalLoop)typeof(OutsideExplorationRuntime).GetField("loop",flags).GetValue(runtime);typeof(UnityLogicalLoop).GetField("readTimestamp",flags).SetValue(loop,(Func<long>)(()=>now));typeof(UnityLogicalLoop).GetField("observed",flags).SetValue(loop,0L);loop.StartNewTimeline();input.StartEventCapture();InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();input.CaptureTimestamped();runtime.Pump(owner,true);
 int masks=0;bool press=false,release=false;void Step(bool held){InputSystem.QueueStateEvent(keyboard,held?new KeyboardState(key):new KeyboardState());InputSystem.Update();input.QueueSnapshot();var samples=input.CaptureTimestamped().Where(x=>x.Input!=null).Select(x=>x.Input).ToArray();var sample=samples.FirstOrDefault(x=>x.BasicAttackButtonDown||x.BasicAttackButtonUp||x.OutsideItemDownMask!=0)??samples.LastOrDefault();if(sample==null)throw new Exception("no sample");masks|=sample.OutsideItemDownMask;press|=sample.BasicAttackButtonDown;release|=sample.BasicAttackButtonUp;var events=(List<TimestampedLogicalInput>)typeof(UnityInputProvider).GetField("events",flags).GetValue(input);events.Add(new TimestampedLogicalInput(now,sample));now+=(System.Diagnostics.Stopwatch.Frequency+59)/60;runtime.Pump(owner,true);}
 for(int n=0;n<3;n++)Step(false);if(!(bool)typeof(OutsideExplorationRuntime).GetField("armed",flags).GetValue(runtime)||world.IsDeckEditingLocation||!world.CanPerformAttack||world.Player.IsStaggered||world.ItemCooldownRemaining(item.Id)!=0)throw new Exception("precondition");long before=world.Core.Frame;for(int n=0;n<15;n++)Step(true);if(world.Core.Frame-before!=15)throw new Exception("tick count");int hp=world.Player.CurrentHp,count=save.OutsideInventorySnapshot.Items.Single(x=>x.Id==item.Id).Count,cd=world.ItemCooldownRemaining(item.Id);bool attack=world.IsAttacking;Step(false);bool uses=mode==1||mode==2||mode==4,kicks=mode==0||mode==2||mode==3;if(hp!=(uses?100:90)||count!=(uses?1:2)||attack||world.IsAttacking!=kicks||calls!=(uses?1:0)||cd!=(uses?166:0)||masks!=(uses?1<<slot:0)||kicks&&(!press||!release))throw new Exception("result slot"+slot+" mode"+mode+" hp"+hp+" count"+count+" cd"+cd+" masks"+masks+" calls"+calls+" attacking"+world.IsAttacking);
 results.Add(new{slot,mode,key=key.ToString(),settingsItem=profile.Bindings[("keyboard","outside",UnityInputProvider.OutsideItemAction(slot))],settingsAttack=profile.Bindings[("keyboard","battle","AttackPrimary")],holdTicks=15,required=world.ChargeRequiredFrames,hp,count,cd,calls,masks,press,release,attackBeforeRelease=attack,attackAfterRelease=world.IsAttacking,kind=world.NormalKick.Kind.ToString(),realRuntime=true,retimestamped=true});runtime.Detach(owner);
 }
 }
 InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();}
 }finally{InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();InputSystem.RemoveDevice(keyboard);if(prior!=null&&prior.added)prior.MakeCurrent();GameplayPause.SetPaused(false);GameplayPause.UpdateInputBarrier(false);GameplayPause.AdvanceLogicalFrame();GameplayPause.AdvanceLogicalFrame();}Assert.AreEqual(5,results.Count);}
        [TestCase(false)] [TestCase(true)]
        public void 外界636の上枠アイテムと固有攻撃は明示編集だけで対称交換する(bool reverse)
        {
            var original=UnityInputProvider.CreateDefaultKeyboardProfile();var inspect=("keyboard","outside","ItemUp");var attack=("keyboard","battle","AttackPrimary");var go=new UnityEngine.GameObject("Outside636Settings",typeof(UnityEngine.RectTransform));InputBindingProfile saved=null;
            try{var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),value=>{saved=value;return null;});view.Open(original);view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{reverse?attack:inspect,reverse?"Digit1":"Z"});view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual("Z",saved.Bindings[inspect]);Assert.AreEqual("Digit1",saved.Bindings[attack]);Assert.IsTrue(UnityInputProvider.ValidateKeyboardProfile(saved,out var error),error);foreach(var pair in original.Bindings)if(pair.Key!=inspect&&pair.Key!=attack)Assert.AreEqual(pair.Value,saved.Bindings[pair.Key]);
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test] public void 外界636の旧上枠アイテム攻撃重複は読込取消と無関係保存で維持する()
        {
            var inspect=("keyboard","outside","ItemUp");var attack=("keyboard","battle","AttackPrimary");var edit=UnityInputProvider.CreateDefaultKeyboardProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(inspect,"Z",out _));Assert.IsTrue(edit.TryAssign(("keyboard","exploration","DashPrimary"),"F12",out _));var old=edit.Preview();string dir=Path.Combine(Path.GetTempPath(),"outside636-"+Guid.NewGuid().ToString("N"));var store=new KeyboardBindingFileStore(dir);var go=new UnityEngine.GameObject("Outside636Legacy",typeof(UnityEngine.RectTransform));
            try{Assert.IsTrue(store.TrySave(old,out var error),error);var bytes=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryRead(out var loaded,out error),error);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));int writes=0;var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),value=>{writes++;return store.TrySave(value,out var e)?null:e;});var assign=view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic);var unrelated=("keyboard","battle","DownSecondary");view.Open(loaded);assign.Invoke(view,new object[]{unrelated,"F11"});view.DiscardAndClose();Assert.AreEqual(0,writes);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));view.Open(loaded);assign.Invoke(view,new object[]{unrelated,"F11"});view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual(1,writes);Assert.IsTrue(store.TryRead(out var reread,out error),error);Assert.AreEqual("Z",reread.Bindings[inspect]);Assert.AreEqual("Z",reread.Bindings[attack]);Assert.AreEqual("F12",reread.Bindings[("keyboard","exploration","DashPrimary")]);Assert.AreEqual("F11",reread.Bindings[unrelated]);
            }finally{UnityEngine.Object.DestroyImmediate(go);if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
        [Test] public void 外界636の上枠アイテム交換は新しい押出し重複を原子的に拒否する()
        {
            var inspect=("keyboard","outside","ItemUp");var attack=("keyboard","battle","AttackPrimary");var jump=("keyboard","exploration","JumpPrimary");var edit=UnityInputProvider.CreateDefaultKeyboardProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(jump,"K",out _));Assert.IsTrue(edit.TryAssign(inspect,"J",out _));Assert.IsTrue(edit.TryAssign(attack,"J",out _));var old=edit.Preview();edit=old.BeginEdit();Assert.IsFalse(edit.TryAssign(inspect,"K",out _,UnityInputProvider.OutsideAttackJumpEditingConflict));CollectionAssert.AreEquivalent(old.Bindings,edit.Draft);
            Assert.IsTrue(UnityInputProvider.OutsideAttackJumpEditingConflict(("gamepad","outside","ItemUp"),("gamepad","battle","AttackPrimary")));
        }
        [TestCase(false)] [TestCase(true)]
        public void 外界635の調べると固有攻撃は明示編集だけで対称交換する(bool reverse)
        {
            var original=UnityInputProvider.CreateDefaultKeyboardProfile();var inspect=("keyboard","outside","InteractionPrimary");var attack=("keyboard","battle","AttackPrimary");var go=new UnityEngine.GameObject("Outside635Settings",typeof(UnityEngine.RectTransform));InputBindingProfile saved=null;
            try{var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),value=>{saved=value;return null;});view.Open(original);view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{reverse?attack:inspect,reverse?"Enter":"Z"});view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual("Z",saved.Bindings[inspect]);Assert.AreEqual("Enter",saved.Bindings[attack]);Assert.IsTrue(UnityInputProvider.ValidateKeyboardProfile(saved,out var error),error);foreach(var pair in original.Bindings)if(pair.Key!=inspect&&pair.Key!=attack)Assert.AreEqual(pair.Value,saved.Bindings[pair.Key]);
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test] public void 外界635の旧調べる攻撃重複は読込取消と無関係保存で維持する()
        {
            var inspect=("keyboard","outside","InteractionPrimary");var attack=("keyboard","battle","AttackPrimary");var edit=UnityInputProvider.CreateDefaultKeyboardProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(inspect,"Z",out _));Assert.IsTrue(edit.TryAssign(("keyboard","exploration","DashPrimary"),"F12",out _));var old=edit.Preview();string dir=Path.Combine(Path.GetTempPath(),"outside635-"+Guid.NewGuid().ToString("N"));var store=new KeyboardBindingFileStore(dir);var go=new UnityEngine.GameObject("Outside635Legacy",typeof(UnityEngine.RectTransform));
            try{Assert.IsTrue(store.TrySave(old,out var error),error);var bytes=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryRead(out var loaded,out error),error);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));int writes=0;var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),value=>{writes++;return store.TrySave(value,out var e)?null:e;});var assign=view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic);var unrelated=("keyboard","battle","DownSecondary");view.Open(loaded);assign.Invoke(view,new object[]{unrelated,"F11"});view.DiscardAndClose();Assert.AreEqual(0,writes);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));view.Open(loaded);assign.Invoke(view,new object[]{unrelated,"F11"});view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual(1,writes);Assert.IsTrue(store.TryRead(out var reread,out error),error);Assert.AreEqual("Z",reread.Bindings[inspect]);Assert.AreEqual("Z",reread.Bindings[attack]);Assert.AreEqual("F12",reread.Bindings[("keyboard","exploration","DashPrimary")]);Assert.AreEqual("F11",reread.Bindings[unrelated]);
            }finally{UnityEngine.Object.DestroyImmediate(go);if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
        [Test] public void 外界635の調べる交換は新しい押出し重複を原子的に拒否する()
        {
            var inspect=("keyboard","outside","InteractionPrimary");var attack=("keyboard","battle","AttackPrimary");var jump=("keyboard","exploration","JumpPrimary");var edit=UnityInputProvider.CreateDefaultKeyboardProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(jump,"K",out _));Assert.IsTrue(edit.TryAssign(inspect,"J",out _));Assert.IsTrue(edit.TryAssign(attack,"J",out _));var old=edit.Preview();edit=old.BeginEdit();Assert.IsFalse(edit.TryAssign(inspect,"K",out _,UnityInputProvider.OutsideAttackJumpEditingConflict));CollectionAssert.AreEquivalent(old.Bindings,edit.Draft);
            Assert.IsTrue(UnityInputProvider.OutsideAttackJumpEditingConflict(("gamepad","outside","InteractionPrimary"),("gamepad","battle","AttackPrimary")),"643でPadも実証済み");
        }
        [TestCase(false)] [TestCase(true)]
        public void 入力634の設定画面は押出し新規重複を保存せず旧保存と合法交換を維持する(bool reverse)
        {
            var jump=("keyboard","exploration","JumpPrimary");var dash=("keyboard","exploration","DashPrimary");var attack=("keyboard","battle","AttackPrimary");var edit=UnityInputProvider.CreateDefaultKeyboardProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(jump,reverse?"F12":"J",out _));Assert.IsTrue(edit.TryAssign(dash,reverse?"J":"F12",out _));Assert.IsTrue(edit.TryAssign(attack,"J",out _));var old=edit.Preview();var moving=reverse?dash:jump;var pushed=reverse?jump:dash;string dir=Path.Combine(Path.GetTempPath(),"input634-"+Guid.NewGuid().ToString("N"));var store=new KeyboardBindingFileStore(dir);var go=new UnityEngine.GameObject("Input634Settings",typeof(UnityEngine.RectTransform));
            try{Assert.IsTrue(store.TrySave(old,out var error),error);var before=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryRead(out var loaded,out error),error);CollectionAssert.AreEqual(before,File.ReadAllBytes(store.ActivePath));int writes=0;var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{writes++;return store.TrySave(p,out var e)?null:e;});view.Open(loaded);var assign=view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic);var save=view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic);assign.Invoke(view,new object[]{moving,"F12"});save.Invoke(view,null);Assert.AreEqual(1,writes);CollectionAssert.AreEqual(before,File.ReadAllBytes(store.ActivePath));
                assign.Invoke(view,new object[]{moving,"K"});assign.Invoke(view,new object[]{moving,"F12"});save.Invoke(view,null);Assert.AreEqual(2,writes);Assert.IsTrue(store.TryRead(out var current,out error),error);Assert.AreEqual("F12",current.Bindings[moving]);Assert.AreEqual("K",current.Bindings[pushed]);Assert.AreEqual("J",current.Bindings[attack]);foreach(var pair in old.Bindings)if(pair.Key!=moving&&pair.Key!=pushed)Assert.AreEqual(pair.Value,current.Bindings[pair.Key]);
            }finally{UnityEngine.Object.DestroyImmediate(go);if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void 外界633のPadカード取得は合法な二枠だけ交換し既定の共有を保つ(int mode)
        {
            var defaults=UnityInputProvider.CreateDefaultGamepadProfile();var dash=("gamepad","outside","CardPrimary");var attack=("gamepad","battle","AttackPrimary");var card=("gamepad","battle","CardPrimary");var edit=defaults.BeginEdit();
            if(mode>=2)Assert.IsTrue(edit.TryAssign(dash,"RightStick",out _));var original=edit.Preview();
            var prior=UnityEngine.InputSystem.Gamepad.current;var pad=InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>("Outside633Virtual");var go=new UnityEngine.GameObject("Outside633Settings",typeof(UnityEngine.RectTransform));InputBindingProfile saved=null;int writes=0;
            try{var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),value=>{saved=value;writes++;return null;},true);view.Open(original);view.BeginCapture(mode==1||mode==3?attack:dash);
                var update=view.GetType().GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic);InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();update.Invoke(view,null);
                var button=mode==1?GamepadButton.North:mode==3?GamepadButton.RightStick:GamepadButton.West;InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(button));InputSystem.Update();Assert.AreEqual(1,UnityInputProvider.CaptureGamepadBinding().HeldCount);update.Invoke(view,null);
                InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual(1,writes);Assert.IsTrue(UnityInputProvider.ValidateGamepadProfile(saved,out var error),error);
                if(mode<2)CollectionAssert.AreEquivalent(original.Bindings,saved.Bindings);else{Assert.AreEqual("West",saved.Bindings[dash]);Assert.AreEqual("RightStick",saved.Bindings[attack]);foreach(var pair in original.Bindings)if(pair.Key!=dash&&pair.Key!=attack)Assert.AreEqual(pair.Value,saved.Bindings[pair.Key]);}
                Assert.AreEqual("RightShoulder",saved.Bindings[card]);Assert.AreEqual("North",defaults.Bindings[dash]);Assert.AreEqual("RightShoulder",saved.Bindings[("gamepad","outside","DashPrimary")]);Assert.AreEqual("North",saved.Bindings[("gamepad","battle","CustomPrimary")]);
            }finally{InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();InputSystem.RemoveDevice(pad);if(prior!=null&&prior.added)prior.MakeCurrent();UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test] public void 外界633の旧Padカード重複は読込取消と無関係保存で維持する()
        {
            var dash=("gamepad","outside","CardPrimary");var attack=("gamepad","battle","AttackPrimary");var edit=UnityInputProvider.CreateDefaultGamepadProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(dash,"West",out _));Assert.IsTrue(edit.TryAssign(("gamepad","exploration","DashPrimary"),"RightStick",out _));var old=edit.Preview();string dir=Path.Combine(Path.GetTempPath(),"outside633-"+Guid.NewGuid().ToString("N"));var store=new GamepadBindingFileStore(dir);var go=new UnityEngine.GameObject("Outside633Legacy",typeof(UnityEngine.RectTransform));
            try{Assert.IsTrue(store.TrySave(old,out var error),error);var bytes=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryRead(out var loaded,out error),error);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));
                int writes=0;var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{writes++;return store.TrySave(p,out var e)?null:e;},true);var assign=view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic);var unrelated=("gamepad","menu","Details");
                view.Open(loaded);assign.Invoke(view,new object[]{unrelated,"LeftStick"});view.DiscardAndClose();Assert.AreEqual(0,writes);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));view.Open(loaded);assign.Invoke(view,new object[]{unrelated,"LeftStick"});view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual(1,writes);Assert.IsTrue(store.TryRead(out var reread,out error),error);Assert.AreEqual("West",reread.Bindings[dash]);Assert.AreEqual("West",reread.Bindings[attack]);Assert.AreEqual("RightStick",reread.Bindings[("gamepad","exploration","DashPrimary")]);Assert.AreEqual("LeftStick",reread.Bindings[unrelated]);
            }finally{UnityEngine.Object.DestroyImmediate(go);if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
        [TestCase(false)] [TestCase(true)]
        public void 外界632のキーボードカードと固有攻撃は明示編集だけで交換し独立入力になる(bool reverse)
        {
            var defaults=UnityInputProvider.CreateDefaultKeyboardProfile();var card=("keyboard","outside","CardPrimary");var attack=("keyboard","battle","AttackPrimary");InputBindingProfile saved=null;int writes=0;var go=new UnityEngine.GameObject("Outside632Edit",typeof(UnityEngine.RectTransform));
            try{var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{saved=p;writes++;return null;});view.Open(defaults);view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{reverse?card:attack,reverse?"Z":"F"});Assert.AreEqual(0,writes);view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual(1,writes);Assert.AreEqual("F",saved.Bindings[attack]);Assert.AreEqual("Z",saved.Bindings[card]);foreach(var pair in defaults.Bindings)if(pair.Key!=card&&pair.Key!=attack)Assert.AreEqual(pair.Value,saved.Bindings[pair.Key]);
                var prior=Keyboard.current;var keyboard=InputSystem.AddDevice<Keyboard>("Outside632Virtual");try{using(var input=new UnityInputProvider()){Assert.IsTrue(input.TryRestoreKeyboardProfile(saved,out _));input.GamepadContext=()=>"outside";input.GamepadGameplayActive=()=>true;input.StartEventCapture();input.CaptureTimestamped();foreach(var keys in new[]{new[]{Key.F},new[]{Key.Z},new[]{Key.F,Key.Z}}){InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));InputSystem.Update();var samples=input.CaptureTimestamped();Assert.IsTrue(samples.Any(x=>x.Input!=null&&x.Input.BasicAttackButtonDown==keys.Contains(Key.F)&&x.Input.CardUseButtonDown==keys.Contains(Key.Z)));InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();input.CaptureTimestamped();}}}finally{InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();InputSystem.RemoveDevice(keyboard);if(prior!=null&&prior.added)prior.MakeCurrent();}
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test] public void 外界632の旧カード攻撃重複は読込取消と無関係保存で維持する()
        {
            var card=("keyboard","outside","CardPrimary");var attack=("keyboard","battle","AttackPrimary");var edit=UnityInputProvider.CreateDefaultKeyboardProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(attack,"F",out _));Assert.IsTrue(edit.TryAssign(("keyboard","exploration","DashPrimary"),"F12",out _));var old=edit.Preview();string dir=Path.Combine(Path.GetTempPath(),"outside632-"+Guid.NewGuid().ToString("N"));var store=new KeyboardBindingFileStore(dir);var go=new UnityEngine.GameObject("Outside632Legacy",typeof(UnityEngine.RectTransform));
            try{Assert.IsTrue(store.TrySave(old,out var error),error);var bytes=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryRead(out var loaded,out error),error);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));int writes=0;var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{writes++;return store.TrySave(p,out var e)?null:e;});var assign=view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic);var unrelated=("keyboard","battle","DownSecondary");view.Open(loaded);assign.Invoke(view,new object[]{unrelated,"F11"});view.DiscardAndClose();Assert.AreEqual(0,writes);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));view.Open(loaded);assign.Invoke(view,new object[]{unrelated,"F11"});view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual(1,writes);Assert.IsTrue(store.TryRead(out var reread,out error),error);Assert.AreEqual("F",reread.Bindings[card]);Assert.AreEqual("F",reread.Bindings[attack]);Assert.AreEqual("F12",reread.Bindings[("keyboard","exploration","DashPrimary")]);Assert.AreEqual("F11",reread.Bindings[unrelated]);
            }finally{UnityEngine.Object.DestroyImmediate(go);if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
        [Test] public void 外界632のカード多重交換は原子的に拒否する()
        {
            var edit=UnityInputProvider.CreateDefaultKeyboardProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(("keyboard","exploration","DashPrimary"),"Z",out _));var old=edit.Preview();edit=old.BeginEdit();Assert.IsFalse(edit.TryAssign(("keyboard","outside","CardPrimary"),"Z",out var error,UnityInputProvider.OutsideAttackJumpEditingConflict));StringAssert.Contains("複数",error);CollectionAssert.AreEquivalent(old.Bindings,edit.Draft);
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void 外界631のPad実ボタン取得は合法な二枠だけ交換しRBの別場面共有を保つ(int mode)
        {
            var defaults=UnityInputProvider.CreateDefaultGamepadProfile();var dash=("gamepad","outside","DashPrimary");var attack=("gamepad","battle","AttackPrimary");var card=("gamepad","battle","CardPrimary");var edit=defaults.BeginEdit();
            if(mode>=2)Assert.IsTrue(edit.TryAssign(dash,"RightStick",out _));var original=edit.Preview();
            var prior=UnityEngine.InputSystem.Gamepad.current;var pad=InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>("Outside631Virtual");var go=new UnityEngine.GameObject("Outside631Settings",typeof(UnityEngine.RectTransform));InputBindingProfile saved=null;int writes=0;
            try{var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),value=>{saved=value;writes++;return null;},true);view.Open(original);view.BeginCapture(mode==1||mode==3?attack:dash);
                var update=view.GetType().GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic);InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();update.Invoke(view,null);
                var button=mode==1?GamepadButton.RightShoulder:mode==3?GamepadButton.RightStick:GamepadButton.West;InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(button));InputSystem.Update();Assert.AreEqual(1,UnityInputProvider.CaptureGamepadBinding().HeldCount);update.Invoke(view,null);
                InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual(1,writes);Assert.IsTrue(UnityInputProvider.ValidateGamepadProfile(saved,out var error),error);
                if(mode<2)CollectionAssert.AreEquivalent(original.Bindings,saved.Bindings);else{Assert.AreEqual("West",saved.Bindings[dash]);Assert.AreEqual("RightStick",saved.Bindings[attack]);foreach(var pair in original.Bindings)if(pair.Key!=dash&&pair.Key!=attack)Assert.AreEqual(pair.Value,saved.Bindings[pair.Key]);}
                Assert.AreEqual("RightShoulder",saved.Bindings[card]);Assert.AreEqual("RightShoulder",defaults.Bindings[dash]);
            }finally{InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();InputSystem.RemoveDevice(pad);if(prior!=null&&prior.added)prior.MakeCurrent();UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test] public void 外界631の旧Pad重複は読込取消と無関係保存で維持する()
        {
            var dash=("gamepad","outside","DashPrimary");var attack=("gamepad","battle","AttackPrimary");var edit=UnityInputProvider.CreateDefaultGamepadProfile().BeginEdit();Assert.IsTrue(edit.TryAssign(dash,"West",out _));Assert.IsTrue(edit.TryAssign(("gamepad","exploration","DashPrimary"),"RightStick",out _));var old=edit.Preview();string dir=Path.Combine(Path.GetTempPath(),"outside631-"+Guid.NewGuid().ToString("N"));var store=new GamepadBindingFileStore(dir);var go=new UnityEngine.GameObject("Outside631Legacy",typeof(UnityEngine.RectTransform));
            try{Assert.IsTrue(store.TrySave(old,out var error),error);var bytes=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryRead(out var loaded,out error),error);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));
                int writes=0;var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),p=>{writes++;return store.TrySave(p,out var e)?null:e;},true);var assign=view.GetType().GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic);var unrelated=("gamepad","menu","Details");
                view.Open(loaded);assign.Invoke(view,new object[]{unrelated,"LeftStick"});view.DiscardAndClose();Assert.AreEqual(0,writes);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));view.Open(loaded);assign.Invoke(view,new object[]{unrelated,"LeftStick"});view.GetType().GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual(1,writes);Assert.IsTrue(store.TryRead(out var reread,out error),error);Assert.AreEqual("West",reread.Bindings[dash]);Assert.AreEqual("West",reread.Bindings[attack]);Assert.AreEqual("RightStick",reread.Bindings[("gamepad","exploration","DashPrimary")]);Assert.AreEqual("LeftStick",reread.Bindings[unrelated]);
            }finally{UnityEngine.Object.DestroyImmediate(go);if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
        [TestCase("DashPrimary",false)] [TestCase("DashPrimary",true)]
        [TestCase("DashSecondary",false)] [TestCase("DashSecondary",true)]
        public void 外界630のダッシュと攻撃は明示編集だけで対称交換する(string dashAction,bool reverse)
        {
            var original=UnityInputProvider.CreateDefaultKeyboardProfile();var dash=("keyboard","exploration",dashAction);var attack=("keyboard","battle","AttackPrimary");
            var edit=original.BeginEdit();string dashKey=original.Bindings[dash];
            Assert.IsTrue(edit.TryAssign(reverse?attack:dash,reverse?dashKey:"Z",out var error,UnityInputProvider.OutsideAttackJumpEditingConflict),error);
            var saved=edit.Preview();Assert.AreEqual("Z",saved.Bindings[dash]);Assert.AreEqual(dashKey,saved.Bindings[attack]);
            foreach(var pair in original.Bindings)if(pair.Key!=dash&&pair.Key!=attack)Assert.AreEqual(pair.Value,saved.Bindings[pair.Key]);
            Assert.IsTrue(UnityInputProvider.ValidateKeyboardProfile(saved,out error),error);
            // 旧UI生成の重複を読む際には、新しい編集制約を遡及しない。
            var legacy=original.BeginEdit();Assert.IsTrue(legacy.TryAssign(dash,"Z",out error));var duplicate=legacy.Preview();
            var loaded=UnityInputProvider.DecodeSelectionSlots(duplicate.Bindings.ToDictionary(p=>p.Key,p=>p.Value),false);
            Assert.AreEqual("Z",loaded.Bindings[dash]);Assert.AreEqual("Z",loaded.Bindings[attack]);
        }
        [Test] public void 外界630の複数衝突は原子的に拒否し別場面のPad共有は維持する()
        {
            var original=UnityInputProvider.CreateDefaultKeyboardProfile();var legacy=original.BeginEdit();Assert.IsTrue(legacy.TryAssign(("keyboard","exploration","DashPrimary"),"Z",out _));var duplicate=legacy.Preview();var edit=duplicate.BeginEdit();
            Assert.IsFalse(edit.TryAssign(("keyboard","exploration","DashSecondary"),"Z",out var error,UnityInputProvider.OutsideAttackJumpEditingConflict));StringAssert.Contains("複数",error);CollectionAssert.AreEquivalent(duplicate.Bindings,edit.Draft);
            var pad=UnityInputProvider.CreateDefaultGamepadProfile();Assert.IsTrue(UnityInputProvider.ValidateGamepadProfile(pad,out error),error);
            Assert.IsFalse(UnityInputProvider.OutsideAttackJumpEditingConflict(("gamepad","outside","DashPrimary"),("gamepad","battle","CardPrimary")));
        }
        [TestCase(false,false)] [TestCase(false,true)] [TestCase(true,false)] [TestCase(true,true)]
        public void 外界559の攻撃ジャンプは設定画面の明示編集だけで交換する(bool gamepad,bool reverse)
        {
            string device=gamepad?"gamepad":"keyboard",context=gamepad?"outside":"exploration",first=gamepad?"LeftStick":"J",second=gamepad?"RightStick":"K";
            var jump=(device,context,"JumpPrimary");var attack=(device,"battle","AttackPrimary");var edit=(gamepad?UnityInputProvider.CreateDefaultGamepadProfile():UnityInputProvider.CreateDefaultKeyboardProfile()).BeginEdit();
            Assert.IsTrue(edit.TryAssign(attack,second,out _));Assert.IsTrue(edit.TryAssign(jump,first,out _));var original=edit.Preview();InputBindingProfile saved=null;int writes=0;
            var go=new UnityEngine.GameObject("Outside559Edit",typeof(UnityEngine.RectTransform));try{
                var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),value=>{saved=value;writes++;return null;},gamepad);view.Open(original);
                typeof(Olca.Presentation.Field.GameplayKeyboardSettingsView).GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{reverse?jump:attack,reverse?second:first});
                Assert.AreEqual(0,writes);typeof(Olca.Presentation.Field.GameplayKeyboardSettingsView).GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual(1,writes);Assert.AreEqual(first,saved.Bindings[attack]);Assert.AreEqual(second,saved.Bindings[jump]);Assert.AreEqual(second,original.Bindings[attack]);Assert.AreEqual(first,original.Bindings[jump]);
                foreach(var pair in original.Bindings)if(pair.Key!=jump&&pair.Key!=attack)Assert.AreEqual(pair.Value,saved.Bindings[pair.Key],pair.Key.ToString());
                if(!gamepad){var prior=Keyboard.current;var keyboard=InputSystem.AddDevice<Keyboard>("Outside559VirtualKeyboard");try{using(var input=new UnityInputProvider()){Assert.IsTrue(input.TryRestoreKeyboardProfile(saved,out _));input.GamepadContext=()=>"outside";input.GamepadGameplayActive=()=>true;input.StartEventCapture();input.CaptureTimestamped();
                    foreach(var keys in new[]{new[]{Key.J},new[]{Key.K},new[]{Key.J,Key.K}}){InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));InputSystem.Update();var samples=input.CaptureTimestamped();Assert.IsTrue(samples.Any(x=>x.Input!=null&&x.Input.BasicAttackButtonDown==keys.Contains(Key.J)&&x.Input.JumpButtonDown==keys.Contains(Key.K)));InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();input.CaptureTimestamped();}
                }}finally{InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();InputSystem.RemoveDevice(keyboard);if(prior!=null&&prior.added)prior.MakeCurrent();}}
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [TestCase(false)] [TestCase(true)]
        public void 外界559の旧重複は読込取消と無関係保存で既定へ戻さない(bool gamepad)
        {
            string device=gamepad?"gamepad":"keyboard",context=gamepad?"outside":"exploration",same=gamepad?"LeftStick":"J";var jump=(device,context,"JumpPrimary");var attack=(device,"battle","AttackPrimary");var sentinel=gamepad?(device,"outside","InteractionPrimary"):(device,"exploration","DashPrimary");string sentinelKey=gamepad?"RightStick":"F12";
            var original=(gamepad?UnityInputProvider.CreateDefaultGamepadProfile():UnityInputProvider.CreateDefaultKeyboardProfile()).BeginEdit();Assert.IsTrue(original.TryAssign(jump,same,out _));Assert.IsTrue(original.TryAssign(attack,same,out _));Assert.IsTrue(original.TryAssign(sentinel,sentinelKey,out _));var duplicate=original.Preview();
            string directory=Path.Combine(Path.GetTempPath(),"outside559-legacy-"+Guid.NewGuid().ToString("N"));var go=new UnityEngine.GameObject("Outside559Legacy",typeof(UnityEngine.RectTransform));try{
                var store=gamepad?(GameplayBindingFileStore)new GamepadBindingFileStore(directory):new KeyboardBindingFileStore(directory);Assert.IsTrue(store.TrySave(duplicate,out _));var bytes=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryRead(out var loaded,out var error),error);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));Assert.AreEqual(same,loaded.Bindings[jump]);Assert.AreEqual(same,loaded.Bindings[attack]);Assert.AreEqual(sentinelKey,loaded.Bindings[sentinel]);
                int writes=0;var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),value=>{writes++;return store.TrySave(value,out var message)?null:message;},gamepad);view.Open(loaded);
                var unrelated=gamepad?(device,"exploration","DashPrimary"):(device,"battle","DownSecondary");string replacement=gamepad?"RightStick":"F11";var assign=typeof(Olca.Presentation.Field.GameplayKeyboardSettingsView).GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic);assign.Invoke(view,new object[]{unrelated,replacement});view.DiscardAndClose();Assert.AreEqual(0,writes);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));
                view.Open(loaded);assign.Invoke(view,new object[]{unrelated,replacement});typeof(Olca.Presentation.Field.GameplayKeyboardSettingsView).GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual(1,writes);Assert.IsTrue(store.TryRead(out var reread,out error),error);Assert.AreEqual(replacement,reread.Bindings[unrelated]);Assert.AreEqual(same,reread.Bindings[jump]);Assert.AreEqual(same,reread.Bindings[attack]);Assert.AreEqual(sentinelKey,reread.Bindings[sentinel]);
                // 利用者が重複している側を別の未使用キーへ明示変更した時だけ正常化する。
                view.Open(reread);assign.Invoke(view,new object[]{attack,gamepad?"West":"K"});typeof(Olca.Presentation.Field.GameplayKeyboardSettingsView).GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Assert.AreEqual(2,writes);Assert.IsTrue(store.TryRead(out var repaired,out error),error);Assert.AreEqual(gamepad?"West":"K",repaired.Bindings[attack]);Assert.AreEqual(same,repaired.Bindings[jump]);Assert.AreEqual(sentinelKey,repaired.Bindings[sentinel]);
            }finally{UnityEngine.Object.DestroyImmediate(go);if(Directory.Exists(directory))Directory.Delete(directory,true);}
        }
        [Test] public void 外界559の複数相手交換は不変拒否し既定Spaceの別場面共有は保つ()
        {
            var defaults=UnityInputProvider.CreateDefaultKeyboardProfile();Assert.AreEqual("Space",defaults.Bindings[("keyboard","exploration","JumpPrimary")]);Assert.AreEqual("Space",defaults.Bindings[("keyboard","battle","CardPrimary")]);Assert.IsFalse(defaults.Conflicts(("keyboard","exploration","JumpPrimary"),("keyboard","battle","CardPrimary")));
            var edit=defaults.BeginEdit();Assert.IsFalse(edit.TryAssign(("keyboard","battle","AttackPrimary"),"Space",out var error,UnityInputProvider.OutsideAttackJumpEditingConflict));StringAssert.Contains("複数",error);CollectionAssert.AreEquivalent(defaults.Bindings,edit.Draft);
        }
        // 実InputSystemの短押しを既存runtimeへ渡す。バッチ有無だけを変え、同じ論理時刻で比較する。
        private sealed class OutsideCardsInput529 : IDisposable
        {
            internal readonly OutsideExplorationSession World=new OutsideExplorationSession();
            private readonly UnityInputProvider input=new UnityInputProvider();private readonly OutsideExplorationRuntime runtime;
            private readonly OutsideExplorationSession.PresentationLease lease;private readonly object owner=new object();
            private readonly InputDevice device;private readonly Keyboard oldKeyboard;private readonly UnityLogicalLoop loop;
            private readonly long frequency=System.Diagnostics.Stopwatch.Frequency;private long now,anchor;private readonly double eventBase;private bool batch;
            private readonly BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            internal OutsideCardsInput529(bool pad,bool batched)
            {
                oldKeyboard=Keyboard.current;device=pad?(InputDevice)InputSystem.AddDevice<Gamepad>():InputSystem.AddDevice<Keyboard>();
                World.TryInitializePlayer(()=>new PlayerCharacter(100));World.EnableTrialCardPolish();var cards=new Olca.Application.Battle.SimpleCardFactory().CreateTrialInitialLoadout().Outside.ToArray();
                Assert.IsTrue(World.QueueSelectedDeck("input529",cards,cards.GroupBy(c=>(c.Id,c.ExceedLevel)).ToDictionary(g=>g.Key,g=>g.Count()),new SeededBattleRandom(341),out var error),error);
                lease=World.AttachPresentation();for(int n=0;n<90;n++)World.TickTraversal(1);World.TickTraversal(0);Assert.NotNull(World.Cards);
                input.GamepadContext=()=>"outside";input.GamepadGameplayActive=()=>true;input.StartEventCapture();runtime=new OutsideExplorationRuntime(World);runtime.Attach(owner,input);
                loop=(UnityLogicalLoop)typeof(OutsideExplorationRuntime).GetField("loop",flags).GetValue(runtime);now=anchor=System.Diagnostics.Stopwatch.GetTimestamp()+frequency*10;eventBase=UnityEngine.Time.realtimeSinceStartupAsDouble;
                typeof(UnityLogicalLoop).GetField("readTimestamp",flags).SetValue(loop,(Func<long>)(()=>now));typeof(UnityLogicalLoop).GetField("observed",flags).SetValue(loop,now);runtime.Pump(owner,true);input.CaptureTimestamped();typeof(UnityInputProvider).GetField("eventClockOffset",flags).SetValue(input,anchor/(double)frequency-eventBase);
                Step();Step();Assert.IsTrue((bool)typeof(OutsideExplorationRuntime).GetField("armed",flags).GetValue(runtime));batch=batched;
            }
            private void Queue(bool previous,bool next,bool use,long offset)
            {
                double time=eventBase+(now-anchor+offset)/(double)frequency;
                if(device is Gamepad pad){var state=new GamepadState{leftTrigger=previous?1:0,rightTrigger=next?1:0};if(use)state=state.WithButton(GamepadButton.North);InputSystem.QueueStateEvent(pad,state,time);}
                else{var keys=new List<Key>();if(previous)keys.Add(Key.Q);if(next)keys.Add(Key.E);if(use)keys.Add(Key.F);InputSystem.QueueStateEvent((Keyboard)device,new KeyboardState(keys.ToArray()),time);}
            }
            internal void Step(bool previous=false,bool next=false,bool use=false,bool release=false)
            {Queue(previous,next,use,1);if(release)Queue(false,false,false,2);now+=frequency/60+1;if(!batch)Flush();}
            internal void Flush(){InputSystem.Update();runtime.Pump(owner,true);}
            internal void Advance(int frames){Flush();for(int n=0;n<frames;n++){now+=frequency/60+1;runtime.Pump(owner,true);}}
            internal void Leave(bool pause)
            {Flush();if(pause){runtime.SetCovered(owner,true);GameplayPause.SetPaused(true);}runtime.Pump(owner,false);if(!pause)input.GamepadContext=()=>"battle";}
            internal void Reenter(bool pause)
            {InputSystem.Update();runtime.Pump(owner,false);if(!pause)input.GamepadContext=()=>"outside";if(pause){GameplayPause.SetPaused(false);GameplayPause.UpdateInputBarrier(false);GameplayPause.AdvanceLogicalFrame();GameplayPause.AdvanceLogicalFrame();runtime.SetCovered(owner,false);}runtime.Pump(owner,true);}
            internal string State()=>string.Join("|",World.Core.Frame,World.Cards.HandRevision,World.Cards.SelectedIndex,string.Join(",",World.Cards.Hand.Select(c=>c.Id)),World.Core.CardGauge.CurrentUnits,World.Player.CurrentHp,World.PendingAttack);
            public void Dispose(){runtime.Dispose();lease.Dispose();input.Dispose();InputSystem.RemoveDevice(device);if(oldKeyboard!=null&&oldKeyboard.added)oldKeyboard.MakeCurrent();World.Dispose();}
        }
        [TestCase(false,0)][TestCase(true,0)][TestCase(false,1)][TestCase(true,1)][TestCase(false,2)][TestCase(true,2)]
        [TestCase(false,3)][TestCase(true,3)][TestCase(false,4)][TestCase(true,4)][TestCase(false,5)][TestCase(true,5)]
        [TestCase(false,6)][TestCase(true,6)][TestCase(false,7)][TestCase(true,7)][TestCase(false,8)][TestCase(true,8)]
        public void 外界の純解放は新規使用を妨げず実選択と停止境界は入力バッチによらず守る(bool pad,int mode)
        {
            bool oldPause=GameplayPause.IsPaused;var flags=BindingFlags.Static|BindingFlags.NonPublic;var release=typeof(GameplayPause).GetField("awaitRelease",flags);var resume=typeof(GameplayPause).GetField("resumeFrames",flags);var oldRelease=release.GetValue(null);var oldResume=resume.GetValue(null);var results=new List<string>();
            try{foreach(bool batch in new[]{false,true}){GameplayPause.SetPaused(false);release.SetValue(null,false);resume.SetValue(null,0);
                using(var f=new OutsideCardsInput529(pad,batch)){
                    var cards=f.World.Cards;Assert.AreEqual("trial-spear-v1",cards.SelectedCard.Id);Assert.AreEqual("trial-air-shot-v1",cards.Hand[1].Id);long revision=cards.HandRevision;
                    if(mode<=3){f.Step(next:true);if(mode==0)f.Step(use:true,release:true);if(mode==1)f.Step();if(mode==2)f.Step(previous:true,use:true,release:true);if(mode==3){f.Step();f.Step(next:true,use:true,release:true);}}
                    if(mode==4){f.Step(previous:true);f.Step(previous:true,next:true);f.Step(previous:true,use:true);}
                    if(mode==5)f.Step(use:true,release:true);
                    if(mode==6)f.Step(use:true);
                    if(mode>=7){f.Leave(mode==7);f.Step(next:true,use:true);f.Reenter(mode==7);f.Advance(60);Assert.AreEqual(revision,cards.HandRevision,"停止/別画面中の操作は復帰へ漏れない");f.Step();f.Flush();f.Step(use:true,release:true);}
                    f.Advance(75);long consumed=mode==1||mode==2||mode==3?0:1;Assert.AreEqual(revision+consumed,cards.HandRevision,"純解放は切替ではない。新押下だけ一枚使用");Assert.AreEqual(27-consumed,cards.RemainingCount);
                    results.Add(f.State());
                    if(mode==0||mode==5||mode==6){f.Step();f.Flush();f.Step(use:true,release:true);f.Advance(75);Assert.AreEqual(revision+2,cards.HandRevision,"解放して押し直すと一度だけ再使用");}
                }
            }Assert.AreEqual(results[0],results[1],"同一時刻列の逐次入力とバッチ入力で結果を変えない");}
            finally{GameplayPause.SetPaused(oldPause);release.SetValue(null,oldRelease);resume.SetValue(null,oldResume);}
        }

        [TestCase(false)] [TestCase(true)] public void 外界方向sampleはPad中立待ちでも横levelだけ保持しaction遮断とDungeonを変えない(bool action)
        {
            var pad=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();var prior=UnityInputProvider.ActiveGamepadProfile;
            try{using(var input=new UnityInputProvider()){Assert.IsTrue(input.TryRestoreGamepadProfile(UnityInputProvider.CreateDefaultGamepadProfile(),out _));string context="outside";input.GamepadContext=()=>context;input.GamepadGameplayActive=()=>true;input.StartEventCapture();var state=new UnityEngine.InputSystem.LowLevel.GamepadState{leftStick=UnityEngine.Vector2.right};if(action)state=state.WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.South);UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,state);UnityEngine.InputSystem.InputSystem.Update();input.QueueSnapshot();var samples=input.CaptureTimestamped();var value=samples.Last(x=>x.Input!=null).Input;Assert.IsTrue(value.HasOutsideHorizontalSample);Assert.AreEqual(1,value.OutsideHorizontal);Assert.AreEqual(0,value.Horizontal,"通常Pad遮断は維持");Assert.IsFalse(value.JumpButton||value.JumpButtonDown,"snapshot保持で発火しない");context="battle";input.QueueSnapshot();value=input.CaptureTimestamped().Last(x=>x.Input!=null).Input;Assert.IsFalse(value.HasOutsideHorizontalSample,"Dungeonでは例外値を採用しない");Assert.AreEqual(0,value.Horizontal);}}
            finally{UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,new UnityEngine.InputSystem.LowLevel.GamepadState());UnityEngine.InputSystem.InputSystem.Update();UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);using(var input=new UnityInputProvider())Assert.IsTrue(input.TryRestoreGamepadProfile(prior,out _));}
        }
        [TestCase(false,0)] [TestCase(false,1)] [TestCase(false,2)] [TestCase(false,3)]
        [TestCase(true,0)] [TestCase(true,1)] [TestCase(true,2)] [TestCase(true,3)]
        public void 調べる独立行は既知の旧完全形式を元設定と保存bytesを変えず拡張する(bool gamepad,int mode)
        {
            var current=gamepad?UnityInputProvider.CreateDefaultGamepadProfile():UnityInputProvider.CreateDefaultKeyboardProfile();string device=gamepad?"gamepad":"keyboard";
            var old=current.Bindings.Where(p=>p.Key.Action!="InteractionPrimary"&&(mode<1||p.Key.Context!="outside"||p.Key.Action!="CardPrimary")&&(mode<2||p.Key.Context!="outside"||!p.Key.Action.StartsWith("Item",StringComparison.Ordinal))&&(mode<3||p.Key.Context!="outside"&&!(p.Key.Context=="exploration"&&p.Key.Action.StartsWith("Selection",StringComparison.Ordinal)))).ToDictionary(p=>p.Key,p=>p.Value);
            var before=old.ToArray();var migrated=UnityInputProvider.DecodeSelectionSlots(old,gamepad);CollectionAssert.AreEquivalent(before,old);foreach(var row in old)Assert.AreEqual(row.Value,migrated.Bindings[row.Key]);Assert.AreEqual(gamepad?"East":"Enter",migrated.Bindings[(device,"outside","InteractionPrimary")]);
            string dir=Path.Combine(Path.GetTempPath(),"inspect193-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
            try{var store=gamepad?(GameplayBindingFileStore)new GamepadBindingFileStore(dir):new KeyboardBindingFileStore(dir);var rows=old.Select(p=>"{\"Context\":\""+p.Key.Context+"\",\"Action\":\""+p.Key.Action+"\",\"Key\":"+(p.Value==null?"null":"\""+p.Value+"\"")+"}");File.WriteAllText(store.ActivePath,"{\"Version\":1,\"Device\":\""+device+"\",\"Slots\":["+string.Join(",",rows)+"]}");var bytes=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryRead(out var loaded,out var error),error);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));CollectionAssert.AreEquivalent(migrated.Bindings,loaded.Bindings);Assert.IsTrue(store.TrySave(loaded,out error),error);Assert.IsTrue(store.TryRead(out loaded,out error),error);CollectionAssert.AreEquivalent(migrated.Bindings,loaded.Bindings);}finally{Directory.Delete(dir,true);}
        }
        [TestCase(false)] [TestCase(true)] public void 旧調べる既定キーが既存操作に使用済みなら元割当を守り追加行だけ未割当にする(bool gamepad)
        {
            var defaults=gamepad?UnityInputProvider.CreateDefaultGamepadProfile():UnityInputProvider.CreateDefaultKeyboardProfile();string device=gamepad?"gamepad":"keyboard";var rows=defaults.Bindings.Where(p=>p.Key.Action!="InteractionPrimary").ToDictionary(p=>p.Key,p=>p.Value);var jump=(device,gamepad?"outside":"exploration","JumpPrimary");rows[jump]=gamepad?"East":"Enter";var old=rows.ToArray();var migrated=UnityInputProvider.DecodeSelectionSlots(rows,gamepad);foreach(var row in old)Assert.AreEqual(row.Value,migrated.Bindings[row.Key]);Assert.IsNull(migrated.Bindings[(device,"outside","InteractionPrimary")]);
        }
        [TestCase(false,false,false)] [TestCase(false,true,false)] [TestCase(true,false,false)] [TestCase(true,true,false)]
        [TestCase(false,false,true)] [TestCase(false,true,true)]
        public void 外界テンキーEnterは明示ジャンプ割当を互換調べるより優先し通常Enterと未割当互換を保つ(bool explicitJump,bool numpad,bool explicitInspect)
        {
            var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("OutsideEnterOwnership");
            try {using(var input=new UnityInputProvider()) {
                if(explicitJump){var edit=input.KeyboardProfile.BeginEdit();Assert.IsTrue(edit.TryAssign(("keyboard","exploration","JumpPrimary"),"NumpadEnter",out var error),error);Assert.IsTrue(input.TryRestoreKeyboardProfile(edit.Preview(),out error),error);}
                if(explicitInspect){var edit=input.KeyboardProfile.BeginEdit();Assert.IsTrue(edit.TryAssign(("keyboard","outside","InteractionPrimary"),"NumpadEnter",out var error),error);Assert.IsTrue(input.TryRestoreKeyboardProfile(edit.Preview(),out error),error);}
                input.GamepadContext=()=>"outside";input.GamepadGameplayActive=()=>true;input.StartEventCapture();
                void State(params UnityEngine.InputSystem.Key[] keys){UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(keys));UnityEngine.InputSystem.InputSystem.Update();}
                State();var owner=new object();Assert.IsFalse(input.OutsideInteractionPressed(owner));input.CaptureTimestamped();
                State(numpad?UnityEngine.InputSystem.Key.NumpadEnter:UnityEngine.InputSystem.Key.Enter);
                var events=input.CaptureTimestamped();bool jump=events.Any(e=>e.Input?.JumpButtonDown==true);bool inspect=input.OutsideInteractionPressed(owner);
                Assert.AreEqual(explicitJump&&numpad,jump,"timestamped jump edge");
                Assert.IsTrue(events.Any(e=>e.Input?.MenuConfirmButtonDown==true),"Enter系のUI確認edgeは維持");
                Assert.AreEqual(explicitInspect?numpad:!explicitJump||!numpad,inspect,"明示ジャンプのテンキーEnterでは調べるを発火しない");
                Assert.IsFalse(input.OutsideInteractionPressed(owner),"inspect edgeは一度だけ");
                State();input.CaptureTimestamped();
            }} finally {UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);}
        }

        [TestCase(false)] [TestCase(true)] public void 探索ジャンプと調べるは別押下で一回だけ受け付けDungeonのSpaceとメニュー取消を保持する(bool gamepad)
        {
            var device=gamepad?(UnityEngine.InputSystem.InputDevice)UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>():UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            try{using(var input=new UnityInputProvider()){
                string context="outside";input.GamepadContext=()=>context;input.GamepadGameplayActive=()=>true;input.StartEventCapture();
                void State(int mode){if(gamepad)UnityEngine.InputSystem.InputSystem.QueueStateEvent(device,new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(mode==1?UnityEngine.InputSystem.LowLevel.GamepadButton.South:UnityEngine.InputSystem.LowLevel.GamepadButton.East,mode!=0));else UnityEngine.InputSystem.InputSystem.QueueStateEvent(device,mode==0?new UnityEngine.InputSystem.LowLevel.KeyboardState():new UnityEngine.InputSystem.LowLevel.KeyboardState(mode==1?UnityEngine.InputSystem.Key.Space:UnityEngine.InputSystem.Key.Enter));UnityEngine.InputSystem.InputSystem.Update();}
                State(0);var owner=new object();Assert.IsFalse(input.OutsideInteractionPressed(owner));input.CaptureTimestamped();State(1);Assert.IsFalse(input.OutsideInteractionPressed(owner));Assert.IsTrue(input.CaptureTimestamped().Any(e=>e.Input?.JumpButtonDown==true));State(0);input.CaptureTimestamped();State(2);Assert.IsTrue(input.OutsideInteractionPressed(owner));Assert.IsFalse(input.OutsideInteractionPressed(owner));Assert.IsFalse(input.CaptureTimestamped().Any(e=>e.Input?.JumpButtonDown==true));State(2);Assert.IsFalse(input.OutsideInteractionPressed(owner));
                context="battle";State(0);input.CaptureTimestamped();State(1);Assert.IsFalse(input.OutsideInteractionPressed(owner));if(!gamepad)Assert.IsTrue(input.CaptureTimestamped().Any(e=>e.Input?.CardUseButtonDown==true));Assert.AreEqual("East",input.GamepadProfile.Bindings[("gamepad","menu","Cancel")]);Assert.AreEqual("RightShoulder",input.GamepadProfile.Bindings[("gamepad","battle","CardPrimary")]);State(0);
            }}finally{UnityEngine.InputSystem.InputSystem.RemoveDevice(device);}
        }

        [TestCase("South","A / ×")] [TestCase("East","B / ○")] [TestCase("West","X / □")] [TestCase("North","Y / △")]
        [TestCase("LeftShoulder","LB")] [TestCase(null,"未割当")] [TestCase("FuturePadButton","FuturePadButton")]
        public void パッド案内は実ボタンを併記し保存IDと既存の未割当未知値を維持する(string id,string label)
        {
            var profile=UnityInputProvider.CreateDefaultGamepadProfile();var before=profile.Bindings.ToDictionary(p=>p.Key,p=>p.Value);
            Assert.AreEqual(label,UnityInputProvider.GamepadBindingLabel(id));CollectionAssert.AreEquivalent(before,profile.Bindings);Assert.AreEqual("South",profile.Bindings[("gamepad","outside","JumpPrimary")]);
            var font=UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText");Assert.IsNotNull(font);foreach(char c in label.Where(c=>"×○□△".Contains(c)))Assert.IsTrue(font.HasCharacter(c),"MenuTextの欠字: "+c);
        }


        [TestCase(false,1920f)][TestCase(true,1920f)][TestCase(false,1662.77f)][TestCase(true,1662.77f)]
        public void 追加アイテムの最終設定行へfocusしても固定保存操作と重ならず列内へ追従する(bool gamepad,float width)
        {
            var host=new UnityEngine.GameObject("OwnedItem143Settings",typeof(UnityEngine.RectTransform));((UnityEngine.RectTransform)host.transform).sizeDelta=new UnityEngine.Vector2(width,1080);
            UnityEngine.Rect Area(UnityEngine.RectTransform r){var points=new UnityEngine.Vector3[4];r.GetWorldCorners(points);return UnityEngine.Rect.MinMaxRect(points.Min(x=>x.x),points.Min(x=>x.y),points.Max(x=>x.x),points.Max(x=>x.y));}
            try{var go=new UnityEngine.GameObject("Settings",typeof(UnityEngine.RectTransform));go.transform.SetParent(host.transform,false);var view=go.AddComponent<Olca.Presentation.Field.GameplayKeyboardSettingsView>();view.Initialize(UnityEngine.Resources.Load<UnityEngine.Font>("OlcaUI/MenuText"),_=>null,gamepad);view.Open(gamepad?UnityInputProvider.CreateDefaultGamepadProfile():UnityInputProvider.CreateDefaultKeyboardProfile());UnityEngine.Canvas.ForceUpdateCanvases();var scroll=go.GetComponentInChildren<UnityEngine.UI.ScrollRect>();Assert.NotNull(scroll);var save=go.GetComponentsInChildren<UnityEngine.UI.Button>().Single(x=>x.name=="SaveKeyboardSettings");Assert.IsFalse(save.transform.IsChildOf(scroll.content));Assert.IsFalse(Area((UnityEngine.RectTransform)save.transform).Overlaps(Area(scroll.viewport)));
                using(var menu=new MenuPadScope(()=>true)){menu.Bind(go.transform,"Bind_outside_ItemLeft",()=>{},scroll,directionScroll:false);UnityEngine.Canvas.ForceUpdateCanvases();Assert.AreEqual("Bind_outside_ItemLeft",menu.FocusName);foreach(string name in new[]{"Bind_outside_ItemLeft","Clear_outside_ItemLeft","Action_ItemLeft"}){var row=go.GetComponentsInChildren<UnityEngine.RectTransform>().Single(x=>x.name==name);Assert.IsTrue(row.IsChildOf(scroll.content));var rect=Area(row);var viewport=Area(scroll.viewport);Assert.GreaterOrEqual(rect.yMin,viewport.yMin-.01);Assert.LessOrEqual(rect.yMax,viewport.yMax+.01);Assert.IsFalse(rect.Overlaps(Area((UnityEngine.RectTransform)save.transform)));}}
            }finally{UnityEngine.Object.DestroyImmediate(host);}
        }
        [TestCase(false)] [TestCase(true)]
        public void フォーカス同期の保持入力は方向だけ維持し古い押下を破棄して解放後の再押下を受付する(bool syncBeforeCallback)
        {
            var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            using(var provider=new UnityInputProvider())try {
                provider.GamepadContext=()=>"outside";provider.GamepadGameplayActive=()=>true;provider.StartEventCapture();
                void Keys(params UnityEngine.InputSystem.Key[] keys){UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(keys));UnityEngine.InputSystem.InputSystem.Update();}
                Keys();provider.CaptureTimestamped();
                if(syncBeforeCallback)Keys(UnityEngine.InputSystem.Key.D,UnityEngine.InputSystem.Key.F,UnityEngine.InputSystem.Key.Space,UnityEngine.InputSystem.Key.LeftShift,UnityEngine.InputSystem.Key.Digit1);
                provider.ResetCapturedInput();
                Keys(UnityEngine.InputSystem.Key.D,UnityEngine.InputSystem.Key.F,UnityEngine.InputSystem.Key.Space,UnityEngine.InputSystem.Key.LeftShift,UnityEngine.InputSystem.Key.Digit1);
                var snapshot=provider.CaptureTimestamped().Single(v=>v.Input!=null).Input;
                Assert.AreEqual(1,snapshot.Horizontal);Assert.IsTrue(snapshot.JumpButton&&snapshot.DashButton);
                Assert.IsFalse(snapshot.CardUseButtonDown||snapshot.JumpButtonDown||snapshot.DashButtonDown);Assert.AreEqual(0,snapshot.OutsideItemDownMask);
                Keys(UnityEngine.InputSystem.Key.D,UnityEngine.InputSystem.Key.F,UnityEngine.InputSystem.Key.Space,UnityEngine.InputSystem.Key.LeftShift,UnityEngine.InputSystem.Key.Digit1);
                Assert.IsFalse(provider.CaptureTimestamped().Where(v=>v.Input!=null).Any(v=>v.Input.CardUseButtonDown||v.Input.JumpButtonDown||v.Input.DashButtonDown||v.Input.OutsideItemDownMask!=0));
                Keys();provider.CaptureTimestamped();Keys(UnityEngine.InputSystem.Key.F);Assert.IsTrue(provider.CaptureTimestamped().Any(v=>v.Input?.CardUseButtonDown==true));
            } finally {UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);}
        }
        [Test]
        public void 使用不能時に触れて保持したHUDは可能後の解放でも発火せず旧世代と二重clickも拒否する()
        {
            var go=new UnityEngine.GameObject("Item143Press");try{var guard=go.AddComponent<Olca.Presentation.Exploration.OutsideItemPressGuard>();bool available=false;guard.BeginAllowed=()=>available;var data=new UnityEngine.EventSystems.PointerEventData(null){pointerId=1,button=UnityEngine.EventSystems.PointerEventData.InputButton.Left};guard.OnPointerDown(data);available=true;guard.OnPointerUp(data);Assert.IsFalse(guard.Consume());guard.OnPointerDown(data);guard.OnPointerUp(data);Assert.IsTrue(guard.Consume());Assert.IsFalse(guard.Consume());guard.OnPointerDown(data);guard.Clear();guard.OnPointerUp(data);Assert.IsFalse(guard.Consume());}finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test]
        public void アイテム受理は状態frameを閉じてからでも麻痺最終frameの入力を早く受け付けない()
        {
            using(var world=new Olca.Core.Logic.Integration.OutsideExplorationSession()){world.TryInitializePlayer(()=>new PlayerCharacter(100));world.Player.ApplyParalysis(2);using(var lease=world.AttachPresentation()){for(int i=0;i<2;i++){world.Core.TickFrame(0);Assert.IsTrue(world.AdvancePlayerFrame(out var allowed));Assert.IsFalse(allowed);}Assert.IsFalse(world.CanPerformAttack,"状態frame終盤の解除で同frameのカード受付を早めない");world.Core.TickFrame(0);Assert.IsTrue(world.AdvancePlayerFrame(out var ready));Assert.IsTrue(ready);}}
        }
        [TestCase(false)][TestCase(true)]
        public void 旧設定のアイテム4枠だけを補完し競合は既存を優先して未割当にし原本を変更しない(bool gamepad)
        {
            var defaults=gamepad?UnityInputProvider.CreateDefaultGamepadProfile():UnityInputProvider.CreateDefaultKeyboardProfile();string device=gamepad?"gamepad":"keyboard";
            var old=defaults.Bindings.Where(p=>p.Key.Context!="outside"||(!p.Key.Action.StartsWith("Item",StringComparison.Ordinal)&&p.Key.Action!="CardPrimary")).ToDictionary(p=>p.Key,p=>p.Value);
            var occupied=gamepad?(device,"outside","WheelPrimary"):(device,"exploration","JumpPrimary");old[occupied]=gamepad?"DpadUp":"Digit1";var before=old.ToArray();var upgraded=UnityInputProvider.DecodeSelectionSlots(old,gamepad);
            CollectionAssert.AreEquivalent(before,old);foreach(var pair in old)Assert.AreEqual(pair.Value,upgraded.Bindings[pair.Key]);Assert.IsNull(upgraded.Bindings[(device,"outside","ItemUp")]);Assert.AreEqual(gamepad?"DpadRight":"Digit2",upgraded.Bindings[(device,"outside","ItemRight")]);
            var partial=upgraded.Bindings.ToDictionary(p=>p.Key,p=>p.Value);partial.Remove((device,"outside","ItemRight"));Assert.Throws<InvalidDataException>(()=>UnityInputProvider.DecodeSelectionSlots(partial,gamepad));
            string dir=Path.Combine(Path.GetTempPath(),"item143-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
            try{var store=gamepad?(GameplayBindingFileStore)new GamepadBindingFileStore(dir):new KeyboardBindingFileStore(dir);var rows=old.Select(p=>"{\"Context\":\""+p.Key.Context+"\",\"Action\":\""+p.Key.Action+"\",\"Key\":"+(p.Value==null?"null":"\""+p.Value+"\"")+"}");File.WriteAllText(store.ActivePath,"{\"Version\":1,\"Device\":\""+device+"\",\"Slots\":["+string.Join(",",rows)+"]}");var bytes=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(store.TryRead(out var loaded,out var error),error);CollectionAssert.AreEquivalent(upgraded.Bindings,loaded.Bindings);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));Assert.IsTrue(store.TrySave(loaded,out error),error);Assert.IsTrue(store.TryRead(out loaded,out error),error);CollectionAssert.AreEquivalent(upgraded.Bindings,loaded.Bindings);var edit=loaded.BeginEdit();Assert.IsTrue(edit.TryAssign((device,"outside","ItemUp"),gamepad?"West":"Digit5",out error),error);var rebound=edit.Apply();foreach(var pair in old)Assert.AreEqual(pair.Value,rebound.Bindings[pair.Key]);Assert.IsTrue(store.TrySave(rebound,out error),error);Assert.IsTrue(store.TryRead(out loaded,out error),error);CollectionAssert.AreEquivalent(rebound.Bindings,loaded.Bindings);}finally{Directory.Delete(dir,true);}
        }
        [TestCase(false,0,false)][TestCase(false,1,false)][TestCase(false,2,false)][TestCase(false,3,false)][TestCase(true,0,false)][TestCase(true,1,false)][TestCase(true,2,false)][TestCase(true,3,false)]
        [TestCase(false,0,true)][TestCase(true,0,true)]
        public void アイテム押下は外界で一回だけ受付し保持とポーズ中を予約せずDungeonの移動を変えない(bool gamepad,int slot,bool rebound)
        {
            var original=UnityInputProvider.ActiveGamepadProfile;var device=gamepad?(UnityEngine.InputSystem.InputDevice)UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>():UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();var provider=new UnityInputProvider();string context="outside";
            var key=rebound?UnityEngine.InputSystem.Key.Digit5:new[]{UnityEngine.InputSystem.Key.Digit1,UnityEngine.InputSystem.Key.Digit2,UnityEngine.InputSystem.Key.Digit3,UnityEngine.InputSystem.Key.Digit4}[slot];var button=rebound?UnityEngine.InputSystem.LowLevel.GamepadButton.West:new[]{UnityEngine.InputSystem.LowLevel.GamepadButton.DpadUp,UnityEngine.InputSystem.LowLevel.GamepadButton.DpadRight,UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown,UnityEngine.InputSystem.LowLevel.GamepadButton.DpadLeft}[slot];
            if(rebound){var edit=(gamepad?provider.GamepadProfile:provider.KeyboardProfile).BeginEdit();Assert.IsTrue(edit.TryAssign((gamepad?"gamepad":"keyboard","outside",UnityInputProvider.OutsideItemAction(slot)),gamepad?"West":"Digit5",out var error),error);var profile=edit.Apply();Assert.IsTrue(gamepad?provider.TryRestoreGamepadProfile(profile,out error):provider.TryRestoreKeyboardProfile(profile,out error),error);}
            void Send(bool down){if(device is UnityEngine.InputSystem.Gamepad pad){var state=new UnityEngine.InputSystem.LowLevel.GamepadState();if(down)state=state.WithButton(button);UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,state);}else UnityEngine.InputSystem.InputSystem.QueueStateEvent((UnityEngine.InputSystem.Keyboard)device,down?new UnityEngine.InputSystem.LowLevel.KeyboardState(key):new UnityEngine.InputSystem.LowLevel.KeyboardState());UnityEngine.InputSystem.InputSystem.Update();}
            int Mask()=>provider.CaptureTimestamped().Where(v=>v.Input!=null).Aggregate(0,(v,x)=>v|x.Input.OutsideItemDownMask);
            try{GameplayPause.SetPaused(false);GameplayPause.UpdateInputBarrier(false);GameplayPause.AdvanceLogicalFrame();GameplayPause.AdvanceLogicalFrame();provider.GamepadContext=()=>context;provider.GamepadGameplayActive=()=>true;provider.StartEventCapture();Send(false);provider.CaptureTimestamped();Send(true);Assert.AreEqual(1<<slot,Mask());Send(true);Assert.AreEqual(0,Mask());provider.QueueSnapshot();Assert.AreEqual(0,Mask());Send(false);Mask();Send(true);Assert.AreEqual(1<<slot,Mask());Send(false);Mask();GameplayPause.SetPaused(true);Send(true);Assert.AreEqual(0,Mask());GameplayPause.SetPaused(false);GameplayPause.UpdateInputBarrier(false);GameplayPause.AdvanceLogicalFrame();GameplayPause.AdvanceLogicalFrame();Send(true);Assert.AreEqual(0,Mask());Send(false);Mask();context="battle";Send(true);Assert.AreEqual(0,Mask());}
            finally{provider.Dispose();UnityEngine.InputSystem.InputSystem.RemoveDevice(device);using(var restore=new UnityInputProvider())Assert.IsTrue(restore.TryRestoreGamepadProfile(original,out _));GameplayPause.SetPaused(false);GameplayPause.UpdateInputBarrier(false);GameplayPause.AdvanceLogicalFrame();GameplayPause.AdvanceLogicalFrame();}
        }
        [Test]
        public void 同じ論理frameのアイテム押下を合流し次frameの保持にエッジを残さない()
        {
            var queue=new Olca.Core.Logic.Integration.LogicalInputQueue();queue.Enqueue(1,new Olca.Core.Logic.Integration.LogicalInput{OutsideItemDownMask=1});queue.Enqueue(1,new Olca.Core.Logic.Integration.LogicalInput{OutsideItemDownMask=4});Assert.AreEqual(5,queue.Take(1).OutsideItemDownMask);Assert.AreEqual(0,queue.Take(2).OutsideItemDownMask);
        }
        [Test]
        public void 外界の保存I_O時間は加算せず既得論理frameを保持しDetachで未受理使用を破棄する()
        {
            GameplayPause.SetPaused(false);GameplayPause.UpdateInputBarrier(false);GameplayPause.AdvanceLogicalFrame();GameplayPause.AdvanceLogicalFrame();
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;using(var world=new Olca.Core.Logic.Integration.OutsideExplorationSession())using(var input=new UnityInputProvider())using(var runtime=new Olca.Application.Management.OutsideExplorationRuntime(world)){
                world.TryInitializePlayer(()=>new PlayerCharacter(100));using(var lease=world.AttachPresentation()){
                    var owner=new object();long now=0;int calls=0;runtime.Attach(owner,input,slot=>{calls++;now+=System.Diagnostics.Stopwatch.Frequency*2;});var loop=(UnityLogicalLoop)typeof(Olca.Application.Management.OutsideExplorationRuntime).GetField("loop",flags).GetValue(runtime);typeof(UnityLogicalLoop).GetField("readTimestamp",flags).SetValue(loop,(Func<long>)(()=>now));typeof(UnityLogicalLoop).GetField("observed",flags).SetValue(loop,0L);loop.StartNewTimeline();runtime.Pump(owner,true);input.CaptureTimestamped();
                    var events=(List<TimestampedLogicalInput>)typeof(UnityInputProvider).GetField("events",flags).GetValue(input);events.Add(new TimestampedLogicalInput(now,new Olca.Core.Logic.Integration.LogicalInput{HasInputSample=true,AnyKey=false}));now+=System.Diagnostics.Stopwatch.Frequency/60+1;runtime.Pump(owner,true);long before=loop.Clock.Frame;Assert.Greater(before,0,"検証時計の起点を明示する");
                    events.Add(new TimestampedLogicalInput(now,new Olca.Core.Logic.Integration.LogicalInput{HasInputSample=true,AnyKey=true,OutsideItemDownMask=1}));now+=System.Diagnostics.Stopwatch.Frequency*3;runtime.Pump(owner,true);Assert.AreEqual(1,calls);Assert.AreEqual(before+180,loop.Clock.Frame+loop.Clock.PendingFrames);runtime.Pump(owner,true);Assert.AreEqual(1,calls);
                    events.Add(new TimestampedLogicalInput(now,new Olca.Core.Logic.Integration.LogicalInput{HasInputSample=true,OutsideItemDownMask=1}));runtime.Detach(owner);Assert.IsNull(typeof(Olca.Application.Management.OutsideExplorationRuntime).GetField("itemUse",flags).GetValue(runtime));runtime.Attach(owner,input,slot=>calls++);runtime.Pump(owner,true);Assert.AreEqual(1,calls);
                }
            }
        }
        [TestCase(0)][TestCase(1)][TestCase(2)] public void 旧地形欄の欠落null空配列は読込だけで変更せず訪問時に追加する(int form)
        {
            string dir=Path.Combine(Path.GetTempPath(),"outside-map-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
            try{var p=InventoryProfile();p.OutsideMapReveals=form==2?Array.Empty<OutsideMapRevealData>():null;var json=System.Text.Encoding.UTF8.GetString(Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(p));if(form==0)json=json.Replace("\"OutsideMapReveals\":null,","");var raw=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(new LegacySupplyEnvelope{Version=1,Payload=json,Sha256=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Hash(System.Text.Encoding.UTF8.GetBytes(json))});var store=new ClearReturnFileStore(dir);File.WriteAllBytes(store.ActivePath,raw);var save=new ClearReturnSession(store);Assert.IsTrue(save.Ready,save.Error);CollectionAssert.AreEqual(raw,File.ReadAllBytes(store.ActivePath));Assert.IsTrue(save.TryRecordOutsideMapVisits(new[]{new OutsideMapRevealData{MapId=Olca.Core.Logic.Integration.OutsideMapRevealTrial.HomeMapId,Cells=new[]{new OutsideMapCellData{X=2,Y=0}}}},out var error),error);var saved=File.ReadAllBytes(store.ActivePath);var cold=new ClearReturnSession(new ClearReturnFileStore(dir));Assert.AreEqual(2,cold.Snapshot.OutsideMapReveals.Single().Cells.Single().X);CollectionAssert.AreEqual(saved,File.ReadAllBytes(store.ActivePath));
            }finally{Directory.Delete(dir,true);}
        }
        [TestCase(false)][TestCase(true)] public void マップ入手は置換前失敗なら未開示で置換後例外なら一度だけ確定する(bool after)
        {
            string dir=Path.Combine(Path.GetTempPath(),"map-item-fault-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
            try{var io=new ReplaceFault();var store=new ClearReturnFileStore(dir,io);var original=InventoryProfile();File.WriteAllBytes(store.ActivePath,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(original));var before=File.ReadAllBytes(store.ActivePath);var save=new ClearReturnSession(store);string id=Olca.Core.Logic.Integration.OutsideMapRevealTrial.HomeMapId;io.Fail=true;io.After=after;Assert.AreEqual(after,save.TryAcquireTrialOutsideMapItem(id,out _));Assert.IsFalse(save.HasPendingSave);Assert.IsNull(save.Error);Assert.AreEqual(after,save.HasOutsideMapItem(id));if(!after){CollectionAssert.AreEqual(before,File.ReadAllBytes(store.ActivePath));io.Fail=false;Assert.IsTrue(save.TryAcquireTrialOutsideMapItem(id,out var error),error);}var done=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(save.TryAcquireTrialOutsideMapItem(id,out _));CollectionAssert.AreEqual(done,File.ReadAllBytes(store.ActivePath));var cold=new ClearReturnSession(new ClearReturnFileStore(dir));Assert.IsTrue(cold.HasOutsideMapItem(id));Assert.AreEqual(1,cold.Snapshot.Revision);var actual=cold.Snapshot;actual.OutsideItemRevealedMaps=original.OutsideItemRevealedMaps;actual.Revision=original.Revision;actual.CommitId=original.CommitId;CollectionAssert.AreEqual(Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(original),Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(actual));}
            finally{Directory.Delete(dir,true);}
        }
        [TestCase(0)][TestCase(1)][TestCase(2)] public void 旧マップ入手欄は省略null空配列を読込だけで変更せず取得時だけ保存する(int form)
        {
            string dir=Path.Combine(Path.GetTempPath(),"map-item-old-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
            try{var p=InventoryProfile();p.OutsideItemRevealedMaps=form==2?Array.Empty<string>():null;var json=System.Text.Encoding.UTF8.GetString(Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(p));if(form==0){StringAssert.Contains("\"OutsideItemRevealedMaps\":null,",json);json=json.Replace("\"OutsideItemRevealedMaps\":null,","");}var raw=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(new LegacySupplyEnvelope{Version=1,Payload=json,Sha256=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Hash(System.Text.Encoding.UTF8.GetBytes(json))});var store=new ClearReturnFileStore(dir);File.WriteAllBytes(store.ActivePath,raw);var save=new ClearReturnSession(store);Assert.IsTrue(save.Ready,save.Error);Assert.IsFalse(save.HasOutsideMapItem(Olca.Core.Logic.Integration.OutsideMapRevealTrial.HomeMapId));CollectionAssert.AreEqual(raw,File.ReadAllBytes(store.ActivePath));Assert.IsTrue(save.TryAcquireTrialOutsideMapItem(Olca.Core.Logic.Integration.OutsideMapRevealTrial.HomeMapId,out _));var saved=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(new ClearReturnSession(new ClearReturnFileStore(dir)).HasOutsideMapItem(Olca.Core.Logic.Integration.OutsideMapRevealTrial.HomeMapId));CollectionAssert.AreEqual(saved,File.ReadAllBytes(store.ActivePath));}
            finally{Directory.Delete(dir,true);}
        }
        [Test] public void 新規開始はマップ入手を引き継がず元進行の読取では消さない()
        {string dir=Path.Combine(Path.GetTempPath(),"map-item-new-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);try{var store=new ClearReturnFileStore(dir);File.WriteAllBytes(store.ActivePath,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(InventoryProfile()));var save=new ClearReturnSession(store);Assert.IsTrue(save.TryAcquireTrialOutsideMapItem(Olca.Core.Logic.Integration.OutsideMapRevealTrial.HomeMapId,out _));Assert.IsTrue(save.StartNewGame(save.Snapshot.Revision,new Olca.Application.Battle.SimpleCardFactory().CreateStarterDeck().GetAllCards().ToArray()),save.Error);Assert.IsNull(save.Snapshot.OutsideItemRevealedMaps);Assert.IsFalse(new ClearReturnSession(new ClearReturnFileStore(dir)).HasOutsideMapItem(Olca.Core.Logic.Integration.OutsideMapRevealTrial.HomeMapId));}finally{Directory.Delete(dir,true);}}
        [TestCase(false)][TestCase(true)] public void 訪問記録だけの保存は失敗で一般Pendingを作らず再試行と既知の無書込を守る(bool after)
        {
            string dir=Path.Combine(Path.GetTempPath(),"outside-visit-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
            try{var io=new ReplaceFault();var store=new ClearReturnFileStore(dir,io);File.WriteAllBytes(store.ActivePath,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(InventoryProfile()));var before=File.ReadAllBytes(store.ActivePath);var session=new ClearReturnSession(store);var profile=session.Snapshot;string id=Olca.Core.Logic.Integration.OutsideTrialRoute.RecoveryPointId;
                Assert.IsFalse(session.TryDiscoverOutsideRecoveryPoint("unknown",out _));CollectionAssert.AreEqual(before,File.ReadAllBytes(store.ActivePath));
                io.Fail=true;io.After=after;Assert.AreEqual(after,session.TryDiscoverOutsideRecoveryPoint(id,out _));Assert.IsFalse(session.HasPendingSave);Assert.IsNull(session.Error);Assert.AreEqual(after,session.IsOutsideRecoveryPointDiscovered(id));
                if(!after){CollectionAssert.AreEqual(before,File.ReadAllBytes(store.ActivePath));io.Fail=false;Assert.IsTrue(session.TryDiscoverOutsideRecoveryPoint(id,out var error),error);}
                Assert.AreEqual(1,session.Snapshot.Revision);var saved=File.ReadAllBytes(store.ActivePath);io.Fail=true;io.After=false;Assert.IsTrue(session.TryDiscoverOutsideRecoveryPoint(id,out _));CollectionAssert.AreEqual(saved,File.ReadAllBytes(store.ActivePath));
                var copy=session.Snapshot;copy.OutsideDiscoveredRecoveryPoints[0]="edited";Assert.IsTrue(session.IsOutsideRecoveryPointDiscovered(id));
                var actual=session.Snapshot;actual.OutsideDiscoveredRecoveryPoints=null;actual.Revision=profile.Revision;actual.CommitId=profile.CommitId;CollectionAssert.AreEqual(Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(profile),Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(actual));
                var cold=new ClearReturnSession(new ClearReturnFileStore(dir));Assert.IsTrue(cold.IsOutsideRecoveryPointDiscovered(id));CollectionAssert.AreEqual(saved,File.ReadAllBytes(store.ActivePath));
            }finally{Directory.Delete(dir,true);}
        }
        [TestCase(0)][TestCase(1)][TestCase(2)] public void 旧訪問欄の欠落null空配列を推測せず正規保存と再起動を保つ(int form)
        {
            string dir=Path.Combine(Path.GetTempPath(),"outside-visit-old-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
            try{var p=InventoryProfile();p.OutsideRecoveryPointId=Olca.Core.Logic.Integration.OutsideTrialRoute.RecoveryPointId;p.OutsideDiscoveredRecoveryPoints=form==2?Array.Empty<string>():null;var json=System.Text.Encoding.UTF8.GetString(Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(p));if(form==0){StringAssert.Contains("\"OutsideDiscoveredRecoveryPoints\":null,",json);json=json.Replace("\"OutsideDiscoveredRecoveryPoints\":null,","");}var raw=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(new LegacySupplyEnvelope{Version=1,Payload=json,Sha256=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Hash(System.Text.Encoding.UTF8.GetBytes(json))});var store=new ClearReturnFileStore(dir);File.WriteAllBytes(store.ActivePath,raw);var session=new ClearReturnSession(store);Assert.IsTrue(session.Ready,session.Error);Assert.IsFalse(session.IsOutsideRecoveryPointDiscovered(p.OutsideRecoveryPointId));CollectionAssert.AreEqual(raw,File.ReadAllBytes(store.ActivePath));Assert.IsTrue(session.TryDiscoverOutsideRecoveryPoint(p.OutsideRecoveryPointId,out var error),error);var saved=File.ReadAllBytes(store.ActivePath);Assert.AreNotEqual(Convert.ToBase64String(raw),Convert.ToBase64String(saved));Assert.IsTrue(new ClearReturnSession(new ClearReturnFileStore(dir)).IsOutsideRecoveryPointDiscovered(p.OutsideRecoveryPointId));CollectionAssert.AreEqual(saved,File.ReadAllBytes(store.ActivePath));}
            finally{Directory.Delete(dir,true);}
        }
        [TestCase(0)][TestCase(1)][TestCase(2)] public void 訪問済み地点の空白null要素と重複は拒否する(int invalid)
        {var p=InventoryProfile();p.OutsideDiscoveredRecoveryPoints=invalid==0?new[]{" "}:invalid==1?new string[]{null}:new[]{"same","same"};Assert.Throws<ArgumentException>(()=>ClearReturnProfile.Validate(p));}
        [Test] public void 訪問記録は新規開始の新世代へ持ち越さない()
        {
            string dir=Path.Combine(Path.GetTempPath(),"outside-visit-new-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
            try{var store=new ClearReturnFileStore(dir);File.WriteAllBytes(store.ActivePath,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(InventoryProfile()));var save=new ClearReturnSession(store);string id=Olca.Core.Logic.Integration.OutsideTrialRoute.RecoveryPointId;Assert.IsTrue(save.TryDiscoverOutsideRecoveryPoint(id,out _));Assert.IsTrue(save.StartNewGame(save.Snapshot.Revision,new Olca.Application.Battle.SimpleCardFactory().CreateStarterDeck().GetAllCards().ToArray()),save.Error);Assert.IsFalse(save.IsOutsideRecoveryPointDiscovered(id));Assert.IsNull(save.Snapshot.OutsideDiscoveredRecoveryPoints);Assert.IsFalse(new ClearReturnSession(new ClearReturnFileStore(dir)).IsOutsideRecoveryPointDiscovered(id));}
            finally{Directory.Delete(dir,true);}
        }
        [TestCase(false)][TestCase(true)] public void 外界復帰地点は同じ保存計画を再試行し再起動読取と旧欄を保全する(bool after)
        {
            string dir=Path.Combine(Path.GetTempPath(),"outside-recovery-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
            try{var io=new ReplaceFault();var store=new ClearReturnFileStore(dir,io);File.WriteAllBytes(store.ActivePath,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(InventoryProfile()));var before=File.ReadAllBytes(store.ActivePath);var session=new ClearReturnSession(store);Assert.IsNull(session.Snapshot.OutsideRecoveryPointId);CollectionAssert.AreEqual(before,File.ReadAllBytes(store.ActivePath));Assert.IsFalse(session.TrySaveOutsideRecoveryPoint("unknown"));CollectionAssert.AreEqual(before,File.ReadAllBytes(store.ActivePath));io.Fail=true;io.After=after;Assert.AreEqual(after,session.TrySaveOutsideRecoveryPoint(Olca.Core.Logic.Integration.OutsideTrialRoute.RecoveryPointId));Assert.AreEqual(after,session.IsOutsideRecoveryPointDiscovered(Olca.Core.Logic.Integration.OutsideTrialRoute.RecoveryPointId));if(!after){Assert.IsNull(session.Snapshot.OutsideRecoveryPointId);CollectionAssert.AreEqual(before,File.ReadAllBytes(store.ActivePath));Assert.IsTrue(session.HasPendingSave);}io.Fail=false;Assert.IsTrue(session.Retry(),session.Error);Assert.AreEqual(1,session.Snapshot.Revision);Assert.IsTrue(session.IsOutsideRecoveryPointDiscovered(Olca.Core.Logic.Integration.OutsideTrialRoute.RecoveryPointId));var confirmed=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(session.Retry());CollectionAssert.AreEqual(confirmed,File.ReadAllBytes(store.ActivePath));var loaded=new ClearReturnSession(new ClearReturnFileStore(dir));Assert.AreEqual(Olca.Core.Logic.Integration.OutsideTrialRoute.RecoveryPointId,loaded.Snapshot.OutsideRecoveryPointId);Assert.AreEqual(99,loaded.OutsideInventorySnapshot.Currency);Assert.AreEqual(3,loaded.Snapshot.Tokens);Assert.AreEqual(3,loaded.OutsideInventorySnapshot.Items[0].Count);CollectionAssert.AreEqual(confirmed,File.ReadAllBytes(store.ActivePath));}finally{Directory.Delete(dir,true);}
        }
        [TestCase(false,false,false,false)]
        [TestCase(false,false,false,true)]
        [TestCase(false,false,true,false)]
        [TestCase(false,false,true,true)]
        [TestCase(false,true,false,false)]
        [TestCase(false,true,false,true)]
        [TestCase(false,true,true,false)]
        [TestCase(false,true,true,true)]
        [TestCase(true,false,false,false)]
        [TestCase(true,false,false,true)]
        [TestCase(true,false,true,false)]
        [TestCase(true,false,true,true)]
        [TestCase(true,true,false,false)]
        [TestCase(true,true,false,true)]
        [TestCase(true,true,true,false)]
        [TestCase(true,true,true,true)]
        public void 初回三状態の入場保存は失敗再試行とcoldで同じ計画と耐性適用済み時計を保持する(bool active,bool carry,bool after,bool retry)
        {
            string dir=Path.Combine(Path.GetTempPath(),"outside-entry281-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
            try{
                var io=new ReplaceFault();var file=new ClearReturnFileStore(dir,io);var profile=InventoryProfile();profile.ClearedDungeons=retry?new[]{"entry135"}:Array.Empty<string>();File.WriteAllBytes(file.ActivePath,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(profile));var before=File.ReadAllBytes(file.ActivePath);var progress=new ClearReturnSession(file);
                var resist=new TimedStatusResistances(paralyze:50,confusion:25,blind:20);var actor=new PlayerCharacter(100,statusResistances:resist);actor.SetHp(37);actor.ApplyPoison("entry281",new StatusEffect(StatusEffectType.Poison,60000,1),600);actor.ApplyParalysis(120,carry);actor.ApplyConfusion(120,carryAcrossBattles:carry);actor.ApplyBlindness(120,carryAcrossBattles:carry);
                using(var outside=new Olca.Core.Logic.Integration.OutsideExplorationSession()){
                    outside.TryInitializePlayer(()=>actor);if(active)using(var lease=outside.AttachPresentation()){outside.Core.TickFrame(0);outside.AdvancePlayerFrame();}
                    var raw=actor.CaptureTimedAilments();var actorBefore=OutsidePlayerSaveData.Capture(actor);actorBefore.Id="11111111111111111111111111111111";
                    // 通常入口と同じ初回/再挑戦の捕捉を使う。
                    var entry=OutsideDepartureVitals.Capture(actor,retry);var target=new PlayerCharacter(100,statusResistances:resist);entry.ApplyToStart(target);var start=Entry135Start(target,out var defs);entry.Runtime=outside.CaptureRuntime(defs);var frozen=entry.Copy();string run=start.RunId;
                    io.Fail=true;io.After=after;Assert.AreEqual(after,progress.PrepareNextDeparture(start,defs.MapHash,entry,"entry135"),progress.Error);
                    if(!after){CollectionAssert.AreEqual(before,File.ReadAllBytes(file.ActivePath));Assert.IsNull(progress.Snapshot.NextDeparture);Assert.IsTrue(progress.HasPendingSave);}
                    var coldBeforeRetry=new ClearReturnSession(new ClearReturnFileStore(dir));Assert.IsTrue(coldBeforeRetry.Ready,coldBeforeRetry.Error);Assert.AreEqual(after,coldBeforeRetry.Snapshot.NextDeparture!=null);
                    entry.Hp=2;entry.TimedAilments.Confusion.PendingFrames=999;entry.Runtime.Core.Frame+=99;io.Fail=false;
                    Assert.IsTrue(progress.Retry(),progress.Error);var bytes=File.ReadAllBytes(file.ActivePath);var loaded=new ClearReturnSession(new ClearReturnFileStore(dir));var plan=loaded.Snapshot.NextDeparture;Assert.AreEqual(run,plan.Start.RunId);Assert.AreEqual(1,loaded.Snapshot.Revision);Assert.AreEqual(37,plan.OutsideEntry.Hp);Assert.IsTrue(PlayerTimedAilmentsDto.Same(raw,plan.OutsideEntry.TimedAilments));Assert.AreEqual(frozen.Runtime.Key(),plan.OutsideEntry.Runtime.Key());
                    Assert.IsTrue(Olca.Core.Logic.Dungeon.CheckpointCodec.TryRestore(plan.Start,defs,out var restored,out var error),error);Assert.IsTrue(PlayerTimedAilmentsDto.Same(retry?null:raw,restored.Player.CaptureTimedAilments()));Assert.AreEqual(retry?100:37,restored.Player.CurrentHp);Assert.AreEqual(retry?0:1,restored.Player.CapturePoisons().Length);
                    Assert.IsTrue(loaded.PrepareNextDeparture(start,defs.MapHash,frozen,"entry135"));Assert.IsTrue(progress.Retry());CollectionAssert.AreEqual(bytes,File.ReadAllBytes(file.ActivePath));Assert.AreEqual(99,loaded.OutsideInventorySnapshot.Currency);Assert.AreEqual(3,loaded.Snapshot.Tokens);
                    var actorAfter=OutsidePlayerSaveData.Capture(actor);actorAfter.Id=actorBefore.Id;CollectionAssert.AreEqual(Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(actorBefore),Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(actorAfter));
                    var poisonBeforeTick=restored.Player.CapturePoisons().SingleOrDefault();var game=new Olca.Core.Logic.Integration.DungeonBattleManager(restored.Map,restored.Player,restored.Deck,new Olca.Tests.Mocks.MockRandomProvider(),new Olca.Tests.Mocks.MockLogger(),restoration:restored);game.Dungeon.TickFrame();if(retry){Assert.IsNull(game.Dungeon.Player.CaptureTimedAilments());Assert.Greater(game.Dungeon.PlayerPosition,0);}else{var first=game.Dungeon.Player.CaptureTimedAilments();Assert.AreEqual((active?raw.Paralysis.RemainingUnits:raw.Paralysis.PendingFrames.Value*50L)-50,first.Paralysis.RemainingUnits);Assert.AreEqual(carry,first.Paralysis.CarryAcrossBattles);Assert.IsFalse(first.Paralysis.InterruptPending);Assert.AreEqual((active?raw.Confusion.RemainingUnits:raw.Confusion.PendingFrames.Value*50L)-50,first.Confusion.RemainingUnits);Assert.AreEqual((active?raw.Blindness.RemainingUnits:raw.Blindness.PendingFrames.Value*50L)-50,first.Blindness.RemainingUnits);Assert.AreEqual(carry,first.Confusion.CarryAcrossBattles);Assert.AreEqual(carry,first.Blindness.CarryAcrossBattles);var poison=game.Dungeon.Player.CapturePoisons().Single();Assert.AreEqual(poisonBeforeTick.RemainingUnits-50,poison.RemainingUnits);Assert.AreEqual(poisonBeforeTick.NextDamageUnits-50,poison.NextDamageUnits);Assert.AreEqual(0,game.Dungeon.PlayerPosition);}
                }
            }finally{Directory.Delete(dir,true);}
        }
        private static Olca.Core.Domain.CheckpointDto Entry135Start(PlayerCharacter player,out Olca.Core.Logic.Dungeon.CheckpointDefinitions definitions)
        {
            var map=DungeonConfig.CreateTestDungeon(6,1,2);definitions=new Olca.Core.Logic.Dungeon.CheckpointDefinitions("entry135",map);var session=new Olca.Core.Logic.Dungeon.DungeonCheckpointSession(definitions,new Olca.Core.Logic.Dungeon.MemoryCheckpointStore(definitions));
            var factory=new Olca.Application.Management.DungeonCoreFactory(new Olca.Tests.Mocks.MockRandomProvider(),new Olca.Tests.Mocks.MockLogger(),()=>new Olca.Application.Battle.SimpleCardFactory());factory.CreatePreview(map,player,new Deck(),session);return session.Store.Read();
        }
        [TestCase(false,false)][TestCase(false,true)][TestCase(true,false)][TestCase(true,true)] public void 外界入場HPと毒は出撃計画と同時保存し再試行と再起動でも区分を再判定しない(bool retry,bool after)
        {
            string dir=Path.Combine(Path.GetTempPath(),"outside-departure-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
            try{var io=new ReplaceFault();var store=new ClearReturnFileStore(dir,io);var profile=InventoryProfile();profile.ClearedDungeons=retry?new[]{"entry135"}:Array.Empty<string>();File.WriteAllBytes(store.ActivePath,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(profile));var before=File.ReadAllBytes(store.ActivePath);var progress=new ClearReturnSession(store);var actor=new PlayerCharacter(100);actor.SetHp(37);actor.ApplyPoison("entry",new StatusEffect(StatusEffectType.Poison,60000,1),600);using(var outside=new Olca.Core.Logic.Integration.OutsideExplorationSession()){outside.TryInitializePlayer(()=>actor);using(var lease=outside.AttachPresentation()){for(int i=0;i<7;i++){outside.Core.TickFrame(0);outside.AdvancePlayerFrame();}}}var entry=OutsideDepartureVitals.Capture(actor,retry);actor.ApplyParalysis(17);actor.ApplyConfusion(19);actor.ApplyBlindness(23);entry.TimedAilments=actor.CaptureTimedAilments();entry.Template.Player.TimedAilments=entry.TimedAilments?.Copy();Assert.Less(entry.Poisons[0].NextDamageUnits,entry.Poisons[0].IntervalFrames*50L);var target=new PlayerCharacter(100);entry.ApplyToStart(target);var start=Entry135Start(target,out var defs);Assert.AreNotEqual("entry135",defs.MapHash);string run=start.RunId;io.Fail=true;io.After=after;Assert.AreEqual(after,progress.PrepareNextDeparture(start,defs.MapHash,entry,"entry135"),progress.Error);if(!after){CollectionAssert.AreEqual(before,File.ReadAllBytes(store.ActivePath));Assert.IsNull(progress.Snapshot.NextDeparture);Assert.IsTrue(progress.HasPendingSave);}entry.Hp=2;entry.Poisons[0].Damage=999;io.Fail=false;Assert.IsTrue(progress.Retry(),progress.Error);var saved=File.ReadAllBytes(store.ActivePath);var loaded=new ClearReturnSession(new ClearReturnFileStore(dir));Assert.IsTrue(loaded.Ready,loaded.Error);var plan=loaded.Snapshot.NextDeparture;Assert.AreEqual(run,plan.Start.RunId);Assert.AreEqual(37,plan.OutsideEntry.Hp);Assert.AreEqual(1,plan.OutsideEntry.Poisons[0].Damage);Assert.AreEqual(retry,plan.OutsideEntry.Retry);Assert.AreEqual(retry?100:37,plan.Start.Player.Hp);Assert.AreEqual(retry?0:1,plan.Start.Player.Poisons.Length);Assert.IsTrue(Olca.Core.Logic.Dungeon.CheckpointCodec.TryRestore(plan.Start,defs,out var restored,out var error),error);Assert.AreEqual(retry?100:37,restored.Player.CurrentHp);Assert.IsTrue(PlayerTimedAilmentsDto.Same(retry?null:plan.OutsideEntry.TimedAilments,restored.Player.CaptureTimedAilments()));Assert.IsTrue(loaded.PrepareNextDeparture(start,defs.MapHash,OutsideDepartureVitals.Capture(new PlayerCharacter(100),!retry),"entry135"));CollectionAssert.AreEqual(saved,File.ReadAllBytes(store.ActivePath));Assert.AreEqual(99,loaded.OutsideInventorySnapshot.Currency);Assert.AreEqual(3,loaded.Snapshot.Tokens);
                if(!retry){var changed=loaded.Snapshot;changed.ClearedDungeons=new[]{"entry135"};File.WriteAllBytes(store.ActivePath,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(changed));var reloaded=new ClearReturnSession(new ClearReturnFileStore(dir));Assert.IsTrue(reloaded.Ready,reloaded.Error);Assert.IsFalse(reloaded.Snapshot.NextDeparture.OutsideEntry.Retry,"保存区分を後のクリア履歴から再計算しない");}
            }finally{Directory.Delete(dir,true);}
        }
        [Test] public void 旧出撃計画は全快制約を保持し新規区分の不一致と毒時計の改変を保存しない()
        {
            var profile=InventoryProfile();var memory=new Olca.Core.Logic.Dungeon.MemoryClearReturnStore(profile);var progress=new ClearReturnSession(memory);var actor=new PlayerCharacter(100);actor.SetHp(37);var entry=OutsideDepartureVitals.Capture(actor,false);var target=new PlayerCharacter(100);entry.ApplyToStart(target);var start=Entry135Start(target,out var defs);Assert.AreNotEqual("entry135",defs.MapHash);Assert.IsFalse(progress.PrepareNextDeparture(start,"entry135"));Assert.IsNull(progress.Snapshot.NextDeparture);entry.Retry=true;Assert.IsFalse(progress.PrepareNextDeparture(start,defs.MapHash,entry,"entry135"));Assert.IsNull(progress.Snapshot.NextDeparture);entry.Retry=false;Assert.IsTrue(progress.PrepareNextDeparture(start,defs.MapHash,entry,"entry135"),progress.Error);var changed=progress.Snapshot;changed.NextDeparture.Start.Player.Hp++;Assert.Throws<ArgumentException>(()=>ClearReturnProfile.Validate(changed));changed=progress.Snapshot;changed.NextDeparture.Start.Player.MaxHp=0;Assert.Throws<ArgumentException>(()=>ClearReturnProfile.Validate(changed));
        }
        private static readonly OutsideItemDisplayDefinition[] InventoryDefinitions={OutsideItemDisplayDefinition.RecoverySample,new OutsideItemDisplayDefinition("outside-second","フタつめ","2")};
        private static ClearReturnProfile InventoryProfile()=>new ClearReturnProfile{ReturnedHp=100,Tokens=3,OutsideInventory=new OutsideInventoryData{Currency=99,Items=new[]{new OutsideItemCount{Id=OutsideItemDisplayDefinition.RecoverySample.Id,Count=3},new OutsideItemCount{Id="outside-second",Count=0},new OutsideItemCount{Id="future-unknown",Count=2}}}};
        [Test] public void 探索所持欄の旧形式は空で読み原本を一切書き換えず明示変更だけ保存する()
        {
            var directory=Path.Combine(Path.GetTempPath(),"olca-inventory-legacy-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
            try{var store=new ClearReturnFileStore(directory);var bytes=Convert.FromBase64String("eyJQYXlsb2FkIjoie1wiQ2hlY2twb2ludEdlbmVyYXRpb25cIjpudWxsLFwiQ2xlYXJlZER1bmdlb25zXCI6W10sXCJDb21taXRJZFwiOm51bGwsXCJDdXN0b21pemF0aW9uXCI6bnVsbCxcIkRpc2NvdmVyZWRDYXJkc1wiOm51bGwsXCJFcXVpcHBlZERlY2tJZFwiOm51bGwsXCJFeGNoYW5nZVJlY2VpcHRzXCI6bnVsbCxcIkV4Y2hhbmdlU3RvY2tcIjpudWxsLFwiRXhjaGFuZ2VUb3RhbHNcIjpudWxsLFwiRXhwZXJpZW5jZVwiOjAsXCJGbG93XCI6bnVsbCxcIkxldmVsXCI6MSxcIk5leHREZXBhcnR1cmVcIjpudWxsLFwiT3duZWRcIjpbXSxcIlJlY2VpcHRzXCI6W10sXCJSZXR1cm5lZEhwXCI6MTAwLFwiUmV2ZWFsZWRSZWNpcGVzXCI6bnVsbCxcIlJldmlzaW9uXCI6MCxcIlNhdmVkRGVja3NcIjpbXSxcIlNlbGVjdGVkU3R5bGVJZFwiOm51bGwsXCJUb2tlbnNcIjozLFwiVmVyc2lvblwiOjF9IiwiU2hhMjU2IjoiMEI2QkFEMTdDMzFGRjNGNUYxQjM2M0VFRjYzMTI0OEFBODhDNzAxN0FDOEREMjU3Qzc4MDg1RTkxRjU2MUM4MCIsIlZlcnNpb24iOjF9");File.WriteAllBytes(store.ActivePath,bytes);var session=new ClearReturnSession(store);Assert.IsTrue(session.Ready,session.Error);Assert.AreEqual(3,session.Snapshot.Tokens);Assert.AreEqual(0,session.OutsideInventorySnapshot.Currency);Assert.IsEmpty(session.OutsideInventorySnapshot.Items);CollectionAssert.AreEqual(new string[4],session.OutsideInventorySnapshot.Shortcuts);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));Assert.IsFalse(session.TryAssignOutsideItem(0,OutsideItemDisplayDefinition.RecoverySample.Id,InventoryDefinitions));CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));}
            finally{Directory.Delete(directory,true);}
        }
        [Test] public void 探索4枠は登録交換解除と再読込で所持数と別通貨と既存トークンを変えない()
        {
            var directory=Path.Combine(Path.GetTempPath(),"olca-inventory-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
            try{var store=new ClearReturnFileStore(directory);File.WriteAllBytes(store.ActivePath,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(InventoryProfile()));var session=new ClearReturnSession(store);
                Assert.IsTrue(session.TryAssignOutsideItem(0,InventoryDefinitions[0].Id,InventoryDefinitions),session.Error);long revision=session.InventoryRevision;Assert.IsTrue(session.TryAssignOutsideItem(0,InventoryDefinitions[0].Id,InventoryDefinitions));Assert.AreEqual(revision,session.InventoryRevision);
                Assert.IsTrue(session.TryAssignOutsideItem(1,"outside-second",InventoryDefinitions),session.Error);Assert.IsTrue(session.TryAssignOutsideItem(1,InventoryDefinitions[0].Id,InventoryDefinitions));CollectionAssert.AreEqual(new[]{"outside-second",InventoryDefinitions[0].Id,null,null},session.OutsideInventorySnapshot.Shortcuts);
                Assert.IsTrue(session.TryAssignOutsideItem(1,null,InventoryDefinitions));var bytes=File.ReadAllBytes(store.ActivePath);var loaded=new ClearReturnSession(new ClearReturnFileStore(directory));Assert.IsTrue(loaded.Ready,loaded.Error);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));CollectionAssert.AreEqual(new[]{"outside-second",null,null,null},loaded.OutsideInventorySnapshot.Shortcuts);Assert.AreEqual(99,loaded.OutsideInventorySnapshot.Currency);Assert.AreEqual(3,loaded.Snapshot.Tokens);Assert.AreEqual(3,loaded.OutsideInventorySnapshot.Items[0].Count);Assert.AreEqual(0,loaded.OutsideInventorySnapshot.Items[1].Count);Assert.AreEqual("future-unknown",loaded.OutsideInventorySnapshot.Items[2].Id);
                var copy=loaded.OutsideInventorySnapshot;copy.Currency=0;copy.Items[0].Count=0;copy.Shortcuts[0]=null;Assert.AreEqual(99,loaded.OutsideInventorySnapshot.Currency);Assert.AreEqual(3,loaded.OutsideInventorySnapshot.Items[0].Count);Assert.AreEqual("outside-second",loaded.OutsideInventorySnapshot.Shortcuts[0]);
            }finally{Directory.Delete(directory,true);}
        }
        [TestCase(false)][TestCase(true)] public void 探索登録は保存前後の障害で原子的に確定し同じ再試行を二重適用しない(bool after)
        {
            var directory=Path.Combine(Path.GetTempPath(),"olca-inventory-fault-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
            try{var io=new ReplaceFault();var store=new ClearReturnFileStore(directory,io);File.WriteAllBytes(store.ActivePath,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(InventoryProfile()));var bytes=File.ReadAllBytes(store.ActivePath);var session=new ClearReturnSession(store);io.Fail=true;io.After=after;Assert.AreEqual(after,session.TryAssignOutsideItem(2,InventoryDefinitions[0].Id,InventoryDefinitions));
                if(!after){CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));Assert.IsNull(session.OutsideInventorySnapshot.Shortcuts[2]);Assert.IsTrue(session.HasPendingSave);Assert.IsFalse(session.TryAssignOutsideItem(0,"outside-second",InventoryDefinitions));}
                io.Fail=false;Assert.IsTrue(session.Retry(),session.Error);Assert.AreEqual(InventoryDefinitions[0].Id,session.OutsideInventorySnapshot.Shortcuts[2]);Assert.AreEqual(1,session.InventoryRevision);var confirmed=File.ReadAllBytes(store.ActivePath);Assert.IsTrue(session.Retry());CollectionAssert.AreEqual(confirmed,File.ReadAllBytes(store.ActivePath));Assert.AreEqual(3,session.OutsideInventorySnapshot.Items[0].Count);Assert.IsEmpty(Directory.GetFiles(directory,"*.tmp"));
            }finally{Directory.Delete(directory,true);}
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)] public void 探索所持欄の不正データは拒否し未知IDの既存所持と登録を保持する(int invalid)
        {
            var profile=InventoryProfile();profile.OutsideInventory.Shortcuts[3]="future-unknown";ClearReturnProfile.Validate(profile);var bytes=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(profile);var loaded=Olca.Core.Logic.Dungeon.PortableCheckpointJson.DecodeProgress(bytes);Assert.AreEqual("future-unknown",loaded.OutsideInventory.Shortcuts[3]);
            if(invalid==0)profile.OutsideInventory.Currency=-1;if(invalid==1)profile.OutsideInventory.Items[0].Count=-1;if(invalid==2)profile.OutsideInventory.Shortcuts[0]="future-unknown";if(invalid==3)profile.OutsideInventory.Shortcuts[0]="missing";Assert.Throws<ArgumentException>(()=>ClearReturnProfile.Validate(profile));
        }
        [TestCase(false)][TestCase(true)] public void PCホイールの旧設定補完は旧割当と原本を守りTab競合時だけ新slotを空にする(bool collision)
        {
            var current=UnityInputProvider.CreateDefaultKeyboardProfile();var wheel=("keyboard","outside","WheelPrimary");Assert.AreEqual("Tab",current.Bindings[wheel]);
            var old=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>();foreach(var p in current.Bindings)if(p.Key!=wheel&&(p.Key.Context!="outside"||(!p.Key.Action.StartsWith("Item",StringComparison.Ordinal)&&p.Key.Action!="CardPrimary")))old.Add(p.Key,p.Value);
            if(collision)old[("keyboard","exploration","DashSecondary")]="Tab";
            var before=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>(old);var loaded=UnityInputProvider.DecodeSelectionSlots(old,false);
            CollectionAssert.AreEquivalent(before,old);foreach(var p in before)Assert.AreEqual(p.Value,loaded.Bindings[p.Key]);Assert.AreEqual(collision?null:"Tab",loaded.Bindings[wheel]);
            string directory=Path.Combine(Path.GetTempPath(),"olca-pc-wheel-"+Guid.NewGuid().ToString("N"));
            try{
                Directory.CreateDirectory(directory);var store=new KeyboardBindingFileStore(directory);var rows=new System.Collections.Generic.List<string>();foreach(var p in old)rows.Add("{\"Context\":\""+p.Key.Context+"\",\"Action\":\""+p.Key.Action+"\",\"Key\":"+(p.Value==null?"null":"\""+p.Value+"\"")+"}");
                File.WriteAllText(store.ActivePath,"{\"Version\":1,\"Device\":\"keyboard\",\"Slots\":["+string.Join(",",rows)+"]}");var bytes=File.ReadAllBytes(store.ActivePath);
                Assert.IsTrue(store.TryRead(out var read,out var error),error);CollectionAssert.AreEquivalent(loaded.Bindings,read.Bindings);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));
                Assert.IsTrue(store.TrySave(read,out error),error);Assert.IsTrue(store.TryRead(out var again,out error),error);CollectionAssert.AreEquivalent(read.Bindings,again.Bindings);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(Path.Combine(directory,"keyboard-gameplay.backup.json")));
            }finally{if(Directory.Exists(directory))Directory.Delete(directory,true);}
            var partial=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>(loaded.Bindings);partial.Remove(("keyboard","exploration","SelectionNext"));Assert.Throws<InvalidDataException>(()=>UnityInputProvider.DecodeSelectionSlots(partial,false));
            partial=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>(old);partial.Add(("keyboard","outside","Unknown"),null);Assert.Throws<InvalidDataException>(()=>UnityInputProvider.DecodeSelectionSlots(partial,false));
        }
        [TestCase("W")][TestCase("A")][TestCase("S")][TestCase("D")][TestCase("Enter")][TestCase("NumpadEnter")][TestCase("Escape")][TestCase("Space")]
        public void PCホイールだけ固定modalキーを拒否し既存割当へ制限を遡及しない(string key)
        {
            var current=UnityInputProvider.CreateDefaultKeyboardProfile();var slots=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>(current.Bindings);var wheel=("keyboard","outside","WheelPrimary");slots[("keyboard","outside","InteractionPrimary")]=null;slots[wheel]=key;
            var candidate=new InputBindingProfile(slots,new (string,string,string)[0]);Assert.IsFalse(UnityInputProvider.ValidateKeyboardProfile(candidate,out _));
            slots[wheel]=null;slots[("keyboard","exploration","JumpPrimary")]=key;candidate=new InputBindingProfile(slots,new (string,string,string)[0]);Assert.IsTrue(UnityInputProvider.ValidateKeyboardProfile(candidate,out var error),error);
        }
        [Test] public void PCホイールrawは文脈初期保持を捨てTab再押下と方向解放とpointer操作順を一度ずつ読む()
        {
            var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("PcWheelRaw");var mouse=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>("PcWheelMouse");
            using(var provider=new UnityInputProvider())try{
                provider.GamepadContext=()=>"outside";provider.GamepadGameplayActive=()=>true;provider.StartEventCapture();var context=new object();
                void Keys(params UnityEngine.InputSystem.Key[] keys){UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(keys));UnityEngine.InputSystem.InputSystem.Update();}
                void Pointer(float x,float y,bool click=false){var state=new UnityEngine.InputSystem.LowLevel.MouseState{position=new UnityEngine.Vector2(x,y)};if(click)state=state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left);UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,state);UnityEngine.InputSystem.InputSystem.Update();}
                Keys(UnityEngine.InputSystem.Key.Tab);Assert.IsFalse(provider.ReadOutsidePcWheel(context,-1,out _).ToggleDown);Keys();Assert.IsFalse(provider.ReadOutsidePcWheel(context,-1,out _).ToggleDown);
                Keys(UnityEngine.InputSystem.Key.Tab,UnityEngine.InputSystem.Key.W);var value=provider.ReadOutsidePcWheel(context,-1,out var owner);Assert.IsTrue(value.ToggleDown);Assert.AreEqual(keyboard.deviceId,owner);Assert.AreEqual(UnityEngine.Vector2.up,value.Direction);Assert.IsFalse(provider.ReadOutsidePcWheel(context,owner,out _).ToggleDown);
                Keys(UnityEngine.InputSystem.Key.W);value=provider.ReadOutsidePcWheel(context,owner,out _);Assert.IsFalse(value.ToggleDown,"Tab解放は閉じる入力でない");
                Pointer(80,90);Keys();value=provider.ReadOutsidePcWheel(context,owner,out _);Assert.IsTrue(value.KeyboardChanged&&value.PointerChanged);Assert.Greater(value.KeyboardOrder,value.PointerOrder);Assert.AreEqual(UnityEngine.Vector2.zero,value.Direction);
                Keys(UnityEngine.InputSystem.Key.D);Pointer(90,90,true);value=provider.ReadOutsidePcWheel(context,owner,out _);Assert.IsTrue(value.ClickDown);Assert.Greater(value.PointerOrder,value.KeyboardOrder);Assert.IsFalse(provider.ReadOutsidePcWheel(context,owner,out _).ClickDown);
                Keys(UnityEngine.InputSystem.Key.Enter);provider.QueueSnapshot();value=provider.ReadOutsidePcWheel(context,owner,out _);Assert.IsFalse(value.EnterDown||value.ToggleDown||value.ClickDown);Assert.IsTrue(value.EnterHeld);
            }finally{UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState());UnityEngine.InputSystem.InputSystem.Update();UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);}
        }
        [TestCase(false)] [TestCase(true)] public void 外界選択slotの旧設定補完は既存割当を守り衝突時だけ新規を未割当にする(bool gamepad)
        {
            var original=gamepad?UnityInputProvider.CreateDefaultGamepadProfile():UnityInputProvider.CreateDefaultKeyboardProfile();
            var slots=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>();
            foreach(var pair in original.Bindings)if(pair.Key.Context!="outside"&&pair.Key.Action!="SelectionPrevious"&&pair.Key.Action!="SelectionNext")slots.Add(pair.Key,pair.Value);
            string device=gamepad?"gamepad":"keyboard";slots[(device,"exploration","JumpPrimary")]=gamepad?"LeftTrigger":"Q";
            var before=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>(slots);
            var upgraded=UnityInputProvider.DecodeSelectionSlots(slots,gamepad);
            foreach(var pair in before)Assert.AreEqual(pair.Value,upgraded.Bindings[pair.Key]);
            Assert.IsNull(upgraded.Bindings[(device,"exploration","SelectionPrevious")]);Assert.AreEqual(gamepad?"RightTrigger":"E",upgraded.Bindings[(device,"exploration","SelectionNext")]);CollectionAssert.AreEquivalent(before,slots);
            var partial=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>(slots);partial.Remove((device,"exploration","JumpPrimary"));Assert.Throws<InvalidDataException>(()=>UnityInputProvider.DecodeSelectionSlots(partial,gamepad));
            partial=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>(slots);partial.Add((device,"exploration","Unknown"),null);Assert.Throws<InvalidDataException>(()=>UnityInputProvider.DecodeSelectionSlots(partial,gamepad));
        }
        [Test] public void 外界巡回と水平操作の交換は一相手のみ原子的に行い旧複数共有を解除しない()
        {
            var original=UnityInputProvider.CreateDefaultKeyboardProfile();var slots=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>();foreach(var pair in original.Bindings)slots.Add(pair.Key,pair.Value);
            var previous=("keyboard","exploration","SelectionPrevious");var left=("keyboard","battle","LeftSecondary");var jump=("keyboard","exploration","JumpPrimary");
            var edit=original.BeginEdit();Assert.IsTrue(edit.TryAssign(previous,"A",out _));Assert.AreEqual("Q",edit.Draft[left]);Assert.AreEqual("A",edit.Draft[previous]);
            slots[jump]="A";slots[previous]=null;var shared=UnityInputProvider.DecodeSelectionSlots(slots,false);edit=shared.BeginEdit();Assert.IsFalse(edit.TryAssign(previous,"A",out _));Assert.IsNull(edit.Draft[previous]);Assert.AreEqual("A",edit.Draft[left]);Assert.AreEqual("A",edit.Draft[jump]);
            var with=shared.BeginEdit().Preview();Assert.IsTrue(with.Conflicts(previous,left));Assert.IsFalse(with.Conflicts(jump,left));
        }
        [TestCase(false)] [TestCase(true)] public void 旧Version一設定は読取で書換えず明示保存だけ新slotと旧backupを確定する(bool gamepad)
        {
            string directory=Path.Combine(Path.GetTempPath(),"olca-selection-migration-"+Guid.NewGuid().ToString("N"));
            try{
                Directory.CreateDirectory(directory);var store=gamepad?(GameplayBindingFileStore)new GamepadBindingFileStore(directory):new KeyboardBindingFileStore(directory);var original=gamepad?UnityInputProvider.CreateDefaultGamepadProfile():UnityInputProvider.CreateDefaultKeyboardProfile();string device=gamepad?"gamepad":"keyboard";
                var rows=new System.Collections.Generic.List<string>();foreach(var pair in original.Bindings)if(pair.Key.Context!="outside"&&pair.Key.Action!="SelectionPrevious"&&pair.Key.Action!="SelectionNext")rows.Add("{\"Context\":\""+pair.Key.Context+"\",\"Action\":\""+pair.Key.Action+"\",\"Key\":"+(pair.Value==null?"null":"\""+pair.Value+"\"")+"}");
                File.WriteAllText(store.ActivePath,"{\"Version\":1,\"Device\":\""+device+"\",\"Slots\":["+string.Join(",",rows)+"]}");var before=File.ReadAllBytes(store.ActivePath);
                Assert.IsTrue(store.TryRead(out var upgraded,out var error),error);CollectionAssert.AreEqual(before,File.ReadAllBytes(store.ActivePath));Assert.IsFalse(File.Exists(Path.Combine(directory,device+"-gameplay.backup.json")));
                Assert.IsTrue(store.TrySave(upgraded,out error),error);CollectionAssert.AreEqual(before,File.ReadAllBytes(Path.Combine(directory,device+"-gameplay.backup.json")));Assert.IsTrue(store.TryRead(out var roundtrip,out error),error);CollectionAssert.AreEquivalent(upgraded.Bindings,roundtrip.Bindings);
                var partial=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>();foreach(var pair in upgraded.Bindings)if(pair.Key.Action!="SelectionNext")partial.Add(pair.Key,pair.Value);Assert.Throws<InvalidDataException>(()=>UnityInputProvider.DecodeSelectionSlots(partial,gamepad));
            }finally{if(Directory.Exists(directory))Directory.Delete(directory,true);}
        }
        [TestCase("E",false)] [TestCase("E",true)] [TestCase("LeftShift",false)] [TestCase("LeftShift",true)] public void 外界選択neutralは合成anyKeyを除き別の実キーは除外しない(string binding,bool otherKey)
        {
            var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("SelectionNeutralTest");
            using(var provider=new UnityInputProvider())try{
                var edit=provider.KeyboardProfile.BeginEdit();Assert.IsTrue(edit.TryAssign(("keyboard","exploration","SelectionNext"),binding,out _));Assert.IsTrue(provider.TryRestoreKeyboardProfile(edit.Preview(),out _));provider.StartEventCapture();var key=System.Enum.Parse<UnityEngine.InputSystem.Key>(binding);var other=binding=="LeftShift"?UnityEngine.InputSystem.Key.RightShift:UnityEngine.InputSystem.Key.F12;UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(otherKey?new[]{key,other}:new[]{key}));UnityEngine.InputSystem.InputSystem.Update();
                provider.QueueSnapshot();var samples=provider.CaptureTimestamped();var value=samples[samples.Length-1].Input;Assert.IsTrue(value.AnyKey,"従来globalAnyKeyは保持");Assert.IsTrue(value.SelectionNextHeld);Assert.AreEqual(otherKey,value.AnyKeyExceptSelection,"外界専用neutralだけ合成anyKeyを除外");
            }finally{UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());UnityEngine.InputSystem.InputSystem.Update();UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);}
        }
        [TestCase("LeftStick")][TestCase("RightShoulder")][TestCase(null)]
        public void 外界Pad新文脈は旧設定の明示割当と未割当をコピーし旧場面を交換しない(string savedDash)
        {
            var current=UnityInputProvider.CreateDefaultGamepadProfile();
            Assert.AreEqual("RightShoulder",current.Bindings[("gamepad","outside","DashPrimary")]);
            var old=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>();
            foreach(var p in current.Bindings)if(p.Key.Context!="outside")old.Add(p.Key,p.Value);
            old[("gamepad","exploration","DashPrimary")]=savedDash;
            var before=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>(old);
            var migrated=UnityInputProvider.DecodeSelectionSlots(old,true);
            CollectionAssert.AreEquivalent(before,old);
            foreach(var p in before)Assert.AreEqual(p.Value,migrated.Bindings[p.Key]);
            Assert.AreEqual(savedDash,migrated.Bindings[("gamepad","outside","DashPrimary")]);
            string directory=Path.Combine(Path.GetTempPath(),"olca-outside-context-"+Guid.NewGuid().ToString("N"));
            try{
                Directory.CreateDirectory(directory);var store=new GamepadBindingFileStore(directory);var rows=new System.Collections.Generic.List<string>();
                foreach(var p in old)rows.Add("{\"Context\":\""+p.Key.Context+"\",\"Action\":\""+p.Key.Action+"\",\"Key\":"+(p.Value==null?"null":"\""+p.Value+"\"")+"}");
                File.WriteAllText(store.ActivePath,"{\"Version\":1,\"Device\":\"gamepad\",\"Slots\":["+string.Join(",",rows)+"]}");var bytes=File.ReadAllBytes(store.ActivePath);
                Assert.IsTrue(store.TryRead(out var loaded,out var storeError),storeError);CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));CollectionAssert.AreEquivalent(migrated.Bindings,loaded.Bindings);
                Assert.IsTrue(store.TrySave(loaded,out storeError),storeError);Assert.IsTrue(store.TryRead(out var reloaded,out storeError),storeError);CollectionAssert.AreEquivalent(loaded.Bindings,reloaded.Bindings);
                CollectionAssert.AreEqual(bytes,File.ReadAllBytes(Path.Combine(directory,"gamepad-gameplay.backup.json")));
            }finally{if(Directory.Exists(directory))Directory.Delete(directory,true);}
            var edit=migrated.BeginEdit();Assert.IsTrue(edit.TryAssign(("gamepad","outside","DashPrimary"),"South",out var error),error);
            Assert.AreEqual(savedDash,edit.Draft[("gamepad","outside","JumpPrimary")]);
            Assert.AreEqual("South",edit.Draft[("gamepad","exploration","JumpPrimary")]);
            Assert.AreEqual(savedDash,edit.Draft[("gamepad","exploration","DashPrimary")]);
            Assert.AreEqual("RightShoulder",edit.Draft[("gamepad","battle","CardPrimary")]);
            var partial=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>(migrated.Bindings);partial.Remove(("gamepad","outside","Pause"));
            Assert.Throws<InvalidDataException>(()=>UnityInputProvider.DecodeSelectionSlots(partial,true));
            partial=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>(migrated.Bindings);partial.Remove(("gamepad","exploration","SelectionPrevious"));partial.Remove(("gamepad","exploration","SelectionNext"));
            Assert.Throws<InvalidDataException>(()=>UnityInputProvider.DecodeSelectionSlots(partial,true));
        }
        [Test] public void 外界PadはRBダッシュと左stick移動だけを使い旧DungeonのL3と十字移動を保持する()
        {
            var pad=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
            using(var provider=new UnityInputProvider())try{
                string context="outside";provider.GamepadContext=()=>context;provider.StartEventCapture();provider.CaptureTimestamped();
                void State(UnityEngine.InputSystem.LowLevel.GamepadState state){UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,state);UnityEngine.InputSystem.InputSystem.Update();}
                State(new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.RightShoulder));
                var samples=provider.CaptureTimestamped();var input=samples[samples.Length-1].Input;Assert.IsTrue(input.DashButton&&input.DashButtonDown);Assert.AreEqual(0,input.Horizontal);
                State(new UnityEngine.InputSystem.LowLevel.GamepadState());provider.CaptureTimestamped();
                State(new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadRight).WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.LeftStick));
                samples=provider.CaptureTimestamped();input=samples[samples.Length-1].Input;Assert.AreEqual(0,input.Horizontal);Assert.IsFalse(input.DashButton||input.DashButtonDown);
                State(new UnityEngine.InputSystem.LowLevel.GamepadState{leftStick=UnityEngine.Vector2.right});samples=provider.CaptureTimestamped();Assert.AreEqual(1,samples[samples.Length-1].Input.Horizontal);
                State(new UnityEngine.InputSystem.LowLevel.GamepadState());provider.CaptureTimestamped();context="exploration";
                State(new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadRight).WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.LeftStick));samples=provider.CaptureTimestamped();input=samples[samples.Length-1].Input;Assert.AreEqual(1,input.Horizontal);Assert.IsTrue(input.DashButtonDown);
            }finally{UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,new UnityEngine.InputSystem.LowLevel.GamepadState());UnityEngine.InputSystem.InputSystem.Update();UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);}
        }
        [TestCase(false)][TestCase(true)] public void 外界ホイールslot追加は既存LB割当を奪わず完全な旧形式だけ補完する(bool collision)
        {
            var current=UnityInputProvider.CreateDefaultGamepadProfile();var wheel=("gamepad","outside","WheelPrimary");Assert.AreEqual("LeftShoulder",current.Bindings[wheel]);
            var old=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>();foreach(var p in current.Bindings)if(p.Key!=wheel&&(p.Key.Context!="outside"||(!p.Key.Action.StartsWith("Item",StringComparison.Ordinal)&&p.Key.Action!="CardPrimary")))old.Add(p.Key,p.Value);
            if(collision)old[("gamepad","outside","DashPrimary")]="LeftShoulder";
            var before=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>(old);var loaded=UnityInputProvider.DecodeSelectionSlots(old,true);
            foreach(var p in before)Assert.AreEqual(p.Value,loaded.Bindings[p.Key]);CollectionAssert.AreEquivalent(before,old);Assert.AreEqual(collision?null:"LeftShoulder",loaded.Bindings[wheel]);
            var partial=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>(loaded.Bindings);partial.Remove(("gamepad","outside","JumpPrimary"));Assert.Throws<InvalidDataException>(()=>UnityInputProvider.DecodeSelectionSlots(partial,true));
            var edit=current.BeginEdit();Assert.IsFalse(edit.TryAssign(wheel,"South",out _),"JumpとDecideの複数競合を原子的に拒否");CollectionAssert.AreEquivalent(current.Bindings,edit.Draft);
            Assert.IsTrue(edit.TryAssign(wheel,"RightShoulder",out var error),error);Assert.AreEqual("LeftShoulder",edit.Draft[("gamepad","outside","DashPrimary")]);Assert.AreEqual("RightShoulder",edit.Draft[("gamepad","battle","CardPrimary")]);
            edit=current.BeginEdit();Assert.IsFalse(edit.TryAssign(("gamepad","menu","Decide"),"LeftShoulder",out _));CollectionAssert.AreEquivalent(current.Bindings,edit.Draft);
            var menu=UnityInputProvider.CreateDefaultGamepadProfile().BeginEdit();Assert.IsTrue(menu.TryAssign(("gamepad","menu","Decide"),"RightStick",out _));var customized=menu.Draft.Where(p=>p.Key.Context!="outside"||(!p.Key.Action.StartsWith("Item",StringComparison.Ordinal)&&p.Key.Action!="CardPrimary")).ToDictionary(p=>p.Key,p=>p.Value);customized.Remove(wheel);customized[("gamepad","menu","Decide")]="LeftShoulder";customized[("gamepad","menu","PageUp")]="RightStick";
            loaded=UnityInputProvider.DecodeSelectionSlots(customized,true);Assert.IsNull(loaded.Bindings[wheel]);Assert.AreEqual("LeftShoulder",loaded.Bindings[("gamepad","menu","Decide")]);
        }
        [Test] public void 神依ホイールraw入力は開始Padを固定し停止snapshot中も解放と確定を読みBで確定しない()
        {
            var a=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();var b=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
            using(var input=new UnityInputProvider())try{
                input.GamepadContext=()=>"outside";input.StartEventCapture();input.CaptureTimestamped();
                void State(UnityEngine.InputSystem.Gamepad pad,UnityEngine.InputSystem.LowLevel.GamepadState value){UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,value);UnityEngine.InputSystem.InputSystem.Update();}
                State(a,new UnityEngine.InputSystem.LowLevel.GamepadState{leftStick=UnityEngine.Vector2.right}.WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.LeftShoulder));
                Assert.IsTrue(input.ReadOutsideWheel(-1,out var id,out var held,out var decide,out var direction));Assert.AreEqual(a.deviceId,id);Assert.IsTrue(held);Assert.IsFalse(decide);Assert.AreEqual(UnityEngine.Vector2.right,direction);
                input.QueueSnapshot();Assert.IsFalse(input.ReadOutsideWheel(-1,out _,out _,out _,out _),"blockedな保持から新しく開かない");Assert.IsTrue(input.ReadOutsideWheel(id,out _,out held,out decide,out direction));Assert.IsTrue(held);Assert.AreEqual(UnityEngine.Vector2.right,direction);
                State(b,new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.South));Assert.IsTrue(input.ReadOutsideWheel(id,out _,out held,out decide,out _));Assert.IsFalse(decide,"別PadのAを混ぜない");
                State(a,new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.LeftShoulder).WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.East));input.ReadOutsideWheel(id,out _,out held,out decide,out _);Assert.IsTrue(held);Assert.IsFalse(decide);
                State(a,new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.LeftShoulder).WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.South));input.ReadOutsideWheel(id,out _,out held,out decide,out _);Assert.IsTrue(decide);
                State(a,new UnityEngine.InputSystem.LowLevel.GamepadState());input.ReadOutsideWheel(id,out _,out held,out decide,out _);Assert.IsFalse(held);Assert.IsFalse(decide);
                State(a,new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.LeftShoulder));Assert.IsTrue(input.ReadOutsideWheel(-1,out var fresh,out held,out _,out _));Assert.AreEqual(id,fresh);Assert.IsTrue(held);
            }finally{UnityEngine.InputSystem.InputSystem.RemoveDevice(a);UnityEngine.InputSystem.InputSystem.RemoveDevice(b);}
        }
        private sealed class ReplaceFault : CheckpointFileIo
        {
            public bool Fail, After;
            public override void Replace(string source, string active, string backup)
            {
                if (Fail && !After) throw new IOException("before replacement");
                base.Replace(source, active, backup);
                if (Fail && After) throw new IOException("after replacement");
            }
        }

        [TestCase("keyboard", false)] [TestCase("keyboard", true)]
        [TestCase("form", false)] [TestCase("form", true)]
        [TestCase("audio", false)] [TestCase("audio", true)]
        [TestCase("dialogue", false)] [TestCase("dialogue", true)]
        [TestCase("vibration", false)] [TestCase("vibration", true)]
        public void 設定の置換前失敗は旧内容を保ち置換後失敗は確定内容を認識して再試行できる(string kind, bool after)
        {
            var directory = Path.Combine(Path.GetTempPath(), "olca-settings-refactor-" + Guid.NewGuid().ToString("N"));
            try
            {
                var io = new ReplaceFault();
                string active = null;
                Func<bool, bool> save = null;
                switch (kind)
                {
                    case "keyboard":
                        var keyboard = new KeyboardBindingFileStore(directory, io);
                        var original = UnityInputProvider.CreateDefaultKeyboardProfile();
                        var edit = original.BeginEdit();
                        Assert.IsTrue(edit.TryAssign(("keyboard", "exploration", "JumpPrimary"), "F12", out _));
                        var changed = edit.Preview();
                        active = keyboard.ActivePath; save = next => keyboard.TrySave(next ? changed : original, out _); break;
                    case "form":
                        var form = new TransformationPresentationFileStore(directory, io);
                        active = form.ActivePath; save = next => form.TrySave(next, out _); break;
                    case "audio":
                        var audio = new AudioVolumeFileStore(directory, io);
                        active = audio.ActivePath; save = next => audio.TrySave(new AudioVolumeSettings(next ? 40 : 80), out _); break;
                    case "dialogue":
                        var dialogue = new DialogueTextSettingsStore(directory, io);
                        active = dialogue.ActivePath; save = next => dialogue.TrySave(next ? DialogueTextSpeed.Fast : DialogueTextSpeed.Normal, out _); break;
                    case "vibration":
                        var vibration = new GamepadVibrationSettingsStore(directory, io);
                        active = vibration.ActivePath; save = next => vibration.TrySave(next, out _); break;
                }
                Assert.IsTrue(save(false));
                var before = File.ReadAllBytes(active);
                io.Fail = true; io.After = after;
                Assert.AreEqual(after, save(true));
                if (after) CollectionAssert.AreNotEqual(before, File.ReadAllBytes(active));
                else CollectionAssert.AreEqual(before, File.ReadAllBytes(active));
                Assert.IsEmpty(Directory.GetFiles(directory, "*.tmp"));
                io.Fail = false;
                Assert.IsTrue(save(true));
                var confirmed = File.ReadAllBytes(active);
                CollectionAssert.AreNotEqual(before, confirmed);
                Assert.IsTrue(save(true));
                CollectionAssert.AreEqual(confirmed, File.ReadAllBytes(active));
            }
            finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
        }
        [TestCase(0,3)][TestCase(98,1)][TestCase(99,0)][TestCase(120,0)]
        public void 仮補給箱は上限で未開封と部分受取を区別し再読込で二重取得しない(int owned,int received)
        {
            string directory=Path.Combine(Path.GetTempPath(),"olca-supply-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
            try{var store=new ClearReturnFileStore(directory);var profile=InventoryProfile();profile.OutsideInventory.Items[0].Count=owned;profile.OutsideInventory.ClaimedSources=new[]{"future-source"};File.WriteAllBytes(store.ActivePath,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(profile));var before=File.ReadAllBytes(store.ActivePath);var session=new ClearReturnSession(store);
                Assert.AreEqual(received>0,session.TryClaimOutsideSupply(OutsideSupplyDefinition.Provisional,out var amount,out var error),error);Assert.AreEqual(received,amount);Assert.IsFalse(session.HasPendingSave);Assert.AreEqual(99,session.OutsideInventorySnapshot.Currency);Assert.AreEqual(2,session.OutsideInventorySnapshot.Items.Single(v=>v.Id=="future-unknown").Count);CollectionAssert.AreEqual(profile.OutsideInventory.Shortcuts,session.OutsideInventorySnapshot.Shortcuts);
                if(received==0){CollectionAssert.AreEqual(before,File.ReadAllBytes(store.ActivePath));CollectionAssert.AreEqual(new[]{"future-source"},session.OutsideInventorySnapshot.ClaimedSources);}else{Assert.AreEqual(owned+received,session.OutsideInventorySnapshot.Items[0].Count);var bytes=File.ReadAllBytes(store.ActivePath);var cold=new ClearReturnSession(new ClearReturnFileStore(directory));Assert.IsFalse(cold.TryClaimOutsideSupply(OutsideSupplyDefinition.Provisional,out _,out _));CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));CollectionAssert.AreEqual(new[]{"future-source",OutsideSupplyDefinition.Provisional.Id},cold.OutsideInventorySnapshot.ClaimedSources);}
            }finally{Directory.Delete(directory,true);}
        }
        [TestCase(false)][TestCase(true)]
        public void 補給保存は失敗なら数量開封とも未確定で置換後例外なら一度だけ確定(bool after)
        {
            string directory=Path.Combine(Path.GetTempPath(),"olca-supply-fault-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
            try{var io=new ReplaceFault();var store=new ClearReturnFileStore(directory,io);File.WriteAllBytes(store.ActivePath,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(InventoryProfile()));var bytes=File.ReadAllBytes(store.ActivePath);var session=new ClearReturnSession(store);io.Fail=true;io.After=after;Assert.AreEqual(after,session.TryClaimOutsideSupply(OutsideSupplyDefinition.Provisional,out var amount,out _));Assert.AreEqual(after?3:0,amount);Assert.IsFalse(session.HasPendingSave);if(!after){CollectionAssert.AreEqual(bytes,File.ReadAllBytes(store.ActivePath));Assert.IsEmpty(session.OutsideInventorySnapshot.ClaimedSources);Assert.IsNull(session.Error);io.Fail=false;Assert.IsTrue(session.TryClaimOutsideSupply(OutsideSupplyDefinition.Provisional,out _,out _));}io.Fail=false;var done=File.ReadAllBytes(store.ActivePath);Assert.AreEqual(6,session.OutsideInventorySnapshot.Items[0].Count);Assert.IsFalse(session.TryClaimOutsideSupply(OutsideSupplyDefinition.Provisional,out _,out _));CollectionAssert.AreEqual(done,File.ReadAllBytes(store.ActivePath));}
            finally{Directory.Delete(directory,true);}
        }
        [TestCase(0)][TestCase(1)] public void 補給開封記録は空白と重複を拒否する(int invalid){var p=InventoryProfile();p.OutsideInventory.ClaimedSources=invalid==0?new[]{" "}:new[]{"same","same"};Assert.Throws<ArgumentException>(()=>ClearReturnProfile.Validate(p));}

        [System.Runtime.Serialization.DataContract] private sealed class LegacySupplyEnvelope
        {
            [System.Runtime.Serialization.DataMember] public int Version;
            [System.Runtime.Serialization.DataMember] public string Payload;
            [System.Runtime.Serialization.DataMember] public string Sha256;
        }
        [TestCase(false)][TestCase(true)] public void 開封欄のない旧所持保存と旧null欄はchecksumを原文検証し読取で書き換えない(bool explicitNull)
        {
            string directory=Path.Combine(Path.GetTempPath(),"olca-supply-legacy-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
            try{var profile=InventoryProfile();profile.OutsideInventory.ClaimedSources=explicitNull?null:Array.Empty<string>();var bytes=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(profile);var payload=System.Text.Encoding.UTF8.GetString(bytes);if(!explicitNull){StringAssert.Contains("\"ClaimedSources\":[],",payload);payload=payload.Replace("\"ClaimedSources\":[],","");}var raw=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(new LegacySupplyEnvelope{Version=1,Payload=payload,Sha256=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Hash(System.Text.Encoding.UTF8.GetBytes(payload))});var store=new ClearReturnFileStore(directory);File.WriteAllBytes(store.ActivePath,raw);var session=new ClearReturnSession(store);Assert.IsTrue(session.Ready,session.Error);Assert.IsFalse(session.HasClaimedOutsideSupply(OutsideSupplyDefinition.Provisional.Id));CollectionAssert.AreEqual(raw,File.ReadAllBytes(store.ActivePath));Assert.IsTrue(session.TryClaimOutsideSupply(OutsideSupplyDefinition.Provisional,out var amount,out var error),error);Assert.AreEqual(3,amount);Assert.AreEqual(6,session.OutsideInventorySnapshot.Items[0].Count);Assert.AreEqual(99,session.OutsideInventorySnapshot.Currency);}
            finally{Directory.Delete(directory,true);}
        }
        [Test] public void 補給は旧null所持欄だけを初期化しトークンやHPと登録枠を変えない()
        {
            string directory=Path.Combine(Path.GetTempPath(),"olca-supply-null-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
            try{var p=InventoryProfile();p.OutsideInventory=null;var store=new ClearReturnFileStore(directory);File.WriteAllBytes(store.ActivePath,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(p));var session=new ClearReturnSession(store);Assert.IsTrue(session.TryClaimOutsideSupply(OutsideSupplyDefinition.Provisional,out var amount,out var error),error);Assert.AreEqual(3,amount);Assert.AreEqual(3,session.Snapshot.Tokens);Assert.AreEqual(100,session.Snapshot.ReturnedHp);Assert.AreEqual(0,session.OutsideInventorySnapshot.Currency);CollectionAssert.AreEqual(new string[4],session.OutsideInventorySnapshot.Shortcuts);Assert.AreEqual(3,session.OutsideInventorySnapshot.Items.Single().Count);}
            finally{Directory.Delete(directory,true);}
        }

        [Test] public void 毒消箱はHP箱と別に取得し両方の数量と開封を保持する()
        {
            string directory=Path.Combine(Path.GetTempPath(),"olca-poison-box-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);try{var store=new ClearReturnFileStore(directory);File.WriteAllBytes(store.ActivePath,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(InventoryProfile()));var save=new ClearReturnSession(store);Assert.IsTrue(save.TryClaimOutsideSupply(OutsideSupplyDefinition.Provisional,out var hp,out _));Assert.AreEqual(3,hp);Assert.IsTrue(save.TryClaimOutsideSupply(OutsideSupplyDefinition.PoisonProvisional,out var poison,out _));Assert.AreEqual(2,poison);var cold=new ClearReturnSession(new ClearReturnFileStore(directory));Assert.AreEqual(6,cold.OutsideInventorySnapshot.Items.Single(v=>v.Id==OutsideRecoveryItemDefinition.Provisional.Id).Count);Assert.AreEqual(2,cold.OutsideInventorySnapshot.Items.Single(v=>v.Id==OutsideRecoveryItemDefinition.PoisonProvisional.Id).Count);Assert.IsTrue(cold.HasClaimedOutsideSupply(OutsideSupplyDefinition.Provisional.Id));Assert.IsTrue(cold.HasClaimedOutsideSupply(OutsideSupplyDefinition.PoisonProvisional.Id));Assert.AreEqual(99,cold.OutsideInventorySnapshot.Currency);}
            finally{Directory.Delete(directory,true);}
        }
        [Test] public void 仮地点の利用範囲は歩行で到達でき回復二箱入口の候補は重複しない()
        {
            var core=new Olca.Core.Logic.Integration.OutsideExplorationCore(Olca.Core.Logic.Integration.OutsideMovementDefinition.ValidationLandingTerrain);for(int frame=0;frame<50;frame++)core.TickFrame(-1);bool heal=false,poison=false,entrance=false,recovery=false;
            for(int frame=0;frame<320;frame++){bool h=Olca.Core.Logic.Integration.OutsideTrialRoute.CanClaimSupply(core),p=Olca.Core.Logic.Integration.OutsideTrialRoute.CanClaimPoisonSupply(core),e=Olca.Core.Logic.Integration.OutsideTrialRoute.CanInspect(core),r=Olca.Core.Logic.Integration.OutsideTrialRoute.CanRecover(core);Assert.LessOrEqual((h?1:0)+(p?1:0)+(e?1:0)+(r?1:0),1);heal|=h;poison|=p;entrance|=e;recovery|=r;core.TickFrame(1);}
            Assert.IsTrue(heal&&poison&&entrance&&recovery);
        }

        [Test] public void 試用毒地点は既存の回復補給入口と重ならず通常歩行で到達する()
        {
            var core=new Olca.Core.Logic.Integration.OutsideExplorationCore(Olca.Core.Logic.Integration.OutsideMovementDefinition.ValidationLandingTerrain);for(int n=0;n<70;n++)core.TickFrame(-1);bool visited=false;for(int n=0;n<280;n++){bool poison=Olca.Core.Logic.Integration.OutsideTrialRoute.CanTryPoison(core);visited|=poison;int total=(poison?1:0)+(Olca.Core.Logic.Integration.OutsideTrialRoute.CanRecover(core)?1:0)+(Olca.Core.Logic.Integration.OutsideTrialRoute.CanClaimSupply(core)?1:0)+(Olca.Core.Logic.Integration.OutsideTrialRoute.CanClaimPoisonSupply(core)?1:0)+(Olca.Core.Logic.Integration.OutsideTrialRoute.CanInspect(core)?1:0);Assert.LessOrEqual(total,1);core.TickFrame(1);}Assert.IsTrue(visited);
        }

    }
}

namespace Olca.Tests
{
    public sealed class NewInputBackendTests
    {
        [Test] public void 検証環境は新InputSystemだけを有効にする()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            Assert.Fail("旧Input Managerが有効です");
#endif
#if !ENABLE_INPUT_SYSTEM
            Assert.Fail("Input Systemが無効です");
#endif
            Assert.Pass();
        }
        [Test] public void 新方式のメニュー保持読取は複数キーボードとEnter別キーを区別する()
        {
            var first=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();var second=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            try{
                // EditModeではEditor専用更新となるため、ゲームフレーム押下のDownはPlayerで別途検証する。
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(first,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.A,UnityEngine.InputSystem.Key.Enter));UnityEngine.InputSystem.InputSystem.Update();Assert.IsTrue(PolledInput.Held(UnityEngine.InputSystem.Key.Enter));Assert.IsTrue(PolledInput.Held(UnityEngine.InputSystem.Key.A));Assert.AreEqual(-1,PolledInput.Axis(false));Assert.IsFalse(PolledInput.Held(UnityEngine.InputSystem.Key.NumpadEnter));
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(first,new UnityEngine.InputSystem.LowLevel.KeyboardState());UnityEngine.InputSystem.InputSystem.QueueStateEvent(second,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.RightArrow,UnityEngine.InputSystem.Key.NumpadEnter));UnityEngine.InputSystem.InputSystem.Update();Assert.IsFalse(PolledInput.Held(UnityEngine.InputSystem.Key.Enter));Assert.IsFalse(PolledInput.Held(UnityEngine.InputSystem.Key.Enter));Assert.IsTrue(PolledInput.Held(UnityEngine.InputSystem.Key.NumpadEnter));Assert.AreEqual(1,PolledInput.Axis(false));Assert.IsTrue(PolledInput.AnyPhysicalButton);
                UnityEngine.InputSystem.InputSystem.DisableDevice(second);Assert.IsFalse(PolledInput.Held(UnityEngine.InputSystem.Key.NumpadEnter));Assert.AreEqual(0,PolledInput.Axis(false));
            }finally{UnityEngine.InputSystem.InputSystem.RemoveDevice(first);UnityEngine.InputSystem.InputSystem.RemoveDevice(second);}
        }
        [Test] public void 新方式の物理ボタン待ちはスティック方向を除外しPadとMouseを扱う()
        {
            var pad=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();var mouse=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
            try{
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,new UnityEngine.InputSystem.LowLevel.GamepadState{leftStick=new UnityEngine.Vector2(.1f,0)});UnityEngine.InputSystem.InputSystem.Update();Assert.AreEqual(0,PolledInput.Axis(false));Assert.IsFalse(PolledInput.AnyPhysicalButton);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,new UnityEngine.InputSystem.LowLevel.GamepadState{leftStick=new UnityEngine.Vector2(.5f,0)});UnityEngine.InputSystem.InputSystem.Update();Assert.AreEqual(.5f,PolledInput.Axis(false),.001f);Assert.IsFalse(PolledInput.AnyPhysicalButton);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.East));UnityEngine.InputSystem.InputSystem.Update();Assert.IsTrue(PolledInput.AnyPhysicalButton);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,new UnityEngine.InputSystem.LowLevel.GamepadState());UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState().WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));UnityEngine.InputSystem.InputSystem.Update();Assert.IsTrue(PolledInput.AnyPhysicalButton);
            }finally{UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);}
        }
    }
}
