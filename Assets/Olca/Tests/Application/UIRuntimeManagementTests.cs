using System;
using System.Threading;
using System.Reflection;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using Olca.Unity;
namespace Olca.Tests.Application
{
    public sealed class UIRuntimeManagementTests
    {
        // EditModeではOnEnableが自動実行されない。既存管理テストと同じ登録/解除経路を明示する。
        private static void Lifecycle(EventSystem value,string method) { if(value!=null)typeof(EventSystem).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(value,null); }
        [Test] public void Prefabs_既存の投影不要UI設定と入力参照を保持する()
        {
            var ui=Resources.Load<GameObject>("OlcaSystem/UIRoot");Assert.NotNull(ui);
            var canvas=ui.GetComponent<Canvas>();Assert.AreEqual(RenderMode.ScreenSpaceOverlay,canvas.renderMode);Assert.AreEqual(32000,canvas.sortingOrder);
            var scaler=ui.GetComponent<CanvasScaler>();Assert.AreEqual(new Vector2(1920,1080),scaler.referenceResolution);Assert.AreEqual(.5f,scaler.matchWidthOrHeight);
            Assert.NotNull(ui.GetComponent<GraphicRaycaster>());
            var events=Resources.Load<GameObject>("OlcaSystem/EventSystem");Assert.NotNull(events.GetComponent<EventSystem>());
            var module=events.GetComponent<InputSystemUIInputModule>();Assert.NotNull(module.actionsAsset);Assert.NotNull(module.point.action);Assert.NotNull(module.leftClick.action);Assert.NotNull(module.submit.action);Assert.NotNull(module.cancel.action);
            var screen=Resources.Load<GameObject>("OlcaSystem/KeyboardSettings").GetComponent<RectTransform>();Assert.AreEqual(Vector2.zero,screen.anchorMin);Assert.AreEqual(Vector2.one,screen.anchorMax);
        }
        [Test] public void Content_再取得と所有拒否と解放後再生成を分離する()
        {
            var root=new GameObject("UIRuntimeTest");var resources=new ResourceManager();var ui=new UIRuntimeManager(resources,root.transform);var owner=new object();EventSystem ownedEvents=null;
            try {
                Assert.IsNull(EventSystem.current,"前テストのEventSystem残留を見逃さない");
                var first=ui.AcquireContent(owner);var firstId=first.GetInstanceID();Assert.AreSame(first,ui.AcquireContent(owner));Assert.Throws<InvalidOperationException>(()=>ui.AcquireContent(new object()));
                Assert.AreEqual(2,resources.OwnedInstanceCount);ownedEvents=root.GetComponentInChildren<EventSystem>();Lifecycle(ownedEvents,"OnEnable");EventSystem.current=ownedEvents;var eventId=EventSystem.current.GetInstanceID();var canvasId=first.GetComponentInParent<Canvas>().GetInstanceID();
                var button=new GameObject("Selected",typeof(RectTransform),typeof(Button));button.transform.SetParent(first.transform,false);EventSystem.current.SetSelectedGameObject(button);
                ui.ReleaseContent(new object());Assert.AreSame(button,EventSystem.current.currentSelectedGameObject);
                ui.ReleaseContent(owner);Assert.IsNull(EventSystem.current.currentSelectedGameObject);Assert.IsTrue(first==null);
                var second=ui.AcquireContent(new object());Assert.AreNotEqual(firstId,second.GetInstanceID());Assert.AreEqual(eventId,EventSystem.current.GetInstanceID());Assert.AreEqual(canvasId,second.GetComponentInParent<Canvas>().GetInstanceID());
                Lifecycle(ownedEvents,"OnDisable");ui.Dispose();Assert.AreEqual(0,resources.OwnedInstanceCount);
            } finally {Lifecycle(ownedEvents,"OnDisable");ui.Dispose();resources.Dispose();UnityEngine.Object.DestroyImmediate(root);}
        }
        [Test] public void Acquire_外部EventSystemを二重所有せず失敗する()
        {
            var root=new GameObject("ExternalEvents",typeof(EventSystem));var resources=new ResourceManager();var ui=new UIRuntimeManager(resources,root.transform);
            try {Lifecycle(root.GetComponent<EventSystem>(),"OnEnable");EventSystem.current=root.GetComponent<EventSystem>();Assert.Throws<InvalidOperationException>(()=>ui.AcquireContent(new object()));Assert.AreEqual(0,resources.OwnedInstanceCount);ui.Dispose();Assert.IsTrue(root!=null);Assert.AreSame(root.GetComponent<EventSystem>(),EventSystem.current);}
            finally {Lifecycle(root.GetComponent<EventSystem>(),"OnDisable");ui.Dispose();resources.Dispose();UnityEngine.Object.DestroyImmediate(root);}
        }
        [Test] public void Resource_欠損と事前取消は生成物を残さない()
        {
            using(var resources=new ResourceManager()){
                Assert.Throws<InvalidOperationException>(()=>resources.InstantiatePrefab("OlcaSystem/Missing",null));
                var cancel=new CancellationTokenSource();cancel.Cancel();Assert.CatchAsync<OperationCanceledException>(async()=>await resources.InstantiatePrefabAsync("OlcaSystem/UIRoot",null,cancel.Token));Assert.AreEqual(0,resources.OwnedInstanceCount);cancel.Dispose();
            }
        }
    }
}

namespace Olca.Tests.Application
{
    public sealed class OutsideKamuiWheelDialogTests
    {
        private sealed class Owner:Olca.Presentation.Management.IDialogOwner {public bool Alive=true;public bool IsCurrent=>Alive;}
        private sealed class Fixture:System.IDisposable
        {
            public readonly GameObject Root=new GameObject("WheelFixture",typeof(RectTransform));
            public readonly Olca.Presentation.Management.DialogManager Dialogs=new Olca.Presentation.Management.DialogManager(()=>17);
            public readonly Owner Parent=new Owner();public readonly Olca.Presentation.Management.OutsideKamuiWheelDialog View;
            public bool Allowed=true,Paused;public int PauseTransitions;
            public Fixture(){var panel=new GameObject("Wheel",typeof(RectTransform));panel.transform.SetParent(Root.transform,false);View=panel.AddComponent<Olca.Presentation.Management.OutsideKamuiWheelDialog>();View.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));}
            public bool Open(bool confirm=false,Vector2 direction=default)=>View.Open(Dialogs,Parent,()=>Parent.Alive,()=>Allowed,value=>{Paused=value;PauseTransitions++;},confirm,direction);
            public void Dispose(){try{if(View!=null)View.Abort();Dialogs.Dispose();}finally{UnityEngine.Object.DestroyImmediate(Root);}}
        }
        private static Olca.Unity.UnityInputProvider.OutsidePcWheelInput Pc(Vector2 direction=default,bool keyChanged=false,bool pointerChanged=false,long keyOrder=0,long pointerOrder=0,bool enter=false,bool click=false,bool toggle=false,bool available=true,Vector2 pointer=default)
            =>new Olca.Unity.UnityInputProvider.OutsidePcWheelInput(available,toggle,enter,click,direction,pointer,true,keyChanged,pointerChanged,keyOrder,pointerOrder);
        private static bool OpenPc(Fixture f,Olca.Unity.UnityInputProvider.OutsidePcWheelInput input)=>f.View.OpenPc(f.Dialogs,f.Parent,()=>f.Parent.Alive,()=>f.Allowed,value=>{f.Paused=value;f.PauseTransitions++;},input);
        [Test] public void ポーズ経由ホイールは保存失敗後も停止し同じ選択を再確定して旧callbackを拒否する()
        {
            using(var f=new Fixture()){
                int calls=0;bool success=false;f.View.ConfigureChoices(new[]{"Normal","Trial"},0,i=>{Assert.AreEqual(1,i);calls++;return success;});
                Assert.IsTrue(f.View.OpenMenu(f.Dialogs,f.Parent,()=>f.Parent.Alive,()=>f.Allowed,v=>{f.Paused=v;f.PauseTransitions++;},"Enter / Esc"));
                var back=f.View.transform.Find("KamuiWheelRelease").GetComponent<Button>();Assert.AreSame(back.GetComponent<Image>(),back.targetGraphic,"後付け画像も色変更先へ接続する");var alternate=f.View.transform.Find("KamuiWheelAlternate").GetComponent<Button>();var old=alternate.onClick;alternate.onClick.Invoke();Assert.AreEqual(1,calls);Assert.IsTrue(f.View.IsOpen);Assert.IsTrue(f.Paused);f.View.RefreshMenu();Assert.IsTrue(f.View.transform.Find("KamuiWheelSelection").GetComponent<Text>().text.Contains("切り替えできません / 再確定または戻る"));
                // DialogManagerの同frame再試行保護を次frameへ進める代わりに次のticketで成功経路を検証する。
                f.View.transform.Find("KamuiWheelRelease").GetComponent<Button>().onClick.Invoke();Assert.IsFalse(f.Paused);Assert.AreEqual(Olca.Presentation.Management.DialogResult.Cancelled,f.View.LastResult);old.Invoke();Assert.AreEqual(1,calls);
                success=true;f.View.ConfigureChoices(new[]{"Normal","Trial"},0,i=>{calls++;return true;});Assert.IsTrue(f.View.OpenMenu(f.Dialogs,f.Parent,()=>f.Parent.Alive,()=>true,v=>f.Paused=v,"Guide"));alternate.onClick.Invoke();Assert.IsFalse(f.View.IsOpen);Assert.IsFalse(f.Paused);Assert.AreEqual(2,calls);Assert.AreEqual(Olca.Presentation.Management.DialogResult.Confirmed,f.View.LastResult);Assert.IsTrue(f.Dialogs.Blocks(f.Parent));
            }
        }
        [Test] public void ポーズ経由ホイールは親失効で解放し通常PC再表示へ戻るボタンを漏らさない()
        {
            using(var f=new Fixture()){
                f.View.ConfigureChoices(new[]{"Normal","Trial"},0,_=>true);Assert.IsTrue(f.View.OpenMenu(f.Dialogs,f.Parent,()=>f.Parent.Alive,()=>true,v=>f.Paused=v,"Guide"));f.Parent.Alive=false;f.View.RefreshMenu();Assert.IsFalse(f.Paused);Assert.AreEqual(0,f.Dialogs.ActiveCount);
                f.Parent.Alive=true;f.View.ConfigureChoices(new[]{"Normal","Trial"},0,_=>true);Assert.IsTrue(OpenPc(f,Pc()));Assert.IsFalse(f.View.transform.Find("KamuiWheelRelease/KamuiMenuBack").gameObject.activeSelf);Assert.IsFalse(f.View.transform.Find("KamuiWheelNormal").GetComponent<Image>().raycastTarget);f.View.TickPc(Pc(toggle:true));Assert.IsFalse(f.View.IsOpen);
            }
        }
        [Test] public void 複数神依の保存失敗は停止と表示を保ち再確定成功後だけ閉じる()
        {
            using(var f=new Fixture()){
                int calls=0;bool success=false;f.View.ConfigureChoices(new[]{"Normal","Trial"},0,i=>{Assert.AreEqual(1,i);calls++;return success;});Assert.IsTrue(f.Open(direction:Vector2.down));Assert.AreEqual(1,f.View.SelectedChoice);f.View.Tick(true,true,Vector2.down);Assert.AreEqual(1,calls);Assert.IsTrue(f.View.IsOpen);Assert.IsTrue(f.Paused);f.View.Tick(true,false,Vector2.down);success=true;f.View.Tick(true,true,Vector2.down);Assert.AreEqual(2,calls);Assert.IsFalse(f.View.IsOpen);Assert.IsFalse(f.Paused);Assert.AreEqual(0,f.Dialogs.ActiveCount);
            }
        }
        [Test] public void 複数神依の中央と解放取消は保存せず親終了後も古い入力は使えない()
        {
            using(var f=new Fixture()){
                int calls=0;f.View.ConfigureChoices(new[]{"Normal","Trial"},0,i=>{calls++;return true;});Assert.IsTrue(f.Open(direction:Vector2.down));f.View.Tick(true,true,Vector2.zero);Assert.IsTrue(f.View.IsOpen);Assert.AreEqual(0,calls);f.View.Tick(false,false,Vector2.down);Assert.IsFalse(f.View.IsOpen);f.View.Tick(true,true,Vector2.down);Assert.AreEqual(0,calls);Assert.IsFalse(f.Paused);
            }
        }
        [Test] public void 複数神依のPC方向は上下別項目でEnterだけ一度確定する()
        {
            using(var f=new Fixture()){
                int chosen=-1;f.View.ConfigureChoices(new[]{"Normal","Trial"},0,i=>{chosen=i;return true;});Assert.IsTrue(OpenPc(f,Pc(direction:Vector2.down)));Assert.AreEqual(1,f.View.SelectedChoice);f.View.TickPc(Pc(direction:Vector2.up,keyChanged:true,keyOrder:1));Assert.AreEqual(0,f.View.SelectedChoice);f.View.TickPc(Pc(enter:true));Assert.AreEqual(0,chosen);Assert.IsFalse(f.View.IsOpen);
            }
        }
        [TestCase(0)][TestCase(1)][TestCase(2)]
        public void Padホイールは短い決定と決定時の方向を更新内の順序で保持する(int order)
        {
            var pad=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>("WheelOrderedPad");
            using(var f=new Fixture())using(var provider=new Olca.Unity.UnityInputProvider())try{
                provider.GamepadContext=()=>"outside";provider.OutsidePadWheelInputOwned=()=>f.View.IsOpen;provider.StartEventCapture();
                void Queue(Vector2 direction,bool decide=false){var state=new UnityEngine.InputSystem.LowLevel.GamepadState{leftStick=direction}.WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.LeftShoulder);if(decide)state=state.WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.South);UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,state);}
                void Pump(){bool found=provider.ReadOutsideWheel(pad.deviceId,out _,out var held,out var decide,out var direction);if(found)foreach(var sample in provider.ReadOutsideWheelSamples(pad.deviceId)){if(!f.View.IsOpen)break;f.View.Tick(sample.Held,sample.Confirm,sample.Direction);}if(f.View.IsOpen)f.View.Tick(found&&held,decide,direction);}
                int calls=0,chosen=-1;f.View.ConfigureChoices(new[]{"Normal","Trial"},0,i=>{calls++;chosen=i;return true;});
                Queue(order==2?Vector2.up:Vector2.down);UnityEngine.InputSystem.InputSystem.Update();Assert.IsTrue(f.Open(direction:order==2?Vector2.up:Vector2.down));
                Queue(order==2?Vector2.up:Vector2.down,true);
                if(order==1)Queue(Vector2.down);if(order==2)Queue(Vector2.down,true);
                UnityEngine.InputSystem.InputSystem.Update();Pump();
                Assert.AreEqual(1,calls,"短いAも一度だけ確定");Assert.AreEqual(order==2?0:1,chosen,"Aを押した時点の選択");Assert.IsFalse(f.View.IsOpen);Pump();Assert.AreEqual(1,calls);
            }finally{UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,new UnityEngine.InputSystem.LowLevel.GamepadState());UnityEngine.InputSystem.InputSystem.Update();UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);}
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)]
        public void Padホイールの順序入力は初期保持取消別Padとsnapshotを越えて確定しない(int mode)
        {
            var pad=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>("WheelGuardsPad");var other=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>("WheelOtherPad");
            using(var f=new Fixture())using(var provider=new Olca.Unity.UnityInputProvider())try{
                provider.GamepadContext=()=>"outside";provider.OutsidePadWheelInputOwned=()=>f.View.IsOpen;provider.StartEventCapture();
                void Queue(UnityEngine.InputSystem.Gamepad device,bool held,bool decide,bool back=false){var state=new UnityEngine.InputSystem.LowLevel.GamepadState{leftStick=Vector2.down};if(held)state=state.WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.LeftShoulder);if(decide)state=state.WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.South);if(back)state=state.WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.East);UnityEngine.InputSystem.InputSystem.QueueStateEvent(device,state);}
                void Pump(){bool found=provider.ReadOutsideWheel(pad.deviceId,out _,out var held,out var decide,out var direction);var samples=provider.ReadOutsideWheelSamples(pad.deviceId);if(found)foreach(var sample in samples){if(!f.View.IsOpen)break;f.View.Tick(sample.Held,sample.Confirm,sample.Direction);}if(f.View.IsOpen)f.View.Tick(found&&held,decide,direction);}
                int calls=0;f.View.ConfigureChoices(new[]{"Normal","Trial"},0,i=>{calls++;return true;});Queue(pad,true,mode==0);UnityEngine.InputSystem.InputSystem.Update();Assert.IsTrue(f.Open(confirm:mode==0,direction:Vector2.down));
                if(mode==0)Queue(pad,true,true);
                if(mode==1)Queue(pad,true,false,true);
                if(mode==2){Queue(pad,false,false);Queue(pad,false,true);}
                if(mode==3){Queue(other,true,true);Queue(pad,true,false);}
                if(mode==4){Queue(pad,true,true);Queue(pad,true,false);}
                if(mode==5)Queue(pad,true,true);
                UnityEngine.InputSystem.InputSystem.Update();if(mode==4)provider.QueueSnapshot();if(mode==5)UnityEngine.InputSystem.InputSystem.DisableDevice(pad);Pump();
                Assert.AreEqual(0,calls);Assert.AreEqual(mode!=2&&mode!=5,f.View.IsOpen);Assert.AreEqual(f.View.IsOpen,f.Paused);Assert.AreEqual(0,provider.ReadOutsideWheelSamples(pad.deviceId).Length);
                if(f.View.IsOpen){Queue(pad,false,false);UnityEngine.InputSystem.InputSystem.Update();Pump();Assert.IsFalse(f.View.IsOpen);Assert.AreEqual(0,calls);}
            }finally{if(!pad.enabled)UnityEngine.InputSystem.InputSystem.EnableDevice(pad);UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,new UnityEngine.InputSystem.LowLevel.GamepadState());UnityEngine.InputSystem.InputSystem.QueueStateEvent(other,new UnityEngine.InputSystem.LowLevel.GamepadState());UnityEngine.InputSystem.InputSystem.Update();UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);UnityEngine.InputSystem.InputSystem.RemoveDevice(other);}
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)]
        public void PCホイールは同更新の方向決定解放と取消を受信順に処理する(int order)
        {
            var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("WheelOrdered");
            using(var f=new Fixture())using(var provider=new Olca.Unity.UnityInputProvider())try{
                provider.GamepadContext=()=>"outside";provider.GamepadGameplayActive=()=>true;provider.OutsidePcWheelInputOwned=()=>f.View.IsOpen;provider.StartEventCapture();var context=new object();
                void Keys(params UnityEngine.InputSystem.Key[] keys){UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(keys));UnityEngine.InputSystem.InputSystem.Update();}
                Keys();provider.ReadOutsidePcWheel(context,keyboard.deviceId,out _);int calls=0,chosen=-1;f.View.ConfigureChoices(new[]{"Normal","Trial"},0,i=>{calls++;chosen=i;return true;});Assert.IsTrue(OpenPc(f,Pc(pointer:new Vector2(10000,10000))));
                Keys(UnityEngine.InputSystem.Key.W);
                if(order==1)Keys();
                if(order==2)Keys(UnityEngine.InputSystem.Key.W,UnityEngine.InputSystem.Key.Tab);
                if(order==1)Keys(UnityEngine.InputSystem.Key.Enter);else Keys(UnityEngine.InputSystem.Key.W,UnityEngine.InputSystem.Key.Enter);
                if(order==3)Keys(UnityEngine.InputSystem.Key.W,UnityEngine.InputSystem.Key.Enter,UnityEngine.InputSystem.Key.Tab);
                Keys();var input=provider.ReadOutsidePcWheel(context,keyboard.deviceId,out _);Assert.Greater(input.Events.Count,0);Assert.AreEqual(Vector2.zero,input.Direction);Assert.IsTrue(input.EnterDown);
                f.View.TickPc(input);
                if(order==1){Assert.IsTrue(f.View.IsOpen);Assert.AreEqual(0,calls);Assert.IsFalse(f.View.HasSelection);}
                else{Assert.IsFalse(f.View.IsOpen);Assert.AreEqual(order==2?0:1,calls);Assert.AreEqual(order==2?-1:0,chosen);Assert.AreEqual(order==2?Olca.Presentation.Management.DialogResult.Cancelled:Olca.Presentation.Management.DialogResult.Confirmed,f.View.LastResult);}
                Assert.AreEqual(0,provider.ReadOutsidePcWheel(context,keyboard.deviceId,out _).Events.Count,"消費した順序を再適用しない");
            }finally{UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());UnityEngine.InputSystem.InputSystem.Update();UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);}
        }
        [TestCase(false)][TestCase(true)] public void PCホイールの順序取消は既存の開閉キー再割当を使いEnterへ漏らさない(bool rebound)
        {
            var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("WheelReboundOrder");using(var f=new Fixture())using(var provider=new Olca.Unity.UnityInputProvider())try{
                var slots=new System.Collections.Generic.Dictionary<(string Device,string Context,string Action),string>(provider.KeyboardProfile.Bindings);var key=rebound?UnityEngine.InputSystem.Key.Backquote:UnityEngine.InputSystem.Key.Tab;slots[("keyboard","outside","WheelPrimary")]=key.ToString();Assert.IsTrue(provider.TryRestoreKeyboardProfile(new Olca.Core.Domain.InputBindingProfile(slots,new (string,string,string)[0]),out var error),error);var before=provider.KeyboardProfile.Bindings.ToArray();
                provider.GamepadContext=()=>"outside";provider.GamepadGameplayActive=()=>true;provider.OutsidePcWheelInputOwned=()=>f.View.IsOpen;provider.StartEventCapture();var context=new object();
                void Keys(params UnityEngine.InputSystem.Key[] keys){UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(keys));UnityEngine.InputSystem.InputSystem.Update();}
                Keys();provider.ReadOutsidePcWheel(context,keyboard.deviceId,out _);int calls=0;f.View.ConfigureChoices(new[]{"Normal","Trial"},0,i=>{calls++;return true;});Keys(key);var opening=provider.ReadOutsidePcWheel(context,keyboard.deviceId,out _);Assert.IsTrue(opening.ToggleDown);Assert.IsTrue(OpenPc(f,opening));Keys();
                if(rebound){Keys(UnityEngine.InputSystem.Key.Tab);f.View.TickPc(provider.ReadOutsidePcWheel(context,keyboard.deviceId,out _));Assert.IsTrue(f.View.IsOpen);Keys();}
                Keys(UnityEngine.InputSystem.Key.W);Keys(UnityEngine.InputSystem.Key.W,key);Keys(UnityEngine.InputSystem.Key.W,key,UnityEngine.InputSystem.Key.Enter);Keys();f.View.TickPc(provider.ReadOutsidePcWheel(context,keyboard.deviceId,out _));Assert.IsFalse(f.View.IsOpen);Assert.AreEqual(0,calls);Assert.AreEqual(Olca.Presentation.Management.DialogResult.Cancelled,f.View.LastResult);CollectionAssert.AreEquivalent(before,provider.KeyboardProfile.Bindings);
            }finally{UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());UnityEngine.InputSystem.InputSystem.Update();UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);}
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)] public void PCホイールのmouseと方向キーは決定時までの受信順を使う(int order)
        {
            var mouse=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>("WheelOrderedMouse");var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("WheelOrderedMixed");
            using(var f=new Fixture())using(var provider=new Olca.Unity.UnityInputProvider())try{
                provider.GamepadContext=()=>"outside";provider.GamepadGameplayActive=()=>true;provider.OutsidePcWheelInputOwned=()=>f.View.IsOpen;provider.StartEventCapture();var context=new object();
                void Keys(params UnityEngine.InputSystem.Key[] keys){UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(keys));UnityEngine.InputSystem.InputSystem.Update();}
                void Pointer(Vector2 point,bool click=false){var state=new UnityEngine.InputSystem.LowLevel.MouseState{position=point};if(click)state=state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left);UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,state);UnityEngine.InputSystem.InputSystem.Update();}
                Keys();provider.ReadOutsidePcWheel(context,keyboard.deviceId,out _);int calls=0,chosen=-1;f.View.ConfigureChoices(new[]{"Normal","Trial"},0,i=>{calls++;chosen=i;return true;});Assert.IsTrue(OpenPc(f,Pc(pointer:new Vector2(10000,10000))));var normal=f.View.transform.Find("KamuiWheelNormal").GetComponent<RectTransform>();var point=RectTransformUtility.WorldToScreenPoint(null,normal.TransformPoint(normal.rect.center));
                if(order==0){Pointer(point,true);Pointer(new Vector2(10000,10000));}
                else if(order==1){Pointer(point);Keys(UnityEngine.InputSystem.Key.S);Keys(UnityEngine.InputSystem.Key.S,UnityEngine.InputSystem.Key.Enter);Keys();}
                else if(order==2){Keys(UnityEngine.InputSystem.Key.S);Pointer(point);Keys(UnityEngine.InputSystem.Key.S,UnityEngine.InputSystem.Key.Enter);Pointer(new Vector2(10000,10000));Keys();}
                else{Keys(UnityEngine.InputSystem.Key.S);Pointer(new Vector2(10000,10000));Pointer(point);Keys(UnityEngine.InputSystem.Key.S,UnityEngine.InputSystem.Key.Enter);Keys();}
                f.View.TickPc(provider.ReadOutsidePcWheel(context,keyboard.deviceId,out _));Assert.IsFalse(f.View.IsOpen);Assert.AreEqual(1,calls);Assert.AreEqual(order==1?1:0,chosen);
            }finally{UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState());UnityEngine.InputSystem.InputSystem.Update();UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);}
        }
        [Test] public void PCホイールは別keyboardの方向決定取消を所有keyboardへ合成しない()
        {
            var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("WheelOwner");var other=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("WheelOther");using(var f=new Fixture())using(var provider=new Olca.Unity.UnityInputProvider())try{
                provider.GamepadContext=()=>"outside";provider.GamepadGameplayActive=()=>true;provider.OutsidePcWheelInputOwned=()=>f.View.IsOpen;provider.StartEventCapture();var context=new object();
                void Keys(UnityEngine.InputSystem.Keyboard device,params UnityEngine.InputSystem.Key[] keys){UnityEngine.InputSystem.InputSystem.QueueStateEvent(device,new UnityEngine.InputSystem.LowLevel.KeyboardState(keys));UnityEngine.InputSystem.InputSystem.Update();}
                Keys(keyboard);provider.ReadOutsidePcWheel(context,keyboard.deviceId,out _);int chosen=-1;f.View.ConfigureChoices(new[]{"Normal","Trial"},0,i=>{chosen=i;return true;});Assert.IsTrue(OpenPc(f,Pc(pointer:new Vector2(10000,10000))));Keys(other,UnityEngine.InputSystem.Key.W);Keys(other,UnityEngine.InputSystem.Key.W,UnityEngine.InputSystem.Key.Enter,UnityEngine.InputSystem.Key.Tab);Keys(other);var ignored=provider.ReadOutsidePcWheel(context,keyboard.deviceId,out _);Assert.AreEqual(0,ignored.Events.Count);f.View.TickPc(ignored);Assert.IsTrue(f.View.IsOpen);Assert.AreEqual(-1,chosen);
                Keys(keyboard,UnityEngine.InputSystem.Key.S);Keys(keyboard,UnityEngine.InputSystem.Key.S,UnityEngine.InputSystem.Key.Enter);Keys(keyboard);f.View.TickPc(provider.ReadOutsidePcWheel(context,keyboard.deviceId,out _));Assert.IsFalse(f.View.IsOpen);Assert.AreEqual(1,chosen);
            }finally{foreach(var device in new[]{keyboard,other}){UnityEngine.InputSystem.InputSystem.QueueStateEvent(device,new UnityEngine.InputSystem.LowLevel.KeyboardState());UnityEngine.InputSystem.InputSystem.Update();UnityEngine.InputSystem.InputSystem.RemoveDevice(device);}}
        }
        [TestCase(false)][TestCase(true)] public void PCホイールの未処理順序はsnapshotと別文脈へ持ち越さない(bool newContext)
        {
            var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("WheelOrderedReset");using(var provider=new Olca.Unity.UnityInputProvider())try{
                provider.GamepadContext=()=>"outside";provider.GamepadGameplayActive=()=>true;provider.OutsidePcWheelInputOwned=()=>true;provider.StartEventCapture();var context=new object();provider.ReadOutsidePcWheel(context,keyboard.deviceId,out _);
                foreach(var keys in new[]{new[]{UnityEngine.InputSystem.Key.W},new[]{UnityEngine.InputSystem.Key.W,UnityEngine.InputSystem.Key.Enter},System.Array.Empty<UnityEngine.InputSystem.Key>()}){UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(keys));UnityEngine.InputSystem.InputSystem.Update();}
                if(newContext)context=new object();else provider.QueueSnapshot();var value=provider.ReadOutsidePcWheel(context,keyboard.deviceId,out _);Assert.AreEqual(0,value.Events.Count);Assert.IsFalse(value.EnterDown);
            }finally{UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());UnityEngine.InputSystem.InputSystem.Update();UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);}
        }
        [Test] public void PCホイールは初期hoverと既保持方向を表示しTab解放では閉じず二度目だけ取消す()
        {
            using(var f=new Fixture()){
                Assert.IsTrue(OpenPc(f,Pc()));Assert.IsTrue(f.View.HasSelection,"項目上の初期pointerを読む");f.View.TickPc(Pc());Assert.IsTrue(f.View.IsOpen,"トグルキーの解放は閉じない");
                f.View.TickPc(Pc(toggle:true));Assert.IsFalse(f.View.IsOpen);Assert.IsFalse(f.Paused);Assert.AreEqual(Olca.Presentation.Management.DialogResult.Cancelled,f.View.LastResult);
            }
            using(var f=new Fixture()){Assert.IsTrue(OpenPc(f,Pc(direction:Vector2.up,pointer:new Vector2(10000,10000))));Assert.IsTrue(f.View.HasSelection,"既保持WASDは初期hoverより優先");}
        }
        [Test] public void PCホイールは方向全解放で未選択を維持しEnterを拒否して新たな項目クリックで確定する()
        {
            using(var f=new Fixture()){
                Assert.IsTrue(OpenPc(f,Pc(direction:Vector2.up)));f.View.TickPc(Pc(keyChanged:true,keyOrder:2));Assert.IsFalse(f.View.HasSelection);
                f.View.TickPc(Pc(enter:true));Assert.IsTrue(f.View.IsOpen);Assert.IsFalse(f.View.HasSelection,"静止hoverでは復帰しない");
                f.View.TickPc(Pc(click:true,pointer:new Vector2(10000,10000)));Assert.IsTrue(f.View.IsOpen,"未選択領域のクリックは無効");
                f.View.TickPc(Pc(click:true));Assert.IsFalse(f.View.IsOpen);Assert.AreEqual(Olca.Presentation.Management.DialogResult.Confirmed,f.View.LastResult);Assert.IsTrue(f.Dialogs.Blocks(f.Parent));Assert.AreEqual(2,f.PauseTransitions);
            }
        }
        [Test] public void PCホイールは最後の操作側だけ選択し不許可では開いたまま所有keyboard消失で返す()
        {
            using(var f=new Fixture()){
                f.Allowed=false;Assert.IsTrue(OpenPc(f,Pc()));f.View.TickPc(Pc(direction:Vector2.zero,keyChanged:true,pointerChanged:true,keyOrder:4,pointerOrder:3));Assert.IsFalse(f.View.HasSelection);
                f.View.TickPc(Pc(direction:Vector2.zero,keyChanged:true,pointerChanged:true,keyOrder:5,pointerOrder:6));Assert.IsTrue(f.View.HasSelection);f.View.TickPc(Pc(enter:true));Assert.IsTrue(f.View.IsOpen);Assert.IsTrue(f.Paused);
                f.View.TickPc(Pc(available:false));Assert.IsFalse(f.View.IsOpen);Assert.IsFalse(f.Paused);Assert.AreEqual(0,f.Dialogs.ActiveCount);int transitions=f.PauseTransitions;f.View.Abort();Assert.AreEqual(transitions,f.PauseTransitions);
            }
        }
        [TestCase(true)][TestCase(false)] public void PCホイールは静止選択でも最新の切替可否を確定時に再判定する(bool initiallyAllowed)
        {
            using(var f=new Fixture()){
                f.Allowed=initiallyAllowed;Assert.IsTrue(OpenPc(f,Pc(direction:Vector2.up)));f.Allowed=!initiallyAllowed;
                f.View.TickPc(Pc(enter:true));
                if(initiallyAllowed){Assert.IsTrue(f.View.IsOpen);Assert.IsTrue(f.Paused);f.Allowed=true;f.View.TickPc(Pc());f.View.TickPc(Pc(enter:true));}
                Assert.IsFalse(f.View.IsOpen);Assert.IsFalse(f.Paused);Assert.AreEqual(Olca.Presentation.Management.DialogResult.Confirmed,f.View.LastResult);
            }
        }
        [Test] public void ホイールは中央未選択と開く前A保持を守り初期stickを即選択して新Aだけで同状態を閉じる()
        {
            using(var f=new Fixture()){
                Assert.NotNull(f.View.GetComponentInChildren<Olca.Presentation.Management.OutsideKamuiWheelRing>(true).GetComponent<CanvasRenderer>(),"Nativeで欠落した描画依存を実在させる");
                Assert.IsTrue(f.Open(true,Vector2.right));Assert.IsTrue(f.Paused);Assert.IsTrue(f.View.HasSelection);f.View.Tick(true,true,Vector2.right);Assert.IsTrue(f.View.IsOpen,"既に保持したAは確定しない");
                f.View.Tick(true,false,Vector2.zero);Assert.IsFalse(f.View.HasSelection);f.View.Tick(true,true,Vector2.zero);Assert.IsTrue(f.View.IsOpen);f.View.Tick(true,false,Vector2.right);f.View.Tick(true,true,Vector2.right);
                Assert.IsFalse(f.View.IsOpen);Assert.IsFalse(f.Paused);Assert.AreEqual(Olca.Presentation.Management.DialogResult.Confirmed,f.View.LastResult);Assert.AreEqual(2,f.PauseTransitions);Assert.IsTrue(f.Dialogs.Blocks(f.Parent),"閉鎖frameの親操作を遮断する");
            }
        }
        [Test] public void ホイールは不許可のAで閉じずLB解放だけで取消しPauseを返す()
        {
            using(var f=new Fixture()){
                f.Allowed=false;Assert.IsTrue(f.Open(false,Vector2.left));f.View.Tick(true,true,Vector2.left);Assert.IsTrue(f.View.IsOpen);Assert.IsTrue(f.Paused);
                f.View.Tick(false,false,Vector2.left);Assert.IsFalse(f.View.IsOpen);Assert.IsFalse(f.Paused);Assert.AreEqual(Olca.Presentation.Management.DialogResult.Cancelled,f.View.LastResult);
            }
        }
        [Test] public void ホイールは旧確定callbackを次表示へ流さず親失効で一度だけPauseを解放する()
        {
            using(var f=new Fixture()){
                Assert.IsTrue(f.Open(false,Vector2.up));var button=f.View.transform.Find("KamuiWheelNormal").GetComponent<Button>();var old=button.onClick;f.View.Tick(false,false,Vector2.zero);Assert.IsTrue(f.Open(false,Vector2.right));old.Invoke();Assert.IsTrue(f.View.IsOpen);
                f.Parent.Alive=false;f.View.Tick(true,true,Vector2.right);Assert.IsFalse(f.View.IsOpen);Assert.IsFalse(f.Paused);Assert.AreEqual(0,f.Dialogs.ActiveCount);int transitions=f.PauseTransitions;f.View.Abort();Assert.AreEqual(transitions,f.PauseTransitions);
            }
        }
        [TestCase(false)][TestCase(true)] public void ホイールは外部非表示か破棄でもDialog所有とPauseを解放する(bool destroy)
        {
            using(var f=new Fixture()){
                Assert.IsTrue(f.Open(false,Vector2.up));
                // EditModeの動的AddComponentはEngineのAwake済フラグに依存させない。Native自然通知は別検証。
                typeof(Olca.Presentation.Management.OutsideKamuiWheelDialog).GetMethod(destroy?"OnDestroy":"OnDisable",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(f.View,null);
                if(destroy)UnityEngine.Object.DestroyImmediate(f.View.gameObject);else f.View.gameObject.SetActive(false);f.Dialogs.Tick();Assert.AreEqual(0,f.Dialogs.ActiveCount);Assert.IsFalse(f.Paused);Assert.AreEqual(2,f.PauseTransitions);
            }
        }
        [Test] public void ホイールの文脈再入は既保持を初回sampleへ同期し解放後の新押下だけを採用する()
        {
            var root=new GameObject("WheelControllerLatch");root.SetActive(false);var c=root.AddComponent<Olca.Application.Dungeon.DungeonBattleController>();
            try{
                var method=typeof(Olca.Application.Dungeon.DungeonBattleController).GetMethod("SampleOutsideWheelOpen",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                bool Sample(object context,bool held)=>(bool)method.Invoke(c,new object[]{context,held});var a=new object();var b=new object();
                Assert.IsFalse(Sample(a,true));Assert.IsFalse(Sample(a,true));Assert.IsFalse(Sample(a,false));Assert.IsTrue(Sample(a,true));Assert.IsFalse(Sample(a,true));
                Assert.IsFalse(Sample(b,true));Assert.IsFalse(Sample(b,false));Assert.IsTrue(Sample(b,true));Assert.IsFalse(Sample(null,true));Assert.IsFalse(Sample(a,true));Assert.IsFalse(Sample(a,false));Assert.IsTrue(Sample(a,true));
            }finally{c.StopManagedHost();UnityEngine.Object.DestroyImmediate(root);}
        }
        [Test] public void ホイールは他Dialogの所有を奪わずbusy時Pauseを増やさない()
        {
            using(var f=new Fixture()){
                var other=new GameObject("OtherDialog",typeof(RectTransform));other.transform.SetParent(f.Root.transform,false);var close=other.AddComponent<Button>();var owner=new Owner();f.Dialogs.ShowNotice(owner,other,close,null,_=>{},manageMenu:false);Assert.IsFalse(f.Open());Assert.IsFalse(f.Paused);Assert.AreEqual(0,f.PauseTransitions);Assert.AreEqual(1,f.Dialogs.ActiveCount);f.Dialogs.CancelOwner(owner);Assert.IsTrue(f.Open());
            }
        }
    }
}

namespace Olca.Tests.Application
{
    public sealed class BootstrapTitleRouteTests
    {
        [Test] public void タイトルは開始中の二重決定と閉じた旧callbackを受けず管理所有を返す()
        {
            var root=new GameObject("TitleRouteFixture",typeof(RectTransform));var resources=new ResourceManager();var dialogs=new Olca.Presentation.Management.DialogManager(()=>1);var views=new Olca.Presentation.Management.ViewManager(resources,dialogs);var owner=new object();Olca.Presentation.Management.BootstrapTitleView title=null;int starts=0,cancelled=0;
            try{
                views.Register(owner,"title",ct=>System.Threading.Tasks.Task.FromResult(Olca.Presentation.Management.BootstrapTitleView.Create(root.transform,resources)),(panel,context)=>{title=panel.GetComponent<Olca.Presentation.Management.BootstrapTitleView>();title.Show(context,()=>{starts++;title.SetBusy(true,null);},()=>cancelled++);},panel=>panel.GetComponent<Olca.Presentation.Management.BootstrapTitleView>().Hide());
                Assert.IsTrue(views.ShowAsync("title").GetAwaiter().GetResult().Succeeded);var button=title.transform.Find("TitleStart").GetComponent<Button>();var old=button.onClick;old.Invoke();old.Invoke();Assert.AreEqual(1,starts);Assert.IsFalse(button.interactable);
                title.SetBusy(false,"再試行");button.onClick.Invoke();Assert.AreEqual(2,starts);views.CloseCurrent();Assert.AreEqual(1,cancelled,"未完了loadを閉鎖で取消へ渡す");old.Invoke();Assert.AreEqual(2,starts);Assert.IsTrue(views.ShowAsync("title").GetAwaiter().GetResult().Succeeded);old.Invoke();Assert.AreEqual(2,starts,"再表示でも旧callbackは開始しない");title.transform.Find("TitleStart").GetComponent<Button>().onClick.Invoke();Assert.AreEqual(3,starts);views.CloseCurrent();Assert.AreEqual(2,cancelled);views.UnregisterOwner(owner);Assert.IsTrue(title==null);Assert.AreEqual(0,resources.OwnedInstanceCount);
            }finally{views.Dispose();dialogs.Dispose();resources.Dispose();UnityEngine.Object.DestroyImmediate(root);}
        }
        [Test] public void タイトルは新規と継続を分け保存なし継続と読込中と旧callbackを拒否する()
        {
            var root=new GameObject("TitleChoices",typeof(RectTransform));var resources=new ResourceManager();int frame=1;var dialogs=new Olca.Presentation.Management.DialogManager(()=>frame);var views=new Olca.Presentation.Management.ViewManager(resources,dialogs);Olca.Presentation.Management.BootstrapTitleView title=null;int creates=0,resumes=0;
            try{
                views.Register(this,"title",ct=>System.Threading.Tasks.Task.FromResult(Olca.Presentation.Management.BootstrapTitleView.Create(root.transform,resources)),(p,c)=>{title=p.GetComponent<Olca.Presentation.Management.BootstrapTitleView>();title.Show(c,()=>resumes++,()=>creates++,false,true,null);},p=>p.GetComponent<Olca.Presentation.Management.BootstrapTitleView>().Hide());
                Assert.IsTrue(views.ShowAsync("title").GetAwaiter().GetResult().Succeeded);var resume=title.transform.Find("TitleStart").GetComponent<Button>();var create=title.transform.Find("TitleNewGame").GetComponent<Button>();Assert.AreEqual("つづきから",resume.GetComponentInChildren<Text>().text);Assert.AreEqual("はじめから",create.GetComponentInChildren<Text>().text);Assert.IsFalse(resume.interactable);resume.onClick.Invoke();Assert.AreEqual(0,resumes);create.onClick.Invoke();Assert.AreEqual(1,creates);
                var old=create.onClick;title.SetBusy(true,null);old.Invoke();Assert.AreEqual(1,creates);title.SetContinueAvailable();Assert.IsFalse(resume.interactable);title.SetBusy(false,"起動失敗");resume.onClick.Invoke();Assert.AreEqual(1,resumes,"新規保存成功後の起動失敗は確定済み保存を継続できる");views.CloseCurrent();old.Invoke();Assert.AreEqual(1,creates);Assert.IsTrue(views.ShowAsync("title").GetAwaiter().GetResult().Succeeded);old.Invoke();Assert.AreEqual(1,creates);
            }finally{views.Dispose();dialogs.Dispose();resources.Dispose();UnityEngine.Object.DestroyImmediate(root);}
        }
        [Test] public void タイトルの説明と選択枠は保存有無と選択に追従し入力や進行を変えない()
        {
            var root=new GameObject("TitlePresentation",typeof(RectTransform));var eventObject=UnityEngine.EventSystems.EventSystem.current==null?new GameObject("TitlePresentationEvents",typeof(UnityEngine.EventSystems.EventSystem)):null;var events=eventObject!=null?eventObject.GetComponent<UnityEngine.EventSystems.EventSystem>():UnityEngine.EventSystems.EventSystem.current;if(eventObject!=null)typeof(UnityEngine.EventSystems.EventSystem).GetMethod("OnEnable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(events,null);UnityEngine.EventSystems.EventSystem.current=events;var previous=events.currentSelectedGameObject;
            var resources=new ResourceManager();var dialogs=new Olca.Presentation.Management.DialogManager(()=>1);var views=new Olca.Presentation.Management.ViewManager(resources,dialogs);int started=0;
            try{
                bool saved=true;Olca.Presentation.Management.BootstrapTitleView title=null;
                views.Register(this,"title",ct=>System.Threading.Tasks.Task.FromResult(Olca.Presentation.Management.BootstrapTitleView.Create(root.transform,resources)),(panel,context)=>{title=panel.GetComponent<Olca.Presentation.Management.BootstrapTitleView>();title.Show(context,()=>started++,()=>started++,saved,true,null);},panel=>panel.GetComponent<Olca.Presentation.Management.BootstrapTitleView>().Hide());
                Assert.IsTrue(views.ShowAsync("title").GetAwaiter().GetResult().Succeeded);var start=title.transform.Find("TitleStart");var create=title.transform.Find("TitleNewGame");var text=title.transform.Find("TitleStatus").GetComponent<Text>();
                events.SetSelectedGameObject(start.gameObject);title.RefreshPresentation();StringAssert.Contains("再開",text.text);Assert.IsTrue(start.Find("TitleSelectionFrame").gameObject.activeSelf);Assert.IsFalse(create.Find("TitleSelectionFrame").gameObject.activeSelf);
                events.SetSelectedGameObject(create.gameObject);title.RefreshPresentation();StringAssert.Contains("新しい",text.text);StringAssert.DoesNotContain("再開",text.text);Assert.IsTrue(create.Find("TitleSelectionFrame").gameObject.activeSelf);Assert.IsFalse(start.Find("TitleSelectionFrame").gameObject.activeSelf);
                title.SetBusy(true,null);Assert.IsFalse(create.Find("TitleSelectionFrame").gameObject.activeSelf);Assert.AreEqual("読み込み中",text.text);title.SetBusy(false,"読み込み失敗");StringAssert.DoesNotContain("新しい",text.text);
                views.CloseCurrent();saved=false;Assert.IsTrue(views.ShowAsync("title").GetAwaiter().GetResult().Succeeded);title.RefreshPresentation();StringAssert.Contains("セーブがありません",text.text);Assert.IsFalse(start.GetComponent<Button>().IsInteractable());Assert.AreEqual(0,started);
            }finally{views.Dispose();dialogs.Dispose();resources.Dispose();events.SetSelectedGameObject(previous);if(eventObject!=null){typeof(UnityEngine.EventSystems.EventSystem).GetMethod("OnDisable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(events,null);UnityEngine.Object.DestroyImmediate(eventObject);}UnityEngine.Object.DestroyImmediate(root);}
        }
        [Test] public void タイトル案内はmenu割当に追従し取消不能時やタイトル直下の戻るを誤案内しない()
        {
            var bindings=new System.Collections.Generic.Dictionary<(string,string,string),string>{{("gamepad","menu","Decide"),"North"},{("gamepad","menu","Cancel"),"West"}};var profile=new Olca.Core.Domain.InputBindingProfile(bindings,bindings.Keys);
            string guide=Olca.Presentation.Management.BootstrapTitleView.InputGuideText(profile,true);StringAssert.Contains(Olca.Unity.UnityInputProvider.GamepadBindingLabel("North"),guide);StringAssert.Contains(Olca.Unity.UnityInputProvider.GamepadBindingLabel("West"),guide);StringAssert.Contains("確認画面で",guide);
            StringAssert.Contains("Enter",Olca.Presentation.Management.BootstrapTitleView.InputGuideText(profile,false));StringAssert.Contains("Esc : 取消",Olca.Presentation.Management.BootstrapTitleView.InputGuideText(profile,false,true));StringAssert.DoesNotContain("取消",Olca.Presentation.Management.BootstrapTitleView.InputGuideText(profile,true,true,false));
        }
        private sealed class TitleFailIo:CheckpointFileIo
        {
            public bool Fail;
            public override void WriteAndFlush(string path,byte[] bytes){if(Fail)throw new System.IO.IOException("title save fixture");base.WriteAndFlush(path,bytes);}
        }
        [Test] public void タイトル新規確認は取消で保存不変かつ失敗後同一計画を再試行し旧進行を保全する()
        {
            string directory=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"OlcaTitle194-"+Guid.NewGuid().ToString("N"));var io=new TitleFailIo();var store=new ClearReturnFileStore(directory,io);var session=new Olca.Core.Domain.ClearReturnSession(store);Assert.IsTrue(store.IsNewProfile);Assert.IsTrue(session.Ready);Assert.IsFalse(System.IO.Directory.Exists(directory),"タイトルの読取は未作成保存を書かない");
            var prefab=Resources.Load<GameObject>(Olca.Application.Management.BootstrapEntry.GameplayHostPrefabPath);var controller=prefab.GetComponentInChildren<Olca.Application.Dungeon.DungeonBattleController>(true);var starter=controller.CreateNewGameStarterCards();Assert.IsTrue(session.InitializeStarter(starter));byte[] before=System.IO.File.ReadAllBytes(store.ActivePath);string generation=session.Snapshot.CheckpointGeneration;int made=0,saved=0,frame=1;
            var root=new GameObject("TitleSaveChoices",typeof(RectTransform));var resources=new ResourceManager();var dialogs=new Olca.Presentation.Management.DialogManager(()=>frame);var views=new Olca.Presentation.Management.ViewManager(resources,dialogs);Olca.Presentation.Management.BootstrapTitleView title=null;Olca.Application.Management.ProgressActionOperations operations=null;
            try{
                views.Register(this,"title",ct=>System.Threading.Tasks.Task.FromResult(Olca.Presentation.Management.BootstrapTitleView.Create(root.transform,resources)),(p,c)=>{title=p.GetComponent<Olca.Presentation.Management.BootstrapTitleView>();operations=new Olca.Application.Management.ProgressActionOperations(session,()=>c.IsCurrent,()=>{made++;return starter;},()=>c.IsCurrent);title.Show(c,()=>{},()=>title.OpenNewGame(operations,dialogs,()=>saved++),true,true,null);},p=>p.GetComponent<Olca.Presentation.Management.BootstrapTitleView>().Hide());
                Assert.IsTrue(views.ShowAsync("title").GetAwaiter().GetResult().Succeeded);var create=title.transform.Find("TitleNewGame").GetComponent<Button>();create.onClick.Invoke();var popup=title.GetComponentInChildren<Olca.Presentation.Management.ProgressActionDialog>(true);Assert.Less(popup.GetComponent<Image>().color.r,.1f);Assert.AreEqual(1f,popup.GetComponent<Image>().color.a,"背面のタイトル文字を透かさない");Assert.AreEqual(Color.white,popup.Message.color);Assert.AreEqual(32,popup.Message.fontSize);var stale=popup.ConfirmButton.onClick;popup.CancelButton.onClick.Invoke();CollectionAssert.AreEqual(before,System.IO.File.ReadAllBytes(store.ActivePath));Assert.AreEqual(0,made);Assert.AreEqual(0,saved);stale.Invoke();Assert.AreEqual(0,made);
                frame++;create.onClick.Invoke();io.Fail=true;popup.ConfirmButton.onClick.Invoke();Assert.IsTrue(session.HasPendingSave);Assert.AreEqual(1,made);Assert.IsFalse(popup.CancelButton.interactable);CollectionAssert.AreEqual(before,System.IO.File.ReadAllBytes(store.ActivePath));popup.ConfirmButton.onClick.Invoke();Assert.AreEqual(1,made,"同frame二重決定で新計画を作らない");frame++;io.Fail=false;popup.ConfirmButton.onClick.Invoke();Assert.AreEqual(1,made,"再試行もスターターを再生成しない");Assert.AreEqual(1,saved);Assert.IsFalse(session.HasPendingSave);Assert.AreNotEqual(generation,session.Snapshot.CheckpointGeneration);Assert.AreEqual(20,session.Snapshot.Owned.Sum(c=>c.Count));Assert.IsTrue(System.IO.Directory.GetFiles(directory,"*",System.IO.SearchOption.AllDirectories).Any(f=>System.IO.File.ReadAllBytes(f).SequenceEqual(before)),"旧進行文書の復旧用bytesが残る");var fresh=new Olca.Core.Domain.ClearReturnSession(new ClearReturnFileStore(directory));Assert.IsTrue(fresh.Ready);Assert.AreEqual(session.Snapshot.CheckpointGeneration,fresh.Snapshot.CheckpointGeneration);views.CloseCurrent();stale.Invoke();Assert.AreEqual(1,saved);
            }finally{views.Dispose();dialogs.Dispose();resources.Dispose();UnityEngine.Object.DestroyImmediate(root);if(System.IO.Directory.Exists(directory))System.IO.Directory.Delete(directory,true);}
        }
        [Test] public void 外界決定は初回中立sample後の最初の新押下を採用し文脈再入の既保持を捨てる()
        {
            var pad=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
            try{using(var input=new UnityInputProvider()){
                input.GamepadContext=()=>"outside";input.GamepadGameplayActive=()=>true;input.StartEventCapture();
                void State(UnityEngine.InputSystem.LowLevel.GamepadState value){UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,value);UnityEngine.InputSystem.InputSystem.Update();}
                State(new UnityEngine.InputSystem.LowLevel.GamepadState());var a=new object();Assert.IsFalse(input.OutsideInteractionPressed(a));
                State(new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.East));Assert.IsTrue(input.OutsideInteractionPressed(a),"近接前にsample済みなら最初の決定を捨てない");Assert.IsFalse(input.OutsideInteractionPressed(a),"同edgeは一回だけ消費");
                var b=new object();Assert.IsFalse(input.OutsideInteractionPressed(b),"再入時の既保持は新決定にしない");State(new UnityEngine.InputSystem.LowLevel.GamepadState());Assert.IsFalse(input.OutsideInteractionPressed(b));
                State(new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.East));Assert.IsTrue(input.OutsideInteractionPressed(b));Assert.IsFalse(input.OutsideInteractionPressed(b));input.QueueSnapshot();Assert.IsFalse(input.OutsideInteractionPressed(b),"snapshotの保持状態は新決定にしない");
            }}finally{UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,new UnityEngine.InputSystem.LowLevel.GamepadState());UnityEngine.InputSystem.InputSystem.Update();UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);}
        }
        [Test] public void 空中入口名の退避はキャラ全体を避け画面内と入口方向を保つ()
        {
            var method=typeof(Olca.Presentation.Exploration.OutsideExplorationView).GetMethod("EntranceTitleOffset",BindingFlags.Static|BindingFlags.NonPublic);
            foreach(float width in new[]{1440f,1920f,3840f})foreach(float actorX in new[]{-width*.5f+150,0,width*.5f-150})foreach(float offset in new[]{-60f,60f}){
                var viewport=new Rect(-width*.5f,-540,width,1080);var actor=new Rect(actorX-128,250,256,256);var center=Mathf.Clamp(actorX+offset,viewport.xMin+176,viewport.xMax-176);var label=new Rect(center-160,340,320,42);
                float shift=(float)method.Invoke(null,new object[]{label,actor,viewport});label.position+=new Vector2(shift,0);Assert.IsFalse(label.Overlaps(actor));Assert.GreaterOrEqual(label.xMin,viewport.xMin);Assert.LessOrEqual(label.xMax,viewport.xMax);
            }
            Assert.Greater((float)method.Invoke(null,new object[]{new Rect(-220,340,320,42),new Rect(-128,250,256,256),new Rect(-960,-540,1920,1080)}),0f,"右側に空きがあれば接近方向によらず同じ側へ退避する");
            var unchanged=new Rect(-160,600,320,42);Assert.AreEqual(0f,(float)method.Invoke(null,new object[]{unchanged,new Rect(-128,0,256,256),new Rect(-960,-540,1920,1080)}),"重ならなければ移動しない");
        }

        [Test] public void 入口の目印は空中も残し実行可能時だけ現在キーを案内する()
        {
            var root=new GameObject("EntranceHintTest",typeof(RectTransform));try{
                var view=root.AddComponent<Olca.Presentation.Exploration.OutsideExplorationView>();var buttonObject=new GameObject("OutsideDungeonEntrance",typeof(RectTransform),typeof(Image),typeof(Button));buttonObject.transform.SetParent(root.transform,false);var button=buttonObject.GetComponent<Button>();button.targetGraphic=buttonObject.GetComponent<Image>();
                var hintObject=new GameObject("OutsideEntranceActionHint",typeof(RectTransform),typeof(Text));hintObject.transform.SetParent(buttonObject.transform,false);var hint=hintObject.GetComponent<Text>();
                var type=view.GetType();type.GetField("entrance",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,button);type.GetField("entranceActionHint",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,hint);var render=type.GetMethod("RenderEntranceHint",BindingFlags.Instance|BindingFlags.NonPublic);
                void Draw(bool visible,bool available,bool ground,string key)=>render.Invoke(view,new object[]{visible,available,ground,key});
                Draw(true,true,true,"Enter");Assert.IsTrue(buttonObject.activeSelf);Assert.IsTrue(button.interactable);Assert.IsTrue(hintObject.activeSelf);Assert.AreEqual("[Enter] 調べる",hint.text);
                Draw(true,false,false,"Enter");Assert.IsTrue(buttonObject.activeSelf);Assert.IsFalse(button.interactable);Assert.IsFalse(button.image.raycastTarget);Assert.IsFalse(button.image.enabled);Assert.IsFalse(hintObject.activeSelf);Assert.IsEmpty(hint.text);
                Draw(true,false,true,"Enter");Assert.IsTrue(buttonObject.activeSelf);Assert.IsTrue(button.image.raycastTarget);Assert.IsTrue(button.image.enabled);Assert.IsFalse(hintObject.activeSelf);
                Draw(true,true,true,"B / ○");Assert.AreEqual("[B / ○] 調べる",hint.text);Draw(true,true,true,"X / □");Assert.AreEqual("[X / □] 調べる",hint.text);
                Draw(true,true,true,"ミワリアテ");Assert.IsFalse(hintObject.activeSelf);Draw(false,false,true,"Enter");Assert.IsFalse(buttonObject.activeSelf);Draw(true,true,true,"Enter");Assert.IsTrue(hintObject.activeSelf);
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }

        [Test] public void 近接入口は通常移動の範囲だけで接地を要求し空中ではJump入力を奪わない()
        {
            var core=new Olca.Core.Logic.Integration.OutsideExplorationCore(Olca.Core.Logic.Integration.OutsideMovementDefinition.ValidationTerrain,Olca.Core.Logic.Integration.OutsideTraversalProfile.ValidationDash);
            Assert.IsFalse(Olca.Core.Logic.Integration.OutsideTrialRoute.CanInspect(core));
            for(int i=0;i<120;i++)core.TickFrame(1,false,false,false,false);
            Assert.IsTrue(Olca.Core.Logic.Integration.OutsideTrialRoute.CanInspect(core));core.TickFrame(0,true,true,false,false);Assert.IsFalse(core.IsGrounded);Assert.IsFalse(Olca.Core.Logic.Integration.OutsideTrialRoute.CanInspect(core));
        }
    }
}

namespace Olca.Tests.Application
{
    public sealed class OutsideItemRegistrationTests
    {
        private sealed class Store:Olca.Core.Domain.IClearReturnStore
        {
            public bool Fail;public Olca.Core.Domain.ClearReturnProfile Value=new Olca.Core.Domain.ClearReturnProfile{OutsideInventory=new Olca.Core.Domain.OutsideInventoryData{Items=new[]{new Olca.Core.Domain.OutsideItemCount{Id=Olca.Core.Domain.OutsideItemDisplayDefinition.RecoverySample.Id,Count=0}}}};
            public Olca.Core.Domain.ClearReturnProfile Read(out string error){error=null;return Value.Copy();}
            public bool TryWrite(long expected,Olca.Core.Domain.ClearReturnProfile value,out string error){error=Fail?"fixture save failure":null;if(Fail)return false;if(Value.Revision!=expected)return false;Value=value.Copy();return true;}
        }
        [Test] public void 回復薬と毒消しのHUDは別画像を使い空き枠へ戻すと表示を消す()
        {
            var root=new GameObject("ItemGraphicFixture",typeof(RectTransform));var resources=new Olca.Unity.ResourceManager();
            try{
                var panel=Olca.Presentation.Exploration.OutsideExplorationView.Create(root.transform,Resources.Load<Font>("OlcaUI/MenuText"),resources);
                var view=panel.GetComponent<Olca.Presentation.Exploration.OutsideExplorationView>();
                var heal=Olca.Core.Domain.OutsideItemDisplayDefinition.RecoverySample;var poison=Olca.Core.Domain.OutsideItemDisplayDefinition.PoisonSample;
                var inventory=new Olca.Core.Domain.OutsideInventoryData{Items=new[]{new Olca.Core.Domain.OutsideItemCount{Id=heal.Id,Count=2},new Olca.Core.Domain.OutsideItemCount{Id=poison.Id,Count=1}},Shortcuts=new[]{heal.Id,poison.Id,null,null}};
                long revision=1;view.ConfigureItemInventory(()=>inventory,()=>revision,new[]{heal,poison});
                Image Icon(int slot)=>panel.GetComponentsInChildren<Image>(true).Single(v=>v.name=="OutsideItemImage_"+slot);
                Assert.IsTrue(Icon(0).enabled);Assert.IsTrue(Icon(1).enabled);Assert.AreNotSame(Icon(0).sprite,Icon(1).sprite);
                Assert.AreEqual(FilterMode.Point,Icon(1).sprite.texture.filterMode);Assert.AreEqual(1,Icon(1).sprite.texture.mipmapCount);
                Assert.AreEqual("2",panel.GetComponentsInChildren<Text>(true).Single(v=>v.name=="OutsideItemCount_0").text);
                inventory.Shortcuts[1]=null;revision++;view.ConfigureItemInventory(()=>inventory,()=>revision,new[]{heal,poison});
                Assert.IsFalse(Icon(1).enabled);Assert.IsNull(Icon(1).sprite);
            }finally{UnityEngine.Object.DestroyImmediate(root);resources.Dispose();}
        }
        [TestCase(1920,1080)][TestCase(1440,1080)][TestCase(3840,2160)]
        public void 複合回復のHUD略記は実メニュー書体と既存小枠で全字が表示される(int width,int height)
        {
            var root=new GameObject("ItemHud264",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,height);var resources=new Olca.Unity.ResourceManager();
            try{var panel=Olca.Presentation.Exploration.OutsideExplorationView.Create(root.transform,Resources.Load<Font>("OlcaUI/MenuText"),resources);var view=panel.GetComponent<Olca.Presentation.Exploration.OutsideExplorationView>();var d=Olca.Core.Domain.OutsideItemDisplayDefinition.CombinedSample;view.ConfigureItemInventory(()=>new Olca.Core.Domain.OutsideInventoryData{Items=new[]{new Olca.Core.Domain.OutsideItemCount{Id=d.Id,Count=1}},Shortcuts=new[]{d.Id,null,null,null}},()=>1,new[]{d});var mark=panel.GetComponentsInChildren<Text>(true).Single(t=>t.name=="OutsideItemMark_0");Assert.AreEqual(d.Mark,mark.text);mark.cachedTextGenerator.Populate(mark.text,mark.GetGenerationSettings(mark.rectTransform.rect.size));Assert.GreaterOrEqual(mark.cachedTextGenerator.characterCountVisible,mark.text.Length);Assert.GreaterOrEqual(mark.rectTransform.rect.height,mark.preferredHeight);Assert.GreaterOrEqual(mark.rectTransform.rect.width,mark.preferredWidth);}
            finally{UnityEngine.Object.DestroyImmediate(root);resources.Dispose();}
        }
        [TestCase(1920,1080)][TestCase(1440,1080)][TestCase(3840,2160)]
        public async System.Threading.Tasks.Task 三種所持のアイテム登録は二ページ目でも効果案内とページ操作が交差しない(int width,int height)
        {
            var root=new GameObject("Items264",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,height);var resources=new Olca.Unity.ResourceManager();var dialogs=new Olca.Presentation.Management.DialogManager(()=>0);var views=new Olca.Presentation.Management.ViewManager(resources,dialogs);var defs=new[]{Olca.Core.Domain.OutsideItemDisplayDefinition.RecoverySample,Olca.Core.Domain.OutsideItemDisplayDefinition.PoisonSample,Olca.Core.Domain.OutsideItemDisplayDefinition.CombinedSample};var store=new Store();store.Value.OutsideInventory.Items=defs.Select(v=>new Olca.Core.Domain.OutsideItemCount{Id=v.Id,Count=1}).ToArray();var session=new Olca.Core.Domain.ClearReturnSession(store);Olca.Presentation.Management.OutsideItemRegistrationView view=null;
            try{
                views.Register(this,"items264",ct=>{var panel=new GameObject("Items264Panel",typeof(RectTransform));panel.transform.SetParent(root.transform,false);view=panel.AddComponent<Olca.Presentation.Management.OutsideItemRegistrationView>();view.Initialize(Olca.Presentation.Dungeon.UiLook.MenuFont(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")),session,defs,()=>{});return System.Threading.Tasks.Task.FromResult(panel);},(panel,context)=>view.Open(context),panel=>view.Hide());Assert.IsTrue((await views.ShowAsync("items264")).Succeeded);
                Button B(string name)=>view.GetComponentsInChildren<Button>(true).Single(b=>b.name==name);Text T(string name)=>view.GetComponentsInChildren<Text>(true).Single(t=>t.name==name);
                Rect Bounds(RectTransform rt){var c=new Vector3[4];rt.GetWorldCorners(c);return new Rect(c[0].x,c[0].y,c[2].x-c[0].x,c[2].y-c[0].y);}
                for(int page=0;page<2;page++){var scope=T("OutsideItemsScope");Canvas.ForceUpdateCanvases();Assert.GreaterOrEqual(scope.rectTransform.rect.height,scope.preferredHeight);scope.cachedTextGenerator.Populate(scope.text,scope.GetGenerationSettings(scope.rectTransform.rect.size));Assert.GreaterOrEqual(scope.cachedTextGenerator.characterCountVisible,scope.text.TrimEnd().Length,"効果案内の全文が描画される");foreach(var rt in new[]{(RectTransform)B("OutsideItemNext").transform,(RectTransform)B("RegisterOutsideItem_0").transform,T("OutsideItemsHelp").rectTransform})Assert.IsFalse(Bounds(scope.rectTransform).Overlaps(Bounds(rt)),rt.name);if(page==0)B("OutsideItemNext").onClick.Invoke();}
                StringAssert.Contains("HP+ドクケシ",B("RegisterOutsideItem_0").GetComponentInChildren<Text>().text);B("RegisterOutsideItem_0").onClick.Invoke();Assert.AreEqual(defs[2].Id,session.OutsideInventorySnapshot.Shortcuts[0]);
            }finally{views.Dispose();dialogs.Dispose();resources.Dispose();UnityEngine.Object.DestroyImmediate(root);}
        }
        [TestCase(1920,1080)][TestCase(1440,1080)][TestCase(3840,2160)]
        public async System.Threading.Tasks.Task 新能力店の三頁目でも部品を複数購入でき保存だけでは配置しない(int width,int height)
        {
            var root=new GameObject("Shop278",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,height);var resources=new Olca.Unity.ResourceManager();var dialogs=new Olca.Presentation.Management.DialogManager(()=>0);var views=new Olca.Presentation.Management.ViewManager(resources,dialogs);var store=new Store();store.Value.OutsideInventory.Currency=400;store.Value.Customization=Olca.Application.Management.TrialCustomizationDefinitions.NewGameProgress();var factory=new Olca.Application.Battle.SimpleCardFactory();var session=new Olca.Core.Domain.ClearReturnSession(store,definitions:factory.CollectionCards);var shop=Olca.Application.Management.TrialCustomizationDefinitions.OutsideShop(Olca.Application.Management.TrialCustomizationDefinitions.CatalogV2(),Olca.Application.Management.TrialCustomizationDefinitions.AbilitiesV2(),factory.CollectionCards,new Olca.Core.Domain.ClearReturnSettings());Olca.Presentation.Management.OutsideShopView view=null;int frame=0;
            try{views.Register(this,"shop278",ct=>{var panel=new GameObject("Shop278Panel",typeof(RectTransform));panel.transform.SetParent(root.transform,false);view=panel.AddComponent<Olca.Presentation.Management.OutsideShopView>();view.Initialize(Olca.Presentation.Dungeon.UiLook.MenuFont(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")),session,shop,()=>{},()=>frame);return System.Threading.Tasks.Task.FromResult(panel);},(panel,context)=>view.Open(context),panel=>view.Hide());Assert.IsTrue((await views.ShowAsync("shop278")).Succeeded);Button B(string name)=>view.GetComponentsInChildren<Button>().Single(b=>b.name==name);B("OutsideShopNext").onClick.Invoke();Assert.AreEqual(7,view.GetComponentsInChildren<Button>().Count(b=>b.name.StartsWith("OutsideShopOffer_")));B("OutsideShopNext").onClick.Invoke();Assert.AreEqual(2,view.GetComponentsInChildren<Button>().Count(b=>b.name.StartsWith("OutsideShopOffer_")));Assert.IsFalse(B("OutsideShopNext").interactable);B("OutsideShopOffer_poison-part-v2").onClick.Invoke();frame++;B("OutsideShopBuy").onClick.Invoke();frame++;B("OutsideShopBuy").onClick.Invoke();Assert.AreEqual(280,session.OutsideInventorySnapshot.Currency);Assert.AreEqual(2,session.CustomizationSnapshot.OwnedParts.Single().Count);Assert.IsEmpty(session.CustomizationSnapshot.Placements);B("OutsideShopPrevious").onClick.Invoke();Assert.IsFalse(B("OutsideShopBuy").interactable);
            }finally{views.Dispose();dialogs.Dispose();resources.Dispose();UnityEngine.Object.DestroyImmediate(root);}
        }
        [TestCase(1920,1080)][TestCase(1440,1080)][TestCase(3840,2160)]
        public async System.Threading.Tasks.Task 辺販売の頁は旧七商品を保持し切替時の選択と古い購入callbackを失効する(int width,int height)
        {
            var root=new GameObject("Shop277",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,height);var resources=new Olca.Unity.ResourceManager();var dialogs=new Olca.Presentation.Management.DialogManager(()=>0);var views=new Olca.Presentation.Management.ViewManager(resources,dialogs);var store=new Store();store.Value.OutsideInventory.Currency=400;store.Value.Customization=Olca.Application.Management.TrialCustomizationDefinitions.NewGameProgress();var factory=new Olca.Application.Battle.SimpleCardFactory();var session=new Olca.Core.Domain.ClearReturnSession(store,definitions:factory.CollectionCards);var shop=Olca.Application.Management.TrialCustomizationDefinitions.OutsideShop(Olca.Application.Management.TrialCustomizationDefinitions.CatalogV2(),Olca.Application.Management.TrialCustomizationDefinitions.Abilities(),factory.CollectionCards,new Olca.Core.Domain.ClearReturnSettings());Olca.Presentation.Management.OutsideShopView view=null;int frame=0;
            try{views.Register(this,"shop277",ct=>{var panel=new GameObject("Shop277Panel",typeof(RectTransform));panel.transform.SetParent(root.transform,false);view=panel.AddComponent<Olca.Presentation.Management.OutsideShopView>();view.Initialize(Olca.Presentation.Dungeon.UiLook.MenuFont(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")),session,shop,()=>{},()=>frame);return System.Threading.Tasks.Task.FromResult(panel);},(panel,context)=>view.Open(context),panel=>view.Hide());Assert.IsTrue((await views.ShowAsync("shop277")).Succeeded);
                Button B(string name)=>view.GetComponentsInChildren<Button>().Single(b=>b.name==name);Assert.AreEqual(7,view.GetComponentsInChildren<Button>().Count(b=>b.name.StartsWith("OutsideShopOffer_")));B("OutsideShopOffer_heal").onClick.Invoke();var stale=B("OutsideShopBuy").onClick;B("OutsideShopNext").onClick.Invoke();Assert.IsFalse(B("OutsideShopBuy").interactable);Assert.AreEqual(4,view.GetComponentsInChildren<Button>().Count(b=>b.name.StartsWith("OutsideShopOffer_")));stale.Invoke();Assert.AreEqual(400,session.OutsideInventorySnapshot.Currency);
                var buyRect=(RectTransform)B("OutsideShopBuy").transform;foreach(var name in new[]{"OutsideShopFunds","OutsideShopBack"}){var footer=(RectTransform)B(name).transform;Assert.Greater(buyRect.anchoredPosition.y-buyRect.rect.height/2,footer.anchoredPosition.y+footer.rect.height/2,"購入と下段の矩形を分離する");}
                B("OutsideShopOffer_board-edge-v2-0").onClick.Invoke();frame++;B("OutsideShopBuy").onClick.Invoke();Assert.AreEqual(300,session.OutsideInventorySnapshot.Currency);Assert.AreEqual(9,session.CustomizationSnapshot.UnlockedCells.Length);Assert.IsFalse(B("OutsideShopBuy").interactable);B("OutsideShopPrevious").onClick.Invoke();Assert.AreEqual(7,view.GetComponentsInChildren<Button>().Count(b=>b.name.StartsWith("OutsideShopOffer_")));Assert.IsFalse(B("OutsideShopBuy").interactable);
            }finally{views.Dispose();dialogs.Dispose();resources.Dispose();UnityEngine.Object.DestroyImmediate(root);}
        }
        [TestCase(1920,1080)][TestCase(1440,1080)][TestCase(3840,2160)]
        public async System.Threading.Tasks.Task 割合回復の七商品店は三行と操作先を保ち購入登録保存できる(int width,int height)
        {
            var root=new GameObject("Shop264",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,height);var resources=new Olca.Unity.ResourceManager();var dialogs=new Olca.Presentation.Management.DialogManager(()=>0);var views=new Olca.Presentation.Management.ViewManager(resources,dialogs);var store=new Store();store.Value.OutsideInventory.Currency=10;var factory=new Olca.Application.Battle.SimpleCardFactory();var session=new Olca.Core.Domain.ClearReturnSession(store,definitions:factory.CollectionCards);var catalog=Olca.Application.Management.TrialCustomizationDefinitions.Catalog();var shop=Olca.Application.Management.TrialCustomizationDefinitions.OutsideShop(catalog,Olca.Application.Management.TrialCustomizationDefinitions.Abilities(),factory.CollectionCards,new Olca.Core.Domain.ClearReturnSettings());Olca.Presentation.Management.OutsideShopView view=null;
            try{
                CollectionAssert.AreEqual(new[]{"heal","poison-limited-v1","fire-part-v1","quality-accessory-v1","fire-sword-v1","combined-recovery-v1","percent-recovery-v1"},shop.Offers.Select(v=>v.Id));
                views.Register(this,"shop264",ct=>{var panel=new GameObject("Shop264Panel",typeof(RectTransform));panel.transform.SetParent(root.transform,false);view=panel.AddComponent<Olca.Presentation.Management.OutsideShopView>();view.Initialize(Olca.Presentation.Dungeon.UiLook.MenuFont(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")),session,shop,()=>{});return System.Threading.Tasks.Task.FromResult(panel);},(panel,context)=>view.Open(context),panel=>view.Hide());Assert.IsTrue((await views.ShowAsync("shop264")).Succeeded);
                Button B(string name)=>view.GetComponentsInChildren<Button>(true).Single(b=>b.name==name);foreach(var label in view.GetComponentsInChildren<Text>(true).Where(v=>v.name.StartsWith("OutsideShopOffer_")&&v.name.EndsWith("Label")))Assert.GreaterOrEqual(label.rectTransform.rect.height,label.preferredHeight,label.name);
                Canvas.ForceUpdateCanvases();Rect Bounds(RectTransform rect){var corners=new Vector3[4];rect.GetWorldCorners(corners);return new Rect(corners[0],corners[2]-corners[0]);}
                var controls=view.GetComponentsInChildren<RectTransform>(true).Where(v=>v.name.StartsWith("OutsideShopOffer_")&&!v.name.EndsWith("Label")||new[]{"OutsideShopSelection","OutsideShopStatus","OutsideShopBuy","OutsideShopFunds","OutsideShopBack","OutsideShopGuide"}.Contains(v.name)).ToArray();for(int i=0;i<controls.Length;i++)for(int j=i+1;j<controls.Length;j++)Assert.IsFalse(Bounds(controls[i]).Overlaps(Bounds(controls[j])),controls[i].name+" / "+controls[j].name);
                B("OutsideShopOffer_percent-recovery-v1").onClick.Invoke();Assert.AreSame(B("OutsideShopBuy"),B("OutsideShopOffer_percent-recovery-v1").navigation.selectOnDown);Assert.AreSame(B("OutsideShopOffer_percent-recovery-v1"),B("OutsideShopOffer_quality-accessory-v1").navigation.selectOnDown);B("OutsideShopBuy").onClick.Invoke();Assert.AreEqual(7,session.OutsideInventorySnapshot.Currency);var d=Olca.Core.Domain.OutsideItemDisplayDefinition.PercentSample;Assert.AreEqual(1,session.OutsideInventorySnapshot.Items.Single(v=>v.Id==d.Id).Count);Assert.IsTrue(session.TryAssignOutsideItem(0,d.Id,new[]{d}));Assert.AreEqual(d.Id,session.OutsideInventorySnapshot.Shortcuts[0]);Assert.AreEqual(d.Id,new Olca.Core.Domain.ClearReturnSession(store).OutsideInventorySnapshot.Shortcuts[0]);
            }finally{views.Dispose();dialogs.Dispose();resources.Dispose();UnityEngine.Object.DestroyImmediate(root);}
        }
        [TestCase(1920,1080)][TestCase(1440,1080)][TestCase(3840,2160)]
        public async System.Threading.Tasks.Task 現行試用ショップの六商品は複合回復を購入登録でき旧五商品の順序を維持する(int width,int height)
        {
            var root=new GameObject("Shop264",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,height);var resources=new Olca.Unity.ResourceManager();var dialogs=new Olca.Presentation.Management.DialogManager(()=>0);var views=new Olca.Presentation.Management.ViewManager(resources,dialogs);var store=new Store();store.Value.OutsideInventory.Currency=10;var factory=new Olca.Application.Battle.SimpleCardFactory();var session=new Olca.Core.Domain.ClearReturnSession(store,definitions:factory.CollectionCards);var catalog=Olca.Application.Management.TrialCustomizationDefinitions.Catalog();var shop=Olca.Application.Management.TrialCustomizationDefinitions.OutsideShop(catalog,Olca.Application.Management.TrialCustomizationDefinitions.Abilities(),factory.CollectionCards,new Olca.Core.Domain.ClearReturnSettings());shop=new Olca.Core.Domain.OutsideShopDefinition(shop.Id,shop.Offers.Where(v=>v.Id!="percent-recovery-v1"),catalog);Olca.Presentation.Management.OutsideShopView view=null;
            try{
                CollectionAssert.AreEqual(new[]{"heal","poison-limited-v1","fire-part-v1","quality-accessory-v1","fire-sword-v1","combined-recovery-v1"},shop.Offers.Select(v=>v.Id));
                views.Register(this,"shop264",ct=>{var panel=new GameObject("Shop264Panel",typeof(RectTransform));panel.transform.SetParent(root.transform,false);view=panel.AddComponent<Olca.Presentation.Management.OutsideShopView>();view.Initialize(Olca.Presentation.Dungeon.UiLook.MenuFont(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")),session,shop,()=>{});return System.Threading.Tasks.Task.FromResult(panel);},(panel,context)=>view.Open(context),panel=>view.Hide());Assert.IsTrue((await views.ShowAsync("shop264")).Succeeded);
                Button B(string name)=>view.GetComponentsInChildren<Button>(true).Single(b=>b.name==name);foreach(var label in view.GetComponentsInChildren<Text>(true).Where(v=>v.name.StartsWith("OutsideShopOffer_")&&v.name.EndsWith("Label")))Assert.GreaterOrEqual(label.rectTransform.rect.height,label.preferredHeight,label.name);
                B("OutsideShopOffer_combined-recovery-v1").onClick.Invoke();B("OutsideShopBuy").onClick.Invoke();Assert.AreEqual(7,session.OutsideInventorySnapshot.Currency);var d=Olca.Core.Domain.OutsideItemDisplayDefinition.CombinedSample;Assert.AreEqual(1,session.OutsideInventorySnapshot.Items.Single(v=>v.Id==d.Id).Count);Assert.IsTrue(session.TryAssignOutsideItem(0,d.Id,new[]{d}));Assert.AreEqual(d.Id,session.OutsideInventorySnapshot.Shortcuts[0]);Assert.AreEqual(d.Id,new Olca.Core.Domain.ClearReturnSession(store).OutsideInventorySnapshot.Shortcuts[0]);
            }finally{views.Dispose();dialogs.Dispose();resources.Dispose();UnityEngine.Object.DestroyImmediate(root);}
        }
        [TestCase(5)][TestCase(6)] public async System.Threading.Tasks.Task 外界カード商品は二行配置と所持上限案内を保ち通常購入できる(int count)
        {
            var root=new GameObject("Shop245",typeof(RectTransform));var resources=new Olca.Unity.ResourceManager();var dialogs=new Olca.Presentation.Management.DialogManager(()=>0);var views=new Olca.Presentation.Management.ViewManager(resources,dialogs);var factory=new Olca.Application.Battle.SimpleCardFactory();var definitions=factory.CollectionCards;var store=new Store();store.Value.OutsideInventory.Currency=10;var session=new Olca.Core.Domain.ClearReturnSession(store,definitions:definitions);var catalog=Olca.Application.Management.TrialCustomizationDefinitions.Catalog();var abilities=Olca.Application.Management.TrialCustomizationDefinitions.Abilities();var current=Olca.Application.Management.TrialCustomizationDefinitions.OutsideShop(catalog,abilities,definitions,new Olca.Core.Domain.ClearReturnSettings());var shop=new Olca.Core.Domain.OutsideShopDefinition(current.Id,current.Offers.Where(v=>v.Id!="combined-recovery-v1"&&v.Id!="percent-recovery-v1"),catalog);if(count==6)shop=new Olca.Core.Domain.OutsideShopDefinition(shop.Id,shop.Offers.Concat(new[]{Olca.Core.Domain.OutsideShopOffer.ForCard("extra",factory.CreateById("sword"),2,1,1)}),catalog);Olca.Presentation.Management.OutsideShopView view=null;
            try{Assert.AreEqual(count,shop.Offers.Count);views.Register(this,"shop245",ct=>{var panel=new GameObject("Shop245",typeof(RectTransform));panel.transform.SetParent(root.transform,false);view=panel.AddComponent<Olca.Presentation.Management.OutsideShopView>();view.Initialize(Olca.Presentation.Dungeon.UiLook.MenuFont(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")),session,shop,()=>{});return System.Threading.Tasks.Task.FromResult(panel);},(panel,context)=>view.Open(context),panel=>view.Hide());Assert.IsTrue((await views.ShowAsync("shop245")).Succeeded);Button B(string n)=>view.GetComponentsInChildren<Button>(true).Single(b=>b.name==n);Assert.AreSame(B("OutsideShopOffer_fire-sword-v1"),B("OutsideShopOffer_poison-limited-v1").navigation.selectOnDown);foreach(var label in view.GetComponentsInChildren<Text>(true).Where(v=>v.name.StartsWith("OutsideShopOffer_")&&v.name.EndsWith("Label")))Assert.GreaterOrEqual(label.rectTransform.rect.height,label.preferredHeight,label.name);B("OutsideShopOffer_fire-sword-v1").onClick.Invoke();StringAssert.Contains("トークン",view.GetComponentsInChildren<Text>(true).Single(t=>t.name=="OutsideShopStatus").text);B("OutsideShopBuy").onClick.Invoke();Assert.AreEqual(7,session.OutsideInventorySnapshot.Currency);Assert.AreEqual(1,session.Snapshot.Owned.Single(v=>v.Id=="fire_sword").Count);}
            finally{views.Dispose();dialogs.Dispose();resources.Dispose();UnityEngine.Object.DestroyImmediate(root);}
        }
        [Test] public async System.Threading.Tasks.Task 外界店の四商品販売は失敗と売切れを守り装飾品購入後も既存一式取得を失わせない()
        {
            var root=new GameObject("Shop236",typeof(RectTransform));var resources=new Olca.Unity.ResourceManager();var dialogs=new Olca.Presentation.Management.DialogManager(()=>0);var views=new Olca.Presentation.Management.ViewManager(resources,dialogs);var store=new Store();store.Value.OutsideInventory.Currency=10;var session=new Olca.Core.Domain.ClearReturnSession(store);var catalog=Olca.Application.Management.TrialCustomizationDefinitions.Catalog();var abilities=Olca.Application.Management.TrialCustomizationDefinitions.Abilities();var current=Olca.Application.Management.TrialCustomizationDefinitions.OutsideShop(catalog,abilities);var shop=new Olca.Core.Domain.OutsideShopDefinition(current.Id,current.Offers.Where(v=>v.Id!="combined-recovery-v1"&&v.Id!="percent-recovery-v1"),catalog);Olca.Presentation.Management.OutsideShopView view=null;int frame=0;
            try{Assert.AreEqual(4,shop.Offers.Count);Assert.AreEqual(2,Olca.Application.Management.TrialCustomizationDefinitions.OutsideShop(catalog,null).Offers.Count);Assert.AreEqual(2,Olca.Application.Management.TrialCustomizationDefinitions.OutsideShop(null,abilities).Offers.Count);views.Register(this,"shop",ct=>{var panel=new GameObject("Shop",typeof(RectTransform));panel.transform.SetParent(root.transform,false);view=panel.AddComponent<Olca.Presentation.Management.OutsideShopView>();view.Initialize(Olca.Presentation.Dungeon.UiLook.MenuFont(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")),session,shop,()=>{},()=>frame);return System.Threading.Tasks.Task.FromResult(panel);},(panel,context)=>view.Open(context),panel=>view.Hide());Assert.IsTrue((await views.ShowAsync("shop")).Succeeded);Button B(string name)=>view.GetComponentsInChildren<Button>(true).Single(b=>b.name==name);foreach(var label in view.GetComponentsInChildren<Text>(true).Where(v=>v.name.StartsWith("OutsideShopOffer_")&&v.name.EndsWith("Label"))){Assert.AreSame(Resources.Load<Font>("OlcaUI/MenuText"),label.font,"実製品メニュー書体で測る");Assert.GreaterOrEqual(label.rectTransform.rect.height,label.preferredHeight,"在庫まで4行が収まる: "+label.name);Assert.GreaterOrEqual(label.rectTransform.rect.width,label.preferredWidth,"商品名と在庫が意図せず折返さない: "+label.name);}Assert.AreSame(B("OutsideShopOffer_quality-accessory-v1"),B("OutsideShopOffer_fire-part-v1").navigation.selectOnRight);Assert.AreSame(B("OutsideShopOffer_fire-part-v1"),B("OutsideShopOffer_heal").navigation.selectOnDown);B("OutsideShopOffer_fire-part-v1").onClick.Invoke();Assert.AreSame(B("OutsideShopBuy"),B("OutsideShopOffer_fire-part-v1").navigation.selectOnDown);StringAssert.Contains("パーツ",view.GetComponentsInChildren<Text>(true).Single(v=>v.name=="OutsideShopOffer_fire-part-v1Label").text);store.Fail=true;frame++;B("OutsideShopBuy").onClick.Invoke();Assert.AreEqual(10,session.OutsideInventorySnapshot.Currency);Assert.IsNull(session.Snapshot.Customization);store.Fail=false;frame++;B("OutsideShopBuy").onClick.Invoke();Assert.AreEqual(6,session.OutsideInventorySnapshot.Currency);Assert.AreEqual(1,session.CustomizationSnapshot.OwnedParts.Single().Count);var status=view.GetComponentsInChildren<Text>(true).Single(v=>v.name=="OutsideShopStatus");StringAssert.Contains("装備・パーツ",status.text);Assert.GreaterOrEqual(status.rectTransform.rect.height,status.preferredHeight,"購入後の配置案内が収まる");Assert.IsFalse(B("OutsideShopBuy").interactable);Assert.AreEqual(0,session.CustomizationSnapshot.Placements.Length);B("OutsideShopOffer_quality-accessory-v1").onClick.Invoke();frame++;B("OutsideShopBuy").onClick.Invoke();Assert.AreEqual(1,session.OutsideInventorySnapshot.Currency);CollectionAssert.AreEqual(new[]{Olca.Application.Management.TrialCustomizationDefinitions.QualityAccessory},session.CustomizationSnapshot.OwnedAccessoryIds);Assert.IsEmpty(session.CustomizationSnapshot.EquippedAccessoryIds);Assert.IsFalse(B("OutsideShopBuy").interactable);var accessoryStatus=view.GetComponentsInChildren<Text>(true).Single(v=>v.name=="OutsideShopStatus");Assert.GreaterOrEqual(accessoryStatus.rectTransform.rect.height,accessoryStatus.preferredHeight);views.CloseCurrent();
                var definition=Olca.Application.Management.TrialCustomizationDefinitions.Provider().Resolve(new Olca.Core.Logic.Customization.CustomizationAcquisitionContext(null));Assert.IsTrue(session.TryPrepareCustomizationAcquisition(catalog,definition),session.Error);var plan=session.FindCustomizationAcquisition(definition.Snapshot.ContextId);Assert.AreEqual(1,plan.Candidates.Length,"パーツ購入で既存一式候補を失わない");Assert.IsTrue(session.TryClaimCustomizationAcquisition(catalog,plan.ContextId,plan.Candidates[0].RequestId),session.Error);Assert.AreEqual(3,session.CustomizationSnapshot.OwnedParts.Single().Count);Assert.AreEqual(2,session.CustomizationSnapshot.OwnedAccessoryIds.Length);Assert.AreEqual(1,session.CustomizationSnapshot.OwnedUnlockItems.Single().Count);long revision=session.Snapshot.Revision;Assert.IsTrue(session.TryClaimCustomizationAcquisition(catalog,plan.ContextId,plan.Candidates[0].RequestId));Assert.AreEqual(revision,session.Snapshot.Revision);Assert.AreEqual(3,new Olca.Core.Domain.ClearReturnSession(store).CustomizationSnapshot.OwnedParts.Single().Count);
            }finally{views.Dispose();dialogs.Dispose();resources.Dispose();UnityEngine.Object.DestroyImmediate(root);}
        }
        [Test] public async System.Threading.Tasks.Task 外界店Viewは旧クリックと同frame二重購入を拒否して保存失敗後に再確定できる()
        {
            var root=new GameObject("Shop233",typeof(RectTransform));var resources=new Olca.Unity.ResourceManager();var dialogs=new Olca.Presentation.Management.DialogManager(()=>0);var views=new Olca.Presentation.Management.ViewManager(resources,dialogs);var owner=new object();var store=new Store();var session=new Olca.Core.Domain.ClearReturnSession(store);Olca.Presentation.Management.OutsideShopView view=null;int frame=0,closed=0;bool alive=true;
            try{views.Register(owner,"shop",ct=>{var panel=new GameObject("Shop",typeof(RectTransform));panel.transform.SetParent(root.transform,false);view=panel.AddComponent<Olca.Presentation.Management.OutsideShopView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),session,Olca.Core.Domain.OutsideShopDefinition.TrialLimited,()=>closed++,()=>frame,()=>alive);return System.Threading.Tasks.Task.FromResult(panel);},(panel,context)=>view.Open(context),panel=>view.Hide());Assert.IsTrue((await views.ShowAsync("shop")).Succeeded);StringAssert.Contains("在庫 2 / 2",view.GetComponentsInChildren<Text>(true).Single(v=>v.name=="OutsideShopOffer_poison-limited-v1Label").text);
                Button B(string name)=>view.GetComponentsInChildren<Button>(true).Single(b=>b.name==name);var old=B("OutsideShopFunds").onClick;old.Invoke();Assert.AreEqual(10,session.OutsideInventorySnapshot.Currency);old.Invoke();Assert.AreEqual(10,session.OutsideInventorySnapshot.Currency);B("OutsideShopOffer_heal").onClick.Invoke();Assert.AreSame(B("OutsideShopOffer_poison-limited-v1"),B("OutsideShopOffer_heal").navigation.selectOnRight);Assert.AreSame(B("OutsideShopBuy"),B("OutsideShopOffer_heal").navigation.selectOnDown);frame++;store.Fail=true;B("OutsideShopBuy").onClick.Invoke();Assert.AreEqual(10,session.OutsideInventorySnapshot.Currency);Assert.IsFalse(session.HasPendingSave);var previous=B("OutsideShopBuy").onClick;frame++;store.Fail=false;previous.Invoke();Assert.AreEqual(8,session.OutsideInventorySnapshot.Currency);B("OutsideShopBuy").onClick.Invoke();Assert.AreEqual(8,session.OutsideInventorySnapshot.Currency);Assert.AreEqual(1,session.OutsideInventorySnapshot.Items.Single(v=>v.Id==Olca.Core.Domain.OutsideRecoveryItemDefinition.Provisional.Id).Count);alive=false;frame++;B("OutsideShopBuy").onClick.Invoke();Assert.AreEqual(8,session.OutsideInventorySnapshot.Currency);alive=true;var back=B("OutsideShopBack").onClick;views.CloseCurrent();back.Invoke();previous.Invoke();Assert.AreEqual(0,closed);Assert.AreEqual(8,new Olca.Core.Domain.ClearReturnSession(store).OutsideInventorySnapshot.Currency);
            }finally{views.Dispose();dialogs.Dispose();resources.Dispose();UnityEngine.Object.DestroyImmediate(root);}
        }
        [Test] public async System.Threading.Tasks.Task 登録Viewは旧描画と旧世代callbackを無効化し0個の登録と失敗再試行を守る()
        {
            var root=new GameObject("InventoryViewFixture",typeof(RectTransform));var resources=new ResourceManager();var dialogs=new Olca.Presentation.Management.DialogManager(()=>17);var views=new Olca.Presentation.Management.ViewManager(resources,dialogs);var store=new Store();var session=new Olca.Core.Domain.ClearReturnSession(store);Olca.Presentation.Management.OutsideItemRegistrationView view=null;
            try{
                views.Register(this,"items",ct=>{var panel=new GameObject("Items",typeof(RectTransform));panel.transform.SetParent(root.transform,false);view=panel.AddComponent<Olca.Presentation.Management.OutsideItemRegistrationView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),session,new[]{Olca.Core.Domain.OutsideItemDisplayDefinition.RecoverySample},()=>views.CloseCurrent());return System.Threading.Tasks.Task.FromResult(panel);},(p,c)=>view.Open(c),p=>p.GetComponent<Olca.Presentation.Management.OutsideItemRegistrationView>().Hide());
                Assert.IsTrue((await views.ShowAsync("items")).Succeeded);Button B(string name)=>view.GetComponentsInChildren<Button>().Single(b=>b.name==name);var old=B("RegisterOutsideItem_0").onClick;B("OutsideItemSlot_1").onClick.Invoke();old.Invoke();Assert.AreEqual(0,session.InventoryRevision,"旧描画が新slotへ作用しない");store.Fail=true;B("RegisterOutsideItem_0").onClick.Invoke();Assert.IsTrue(session.HasPendingSave);Assert.IsNull(session.OutsideInventorySnapshot.Shortcuts[1]);Assert.IsTrue(B("RetryOutsideItemsSave").interactable);store.Fail=false;B("RetryOutsideItemsSave").onClick.Invoke();Assert.AreEqual(Olca.Core.Domain.OutsideItemDisplayDefinition.RecoverySample.Id,session.OutsideInventorySnapshot.Shortcuts[1]);Assert.AreEqual(0,session.OutsideInventorySnapshot.Items[0].Count);Assert.AreEqual(1,session.InventoryRevision);var previous=B("RegisterOutsideItem_0").onClick;views.CloseCurrent();previous.Invoke();Assert.AreEqual(1,session.InventoryRevision);Assert.IsTrue((await views.ShowAsync("items")).Succeeded);previous.Invoke();Assert.AreEqual(1,session.InventoryRevision);Assert.AreEqual(Olca.Core.Domain.OutsideItemDisplayDefinition.RecoverySample.Id,session.OutsideInventorySnapshot.Shortcuts[1]);
            }finally{views.Dispose();dialogs.Dispose();resources.Dispose();UnityEngine.Object.DestroyImmediate(root);}
        }
    }
    public sealed class OutsideDefensiveField238Tests
    {
        [TestCase(-1f)][TestCase(1f)]
        public void SharedFieldFollowsBodyAndClearsWithoutChangingActor(float facing)
        {
            var root=new GameObject("Barrier238",typeof(RectTransform));var body=new GameObject("Body",typeof(RectTransform),typeof(Image));body.transform.SetParent(root.transform,false);var image=body.GetComponent<Image>();var resources=new ResourceManager();
            var view=root.AddComponent<Olca.Presentation.Exploration.OutsideExplorationView>();var type=view.GetType();const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            void Field(string name,object value)=>type.GetField(name,flags).SetValue(view,value);
            void Render(bool barrier,bool aura)=>type.GetMethod("RenderOutsideDefensiveField",flags).Invoke(view,new object[]{barrier,aura});
            try{
                image.sprite=resources.GetShared<Sprite>("OlcaTraversal/WallSlide_01");Assert.NotNull(image.sprite);image.rectTransform.anchoredPosition=new Vector2(300,100);image.rectTransform.localScale=new Vector3(facing,1,1);Field("player",image);Field("pixelsPerWorldUnit",100f);
                Render(true,false);var layer=(Image)type.GetField("outsideDefensiveField",flags).GetValue(view);Assert.IsTrue(layer.enabled);Assert.IsFalse(layer.raycastTarget);Assert.AreEqual("defensive-field/Barrier",layer.sprite.name);Assert.Less(layer.transform.GetSiblingIndex(),image.transform.GetSiblingIndex());Assert.AreEqual(.55f,layer.color.a);
                var bounds=Olca.Presentation.Effects.DefensiveFieldVisual.GetLocalBodyBounds(image.sprite);Assert.AreEqual(image.rectTransform.anchoredPosition+new Vector2(bounds.center.x*facing,bounds.center.y+bounds.size.y*.1f)*100,layer.rectTransform.anchoredPosition);Assert.AreEqual(bounds.size.y*115,layer.rectTransform.sizeDelta.y,.001f);
                image.rectTransform.anchoredPosition+=new Vector2(50,90);Render(true,false);Assert.AreEqual(image.rectTransform.anchoredPosition.y+(bounds.center.y+bounds.size.y*.1f)*100,layer.rectTransform.anchoredPosition.y,.001f);
                Render(false,false);Assert.IsFalse(layer.enabled);Assert.IsNull(layer.sprite);Assert.IsNull(type.GetField("outsideDefensiveAssets",flags).GetValue(view));
                Render(false,true);Assert.AreEqual("defensive-field/Aura",layer.sprite.name);Render(true,true);Assert.IsFalse(layer.enabled);
                Render(true,false);view.Hide();Assert.IsFalse(layer.enabled);Assert.IsNull(layer.sprite);Assert.IsNull(type.GetField("outsideDefensiveAssets",flags).GetValue(view));root.SetActive(true);Render(true,false);
            }finally{UnityEngine.Object.DestroyImmediate(root);resources.Dispose();}
        }
    }

}
