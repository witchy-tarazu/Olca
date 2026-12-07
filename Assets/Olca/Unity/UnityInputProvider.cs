using Olca.Core.Interfaces;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace Olca.Unity
{
    /// <summary>OSによる指の取消をUIクリックへ転用しない。指ごとのEventSystemデータだけを取消す。</summary>
    public sealed class TouchUiCancelGuard : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IPointerUpHandler
    {
        private static readonly HashSet<TouchUiCancelGuard> active=new HashSet<TouchUiCancelGuard>();
        private static readonly Dictionary<(int Device,int Finger),int> canceled=new Dictionary<(int,int),int>();
        public static bool IsTouchPointer(UnityEngine.EventSystems.PointerEventData data)=>
            data is UnityEngine.InputSystem.UI.ExtendedPointerEventData touch && touch.device is Touchscreen;
        public static int PressedTouchCount()
        {
            int count=0;
            foreach(var device in InputSystem.devices)if(device is Touchscreen screen)
                foreach(var touch in screen.touches)if(touch.press.isPressed)count++;
            return count;
        }
        public static void BeginTouch(int deviceId,int touchId){canceled.Remove((deviceId,touchId));}
        private readonly Dictionary<int,UnityEngine.EventSystems.PointerEventData> presses=new Dictionary<int,UnityEngine.EventSystems.PointerEventData>();
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData data)
        {
            if(data==null)return;
            if(data is UnityEngine.InputSystem.UI.ExtendedPointerEventData touch && touch.device!=null &&
                canceled.TryGetValue((touch.device.deviceId,touch.touchId),out var frame) && frame>=Time.frameCount-1)
                data.eligibleForClick=false;
            presses[data.pointerId]=data;active.Add(this);
        }
        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData data)
        {
            if(data!=null)presses.Remove(data.pointerId);
            if(data is UnityEngine.InputSystem.UI.ExtendedPointerEventData touch && touch.device!=null)canceled.Remove((touch.device.deviceId,touch.touchId));
            if(presses.Count==0)active.Remove(this);
        }
        public static void CancelTouch(int deviceId,int touchId)
        {
            // 同一Input更新内の押下→取消は、EventSystemのPointerDownより先に届くことがある。
            foreach(var key in canceled.Where(v=>v.Value<Time.frameCount-1).Select(v=>v.Key).ToArray())canceled.Remove(key);
            canceled[(deviceId,touchId)]=Time.frameCount;
            foreach(var guard in active.ToArray()) foreach(var data in guard.presses.Values)
                if(data is UnityEngine.InputSystem.UI.ExtendedPointerEventData touch && touch.device?.deviceId==deviceId && touch.touchId==touchId)
                    data.eligibleForClick=false;
        }
        public static void CancelAll()
        {
            foreach(var guard in active.ToArray())foreach(var data in guard.presses.Values)data.eligibleForClick=false;
        }
        private void OnDisable()
        {
            foreach(var data in presses.Values)data.eligibleForClick=false;presses.Clear();active.Remove(this);
        }
    }

    /// <summary>
    /// UnityEngine.Inputを使用した入力プロバイダー
    /// </summary>
    public class UnityInputProvider : IInputProvider, System.IDisposable
    {
        private readonly List<TimestampedLogicalInput> events = new List<TimestampedLogicalInput>();
        private readonly Dictionary<ButtonControl, bool> buttons = new Dictionary<ButtonControl, bool>();
        private readonly HashSet<InputDevice> blockedGamepads=new HashSet<InputDevice>();
        private readonly Dictionary<InputDevice, UnityEngine.Vector2> sticks = new Dictionary<InputDevice, UnityEngine.Vector2>();
        private Olca.Core.Logic.Integration.LogicalInput eventState = new Olca.Core.Logic.Integration.LogicalInput();
        private readonly Olca.Core.Logic.Integration.TouchMovementState touchMovement = new Olca.Core.Logic.Integration.TouchMovementState();
        private readonly HashSet<long> physicalTouches = new HashSet<long>();
        private readonly HashSet<long> blockedTouches = new HashSet<long>();
        private bool touchMovementEnabled;
        public bool SetTouchMovementEnabled(bool enabled)
        {
            if(touchMovementEnabled==enabled) return false;
            touchMovementEnabled=enabled; QueueSnapshot(); return true;
        }
        private static long TouchKey(InputDevice device,int id) => ((long)device.deviceId<<32)|(uint)id;
        private static bool IsTouchOverUi(UnityEngine.Vector2 position)
        {
            var system=UnityEngine.EventSystems.EventSystem.current;
            if(system==null) return false;
            var hits=new List<UnityEngine.EventSystems.RaycastResult>();
            system.RaycastAll(new UnityEngine.EventSystems.PointerEventData(system){position=position},hits);
            if(hits.Count>0) {
                var button=hits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>();
                if(button!=null&&button.GetComponent<TouchUiCancelGuard>()==null)button.gameObject.AddComponent<TouchUiCancelGuard>();
            }
            return hits.Count>0;
        }
        private void SnapshotTouches()
        {
            TouchUiCancelGuard.CancelAll();
            touchMovement.Clear(); physicalTouches.Clear(); blockedTouches.Clear();
            foreach(var screen in InputSystem.devices.OfType<Touchscreen>().Where(screen=>screen.enabled))
                foreach(var touch in screen.touches) if(touch.press.isPressed) {
                    long id=TouchKey(screen,touch.touchId.ReadValue()); physicalTouches.Add(id); blockedTouches.Add(id);
                    TouchUiCancelGuard.CancelTouch(screen.deviceId,touch.touchId.ReadValue());
                }
        }
        private void CaptureTouches(InputEventPtr evt,Touchscreen screen,out float down,out bool canceled)
        {
            down=0;canceled=false;
            var seen=new HashSet<int>();
            // 単指TouchStateイベントはprimaryTouchにだけマップされる。全画面状態も同じ入口で読む。
            foreach(var touch in screen.touches.Prepend(screen.primaryTouch)) {
                if(!touch.touchId.ReadValueFromEvent(evt,out int finger)||finger<=0||!seen.Add(finger)||
                    !touch.phase.ReadValueFromEvent(evt,out var phase)) continue;
                long id=TouchKey(screen,finger); int previous=touchMovement.Direction;
                if(phase==UnityEngine.InputSystem.TouchPhase.Began) {
                    TouchUiCancelGuard.BeginTouch(screen.deviceId,finger);
                    physicalTouches.Add(id);
                    if(!blockedTouches.Contains(id)) {
                        touch.position.ReadValueFromEvent(evt,out var position);
                        bool overUi=IsTouchOverUi(position);
                        if(touchMovementEnabled&&!overUi) touchMovement.Press(id,position.x<Screen.width*.5f?-1:1);
                        else blockedTouches.Add(id);
                    }
                } else if(phase==UnityEngine.InputSystem.TouchPhase.Ended||phase==UnityEngine.InputSystem.TouchPhase.Canceled) {
                    if(phase==UnityEngine.InputSystem.TouchPhase.Canceled)TouchUiCancelGuard.CancelTouch(screen.deviceId,finger);
                    canceled|=phase==UnityEngine.InputSystem.TouchPhase.Canceled && touchMovement.Contains(id);
                    physicalTouches.Remove(id);blockedTouches.Remove(id);touchMovement.Release(id);
                }
                if(touchMovement.Direction!=previous&&touchMovement.Direction!=0) down=touchMovement.Direction;
            }
        }
        private bool capturing,focusResnapshotPending;
        public bool IsFocusResynchronizing=>focusResnapshotPending;
        private double eventClockOffset;
        private long pointerReleaseTimestamp;
        private int pointerReleaseRenderFrame = -1;
        // UIのクリック通知はUpdate中に届く。物理イベントがないプログラム操作は呼出時刻を使う。
        public long PointerClickTimestamp => pointerReleaseRenderFrame == Time.frameCount
            ? pointerReleaseTimestamp : System.Diagnostics.Stopwatch.GetTimestamp();
        private static readonly string[] itemActions={"ItemUp","ItemRight","ItemDown","ItemLeft"};
        public static string OutsideItemAction(int slot){if(slot<0||slot>=4)throw new System.ArgumentOutOfRangeException(nameof(slot));return itemActions[slot];}
        private static bool IsItemSlot((string Device,string Context,string Action) key)=>key.Context=="outside"&&itemActions.Contains(key.Action);
        public void QueueOutsideItemPress(int slot)
        {
            if(slot<0||slot>=4||!capturing||!OutsideGamepad||GameplayPause.InputBlocked||GamepadGameplayActive?.Invoke()!=true)return;
            var value=BuildState();value.ClearEdges();value.OutsideItemDownMask=1<<slot;events.Add(new TimestampedLogicalInput(PointerClickTimestamp,value));
        }
        public void QueueOutsideHandPress(Olca.Core.Logic.Integration.OutsideExplorationSession.PresentationLease lease,Olca.Core.Logic.Integration.OutsideExplorationCards cards,int index,long revision)
        {
            if(!capturing||!OutsideGamepad||GameplayPause.InputBlocked||GamepadGameplayActive?.Invoke()!=true||lease?.IsCurrent!=true||!ReferenceEquals(lease.Cards,cards)||cards==null||cards.HandRevision!=revision||index<0||index>=cards.Hand.Count)return;
            var value=BuildState();value.ClearEdges();value.OutsideHandPress=index;value.OutsideHandOwner=cards;value.OutsideHandLease=lease;value.OutsideHandRevision=revision;value.OutsideHandSelectionChanged=index!=cards.SelectedIndex;long at=PointerClickTimestamp;value.OutsideHandPressedAt=at;events.Add(new TimestampedLogicalInput(at,value));
        }
        private bool CardActionHeld()=>OutsideGamepad?(Held("outside","CardPrimary")||PadActionHeld("outside","CardPrimary")):ActionHeld("battle","CardPrimary");
        private int ItemPressMask(InputDevice device,List<ButtonControl> presses)
        {
            if(!OutsideGamepad||GameplayPause.InputBlocked||GamepadGameplayActive?.Invoke()!=true)return 0;int mask=0;
            for(int i=0;i<4;i++){
                if(device is Keyboard keyboard&&KeyboardProfile.Bindings.TryGetValue(("keyboard","outside",itemActions[i]),out var key)&&key!=null&&presses.Contains(keyboard[System.Enum.Parse<Key>(key)]))mask|=1<<i;
                if(device is Gamepad pad&&pad.enabled&&!blockedGamepads.Contains(pad)&&GamepadProfile.Bindings.TryGetValue(("gamepad","outside",itemActions[i]),out var button)&&button!=null&&presses.Contains(pad[System.Enum.Parse<GamepadButton>(button)]))mask|=1<<i;
            }
            return mask;
        }
        public Olca.Core.Domain.InputBindingProfile KeyboardProfile { get; private set; } = CreateDefaultKeyboardProfile();
        public static Olca.Core.Domain.InputBindingProfile CreateDefaultKeyboardProfile()=>CreateDefaultKeyboardProfile(true);
        private static Olca.Core.Domain.InputBindingProfile CreateDefaultKeyboardProfile(bool cardSlot)
        {
            var slots = new Dictionary<(string Device, string Context, string Action), string>();
            void Add(string context, string action, Key key) => slots.Add(("keyboard", context, action), key.ToString());
            Add("exploration", "JumpPrimary", Key.Space);
            Add("exploration", "DashPrimary", Key.LeftShift); Add("exploration", "DashSecondary", Key.RightShift);
            Add("exploration", "SelectionPrevious", Key.Q);Add("exploration", "SelectionNext", Key.E);
            Add("battle", "LeftPrimary", Key.LeftArrow); Add("battle", "LeftSecondary", Key.A);
            Add("battle", "RightPrimary", Key.RightArrow); Add("battle", "RightSecondary", Key.D);
            Add("battle", "UpPrimary", Key.UpArrow); Add("battle", "UpSecondary", Key.W);
            Add("battle", "DownPrimary", Key.DownArrow); Add("battle", "DownSecondary", Key.S);
            Add("battle", "AttackPrimary", Key.Z); Add("battle", "CardPrimary", Key.Space);
            Add("battle", "CustomPrimary", Key.LeftAlt); Add("battle", "CustomSecondary", Key.RightAlt);
            Add("outside","InteractionPrimary",Key.Enter);Add("outside","WheelPrimary",Key.Tab);if(cardSlot)Add("outside","CardPrimary",Key.F);
            for(int i=0;i<4;i++)Add("outside",itemActions[i],new[]{Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4}[i]);
            return new Olca.Core.Domain.InputBindingProfile(slots, new (string, string, string)[0],SelectionCoUse(false));
        }
        public static IEnumerable<(string Device,string FirstContext,string FirstAction,string SecondContext,string SecondAction)> SelectionCoUse(bool gamepad)
        {
            var pairs=new List<(string,string,string,string,string)>();
            foreach(var selection in new[]{"SelectionPrevious","SelectionNext"})
                foreach(var move in gamepad?new[]{"LeftPrimary","RightPrimary"}:new[]{"LeftPrimary","LeftSecondary","RightPrimary","RightSecondary"})
                    pairs.Add((gamepad?"gamepad":"keyboard","exploration",selection,"battle",move));
            if(gamepad){pairs.Add(("gamepad","outside","WheelPrimary","menu","Decide"));pairs.Add(("gamepad","outside","CardPrimary","menu","Decide"));}
            else {
                foreach(var action in new[]{"JumpPrimary","DashPrimary","DashSecondary","SelectionPrevious","SelectionNext"})pairs.Add(("keyboard","outside","WheelPrimary","exploration",action));
                foreach(var action in new[]{"LeftPrimary","LeftSecondary","RightPrimary","RightSecondary"})pairs.Add(("keyboard","outside","WheelPrimary","battle",action));
            }
            if(!gamepad)foreach(var item in itemActions.Concat(new[]{"CardPrimary","InteractionPrimary"})){
                foreach(var action in new[]{"JumpPrimary","DashPrimary","DashSecondary","SelectionPrevious","SelectionNext"})pairs.Add(("keyboard","outside",item,"exploration",action));
                foreach(var action in new[]{"LeftPrimary","LeftSecondary","RightPrimary","RightSecondary"})pairs.Add(("keyboard","outside",item,"battle",action));
            }
            return pairs;
        }
        // 外界で同時に使うが旧設定では重複を保存できた枠。明示編集時だけ既存の交換規則を使う。
        public static bool OutsideAttackJumpEditingConflict((string Device,string Context,string Action) a,(string Device,string Context,string Action) b)
        {
            if(a.Device!=b.Device||(a.Device!="keyboard"&&a.Device!="gamepad"))return false;
            string traversal=a.Device=="gamepad"?"outside":"exploration";
            bool Attack((string Device,string Context,string Action) slot)=>slot.Context=="battle"&&slot.Action=="AttackPrimary";
            bool Jump((string Device,string Context,string Action) slot)=>slot.Context==traversal&&(slot.Action=="JumpPrimary"||slot.Action=="DashPrimary"||a.Device=="keyboard"&&slot.Action=="DashSecondary")||slot.Context=="outside"&&(slot.Action=="CardPrimary"||itemActions.Contains(slot.Action)||a.Device=="keyboard"&&(slot.Action=="InteractionPrimary"||slot.Action=="WheelPrimary"));
            return Attack(a)&&Jump(b)||Jump(a)&&Attack(b);
        }
        public static Olca.Core.Domain.InputBindingProfile NormalizeSelectionProfile(Olca.Core.Domain.InputBindingProfile profile,bool gamepad)
            =>profile.WithCoUse(SelectionCoUse(gamepad));
        public static Olca.Core.Domain.InputBindingProfile DecodeSelectionSlots(Dictionary<(string Device,string Context,string Action),string> slots,bool gamepad)
        {
            if(slots==null)throw new System.ArgumentNullException(nameof(slots));var defaults=gamepad?CreateDefaultGamepadProfile():CreateDefaultKeyboardProfile();var key=(Device:gamepad?"gamepad":"keyboard",Context:"outside",Action:"CardPrimary");
            var copy=slots.ToDictionary(p=>p.Key,p=>p.Value);
            var interaction=(Device:gamepad?"gamepad":"keyboard",Context:"outside",Action:"InteractionPrimary");
            if(!copy.ContainsKey(interaction)){string value=defaults.Bindings[interaction];if(copy.Any(p=>p.Value==value&&defaults.Conflicts(p.Key,interaction)))value=null;copy.Add(interaction,value);}
            if(!copy.ContainsKey(key)){copy=DecodeBeforeOutsideCard(copy,gamepad).Bindings.ToDictionary(p=>p.Key,p=>p.Value);string value=defaults.Bindings[key];if(copy.Any(p=>p.Value==value&&defaults.Conflicts(p.Key,key)))value=null;copy.Add(key,value);}
            if(copy.Count!=defaults.Bindings.Count||!defaults.Bindings.Keys.All(copy.ContainsKey))throw new System.IO.InvalidDataException();
            var result=new Olca.Core.Domain.InputBindingProfile(copy,gamepad?RequiredGamepadSlots():new (string,string,string)[0],SelectionCoUse(gamepad));if(!(gamepad?ValidateGamepadProfile(result,out _):ValidateKeyboardProfile(result,out _)))throw new System.IO.InvalidDataException();return result;
        }
        private static Olca.Core.Domain.InputBindingProfile DecodeBeforeOutsideCard(Dictionary<(string Device,string Context,string Action),string> slots,bool gamepad)
        {
            if(slots==null)throw new System.ArgumentNullException(nameof(slots));var defaults=gamepad?CreateDefaultGamepadProfile(false):CreateDefaultKeyboardProfile(false);
            var copy=slots.ToDictionary(p=>p.Key,p=>p.Value);
            if(copy.Count!=defaults.Bindings.Count||!defaults.Bindings.Keys.All(copy.ContainsKey)){
                copy=DecodeBeforeItemSlots(copy,gamepad).Bindings.ToDictionary(p=>p.Key,p=>p.Value);
                foreach(var pair in defaults.Bindings.Where(p=>IsItemSlot(p.Key))){var value=pair.Value;if(copy.Any(p=>p.Value==value&&defaults.Conflicts(p.Key,pair.Key)))value=null;copy.Add(pair.Key,value);}
            }
            var result=new Olca.Core.Domain.InputBindingProfile(copy,gamepad?RequiredGamepadSlots():new (string,string,string)[0],SelectionCoUse(gamepad));
            return result;
        }
        private static Olca.Core.Domain.InputBindingProfile DecodeBeforeItemSlots(Dictionary<(string Device,string Context,string Action),string> slots,bool gamepad)
        {
            if(slots==null)throw new System.ArgumentNullException(nameof(slots));slots=slots.ToDictionary(p=>p.Key,p=>p.Value);
            var interaction=(Device:gamepad?"gamepad":"keyboard",Context:"outside",Action:"InteractionPrimary");
            bool hadInteraction=slots.TryGetValue(interaction,out var interactionValue);slots.Remove(interaction);
            var full=gamepad?CreateDefaultGamepadProfile(false):CreateDefaultKeyboardProfile(false);var defaults=new Olca.Core.Domain.InputBindingProfile(full.Bindings.Where(p=>!IsItemSlot(p.Key)&&p.Key!=interaction).ToDictionary(p=>p.Key,p=>p.Value),gamepad?RequiredGamepadSlots():new (string,string,string)[0],SelectionCoUse(gamepad));
            void RestoreInteraction(){if(hadInteraction){if(interactionValue!=null&&slots.Any(p=>p.Value==interactionValue&&full.Conflicts(p.Key,interaction)))interactionValue=null;slots.Add(interaction,interactionValue);}}
            if(!gamepad){
                var wheelKey=(Device:"keyboard",Context:"outside",Action:"WheelPrimary");
                bool SelectKey((string Device,string Context,string Action) k)=>k.Context=="exploration"&&(k.Action=="SelectionPrevious"||k.Action=="SelectionNext");
                var previous=defaults.Bindings.Keys.Where(k=>k!=wheelKey).ToArray();var oldest=previous.Where(k=>!SelectKey(k)).ToArray();
                if(slots.Count==oldest.Length&&oldest.All(slots.ContainsKey))foreach(var item in defaults.Bindings.Where(p=>SelectKey(p.Key))){string value=item.Value;if(slots.Any(p=>p.Value==value&&defaults.Conflicts(p.Key,item.Key)))value=null;slots.Add(item.Key,value);}
                if(slots.Count==previous.Length&&previous.All(slots.ContainsKey)){string value=defaults.Bindings[wheelKey];if(slots.Any(p=>p.Value==value&&defaults.Conflicts(p.Key,wheelKey)))value=null;slots.Add(wheelKey,value);}
                if(slots.Count!=defaults.Bindings.Count||slots.Keys.Any(k=>!defaults.Bindings.ContainsKey(k)))throw new System.IO.InvalidDataException();
                RestoreInteraction();var migrated=new Olca.Core.Domain.InputBindingProfile(slots,new (string,string,string)[0],SelectionCoUse(false));return migrated;
            }
            bool Selection((string Device,string Context,string Action) k)=>k.Context=="exploration"&&(k.Action=="SelectionPrevious"||k.Action=="SelectionNext");
            var legacy=defaults.Bindings.Keys.Where(k=>!Selection(k)).ToArray();
            // Outside導入前の完全な既知形式だけを拡張する。読込では保存原本を書き換えない。
            var outside=defaults.Bindings.Keys.Where(k=>k.Context=="outside"&&k.Action!="WheelPrimary").ToArray();
            var wheel=(Device:"gamepad",Context:"outside",Action:"WheelPrimary");
            var previousOutside=defaults.Bindings.Keys.Where(k=>k!=wheel).ToArray();
            var oldKeys=defaults.Bindings.Keys.Where(k=>k.Context!="outside").ToArray();
            var oldPreSelection=oldKeys.Where(k=>!Selection(k)).ToArray();
            if(gamepad&&((slots.Count==oldKeys.Length&&oldKeys.All(slots.ContainsKey))||
                (slots.Count==oldPreSelection.Length&&oldPreSelection.All(slots.ContainsKey)))){
                foreach(var item in defaults.Bindings.Where(p=>Selection(p.Key)))if(!slots.ContainsKey(item.Key)){
                    string value=item.Value;if(slots.Any(p=>p.Value==value&&defaults.Conflicts(p.Key,item.Key)))value=null;slots.Add(item.Key,value);
                }
                foreach(var k in outside)slots.Add(k,slots[(k.Device,"exploration",k.Action)]);
            }
            if(gamepad&&slots.Count==previousOutside.Length&&previousOutside.All(slots.ContainsKey)){
                string value=defaults.Bindings[wheel];
                if(slots.Any(p=>p.Value==value&&defaults.Conflicts(p.Key,wheel)))value=null;
                slots.Add(wheel,value);
            }
            if(!gamepad&&slots.Count==legacy.Length&&legacy.All(slots.ContainsKey)){
                foreach(var item in defaults.Bindings.Where(p=>Selection(p.Key))){
                    string value=item.Value;
                    if(slots.Any(p=>p.Value==value&&defaults.Conflicts(p.Key,item.Key)))value=null;
                    slots.Add(item.Key,value);
                }
            }
            if(slots.Count!=defaults.Bindings.Count||slots.Keys.Any(k=>!defaults.Bindings.ContainsKey(k)))throw new System.IO.InvalidDataException();
            RestoreInteraction();return new Olca.Core.Domain.InputBindingProfile(slots,gamepad?RequiredGamepadSlots():new (string,string,string)[0],SelectionCoUse(gamepad));
        }
        public static readonly GamepadButton[] BindingButtons = { GamepadButton.DpadUp,GamepadButton.DpadDown,GamepadButton.DpadLeft,GamepadButton.DpadRight,GamepadButton.North,GamepadButton.East,GamepadButton.South,GamepadButton.West,GamepadButton.LeftStick,GamepadButton.RightStick,GamepadButton.LeftShoulder,GamepadButton.RightShoulder,GamepadButton.Start,GamepadButton.Select,GamepadButton.LeftTrigger,GamepadButton.RightTrigger };
        // 列挙型の同値別名（A/X等）は実行系依存なので、保存IDは位置名に固定する。
        public static string GamepadButtonId(GamepadButton key){switch(key){case GamepadButton.South:return "South";case GamepadButton.North:return "North";case GamepadButton.East:return "East";case GamepadButton.West:return "West";default:return key.ToString();}}
        public static Olca.Core.Domain.InputBindingProfile ActiveGamepadProfile { get; private set; } = CreateDefaultGamepadProfile();
        public static int GamepadProfileVersion { get; private set; }
        public Olca.Core.Domain.InputBindingProfile GamepadProfile { get; private set; } = CreateDefaultGamepadProfile();
        public static IEnumerable<(string,string,string)> RequiredGamepadSlots() => CreateDefaultGamepadSlots().Keys.Where(k=>k.Item3=="Pause"||((k.Item2=="menu"||k.Item2=="custom")&&(new[]{"Left","Right","Up","Down","Decide","Cancel","Confirm"}).Contains(k.Item3)));
        private static Dictionary<(string,string,string),string> CreateDefaultGamepadSlots(bool cardSlot=true)
        {
            var slots=new Dictionary<(string,string,string),string>();
            void Add(string context,string action,GamepadButton key)=>slots.Add(("gamepad",context,action),GamepadButtonId(key));
            Add("exploration","JumpPrimary",GamepadButton.South);Add("exploration","DashPrimary",GamepadButton.LeftStick);Add("exploration","Pause",GamepadButton.Start);
            Add("exploration","SelectionPrevious",GamepadButton.LeftTrigger);Add("exploration","SelectionNext",GamepadButton.RightTrigger);
            Add("outside","InteractionPrimary",GamepadButton.East);Add("outside","JumpPrimary",GamepadButton.South);Add("outside","DashPrimary",GamepadButton.RightShoulder);Add("outside","Pause",GamepadButton.Start);
            Add("outside","SelectionPrevious",GamepadButton.LeftTrigger);Add("outside","SelectionNext",GamepadButton.RightTrigger);Add("outside","WheelPrimary",GamepadButton.LeftShoulder);if(cardSlot)Add("outside","CardPrimary",GamepadButton.North);
            for(int i=0;i<4;i++)Add("outside",itemActions[i],new[]{GamepadButton.DpadUp,GamepadButton.DpadRight,GamepadButton.DpadDown,GamepadButton.DpadLeft}[i]);
            Add("battle","LeftPrimary",GamepadButton.DpadLeft);Add("battle","RightPrimary",GamepadButton.DpadRight);Add("battle","UpPrimary",GamepadButton.DpadUp);Add("battle","DownPrimary",GamepadButton.DpadDown);
            Add("battle","AttackPrimary",GamepadButton.West);Add("battle","CardPrimary",GamepadButton.RightShoulder);Add("battle","CustomPrimary",GamepadButton.North);Add("battle","Pause",GamepadButton.Start);
            foreach(string context in new[]{"menu","custom"}) {
                Add(context,"Left",GamepadButton.DpadLeft);Add(context,"Right",GamepadButton.DpadRight);Add(context,"Up",GamepadButton.DpadUp);Add(context,"Down",GamepadButton.DpadDown);
                Add(context,"Decide",GamepadButton.South);Add(context,"Cancel",GamepadButton.East);Add(context,"Confirm",GamepadButton.Start);Add(context,"Customize",GamepadButton.North);Add(context,"Undo",GamepadButton.West);Add(context,"Details",GamepadButton.RightStick);Add(context,"Transform",GamepadButton.Select);Add(context,"PageUp",GamepadButton.LeftShoulder);Add(context,"PageDown",GamepadButton.RightShoulder);
            }
            return slots;
        }
        private static Olca.Core.Domain.InputBindingProfile CreateDefaultGamepadProfile(bool cardSlot)=>new Olca.Core.Domain.InputBindingProfile(CreateDefaultGamepadSlots(cardSlot),RequiredGamepadSlots(),SelectionCoUse(true));
        public static Olca.Core.Domain.InputBindingProfile CreateDefaultGamepadProfile()=>new Olca.Core.Domain.InputBindingProfile(CreateDefaultGamepadSlots(),RequiredGamepadSlots(),SelectionCoUse(true));
        public static bool ValidateGamepadProfile(Olca.Core.Domain.InputBindingProfile profile,out string error)
        {
            error=null;var defaults=CreateDefaultGamepadSlots();
            if(profile==null||profile.Bindings.Count!=defaults.Count||profile.Bindings.Keys.Any(k=>!defaults.ContainsKey(k))||profile.Bindings.Values.Any(v=>v!=null&&!BindingButtons.Any(b=>GamepadButtonId(b)==v))) {error="パッド操作スロットまたはボタンが不正です";return false;}
            try {new Olca.Core.Domain.InputBindingProfile(profile.Bindings,RequiredGamepadSlots(),SelectionCoUse(true));return true;}catch(System.ArgumentException e){error=e.Message;return false;}
        }
        private void ApplyGamepad(Olca.Core.Domain.InputBindingProfile profile){profile=NormalizeSelectionProfile(profile,true);GamepadProfile=profile;ActiveGamepadProfile=profile;GamepadProfileVersion++;gamepadPausePending=false;}
        public bool TryRestoreGamepadProfile(Olca.Core.Domain.InputBindingProfile profile,out string error){if(capturing){error="入力開始後は保存・適用を使用してください";return false;}if(!ValidateGamepadProfile(profile,out error))return false;ApplyGamepad(profile);return true;}
        public bool TryApplyGamepadProfile(Olca.Core.Domain.InputBindingProfile profile,out string error){if(!GameplayPause.IsPaused){error="ユーザーポーズ中のみ適用できます";return false;}if(!ValidateGamepadProfile(profile,out error))return false;ApplyGamepad(profile);events.Clear();QueueSnapshot();return true;}
        public static string GamepadBindingLabel(string value){if(value==null)return "未割当";switch(value){case "South":return "A / ×";case "East":return "B / ○";case "West":return "X / □";case "North":return "Y / △";case "LeftShoulder":return "LB";case "RightShoulder":return "RB";case "LeftTrigger":return "LT";case "RightTrigger":return "RT";case "LeftStick":return "L3";case "RightStick":return "R3";case "DpadLeft":return "十字左";case "DpadRight":return "十字右";case "DpadUp":return "十字上";case "DpadDown":return "十字下";default:return value;}}
        public static string GamepadTopology()=>string.Join(",",InputSystem.devices.OfType<Gamepad>().Where(d=>d.enabled).Select(d=>d.deviceId));
        public static (int HeldCount,string Key) CaptureGamepadBinding(){int count=0;string key=null;foreach(var pad in InputSystem.devices.OfType<Gamepad>().Where(p=>p.enabled)){foreach(var b in BindingButtons)if(pad[b].isPressed){count++;key=GamepadButtonId(b);}if(pad.leftStick.ReadValue().sqrMagnitude>.04f||pad.rightStick.ReadValue().sqrMagnitude>.04f)count+=2;}return(count,key);}
        public System.Func<string> GamepadContext {get;set;}
        public System.Func<bool> GamepadPauseAvailable {get;set;}
        private bool gamepadPausePending;
        public bool ConsumeGamepadPause(){bool value=gamepadPausePending;gamepadPausePending=false;return value;}
        private bool PadActionHeld(string context,string action)=>GamepadProfile.Bindings.TryGetValue(("gamepad",context,action),out var key)&&key!=null&&PadHeld(System.Enum.Parse<GamepadButton>(key));
        // 設定画面専用の単一キー取得。ゲーム入力や論理時計へは流さない。
        public static (int HeldCount, string Key) CaptureBindingKey()
        {
            int held = 0; string key = null;
            if (Keyboard.current != null)
                foreach (var control in Keyboard.current.allKeys)
                {
                    if (control.isPressed) { held++; key = control.keyCode.ToString(); }
                }
            return (held, key);
        }

        // メニューの必須操作は対象外。既知の個別スロットだけをまとめて検証してから反映する。
        public bool TryApplyKeyboardProfile(Olca.Core.Domain.InputBindingProfile profile, out string error)
        {
            error = null;
            if (!GameplayPause.IsPaused) { error = "ユーザーポーズ中のみ適用できます"; return false; }
            if (!ValidateKeyboardProfile(profile, out error)) return false;
            KeyboardProfile = NormalizeSelectionProfile(profile,false);
            events.Clear(); QueueSnapshot();
            return true;
        }
        public static bool ValidateKeyboardProfile(Olca.Core.Domain.InputBindingProfile profile, out string error)
        {
            error = null;
            var defaults = CreateDefaultKeyboardProfile().Bindings;
            if (profile == null || profile.Bindings.Count != defaults.Count || profile.Bindings.Keys.Any(k => !defaults.ContainsKey(k)))
            { error = "キーボードのゲーム操作スロットが一致しません"; return false; }
            foreach (var value in profile.Bindings.Values)
                if (value != null && (!System.Enum.TryParse<Key>(value, out var key) || key == Key.None ||
                    !System.Enum.IsDefined(typeof(Key), key) || key.ToString() != value))
                { error = "キー識別子が不正です"; return false; }
            if(profile.Bindings.TryGetValue(("keyboard","outside","InteractionPrimary"),out var interaction)&&new[]{Key.Space.ToString(),Key.Escape.ToString()}.Contains(interaction)){error="調べるにはジャンプ・取消の固定キーを重複できません";return false;}
            if(profile.Bindings.TryGetValue(("keyboard","outside","CardPrimary"),out var card)&&card!=null&&new[]{Key.Enter,Key.NumpadEnter,Key.Escape,Key.Space}.Any(k=>k.ToString()==card)){error="カード使用には調べる・ポーズの固定キーを重複できません";return false;}
            if(profile.Bindings.TryGetValue(("keyboard","outside","WheelPrimary"),out var wheel)&&wheel!=null&&new[]{Key.W,Key.A,Key.S,Key.D,Key.Enter,Key.NumpadEnter,Key.Escape,Key.Space}.Any(k=>k.ToString()==wheel)){error="ホイールの開閉には選択・決定・取消・調べるの固定キーを重複できません";return false;}
            try{NormalizeSelectionProfile(profile,false);return true;}catch(System.ArgumentException e){error=e.Message;return false;}
        }
        public bool TryRestoreKeyboardProfile(Olca.Core.Domain.InputBindingProfile profile, out string error)
        {
            if (capturing) { error = "入力開始後は保存・適用を使用してください"; return false; }
            if (!ValidateKeyboardProfile(profile, out error)) return false;
            KeyboardProfile = NormalizeSelectionProfile(profile,false); return true;
        }
        private bool Held(string context, string action)
        {
            var value = KeyboardProfile.Bindings[("keyboard", context, action)];
            return value != null && KeyHeld(System.Enum.Parse<Key>(value));
        }
        // 既存Input ActionsのWest攻撃・Southジャンプ・L押込Sprintを優先した仮割当。
        public System.Func<bool> GamepadGameplayActive { get; set; }
        private bool PadHeld(GamepadButton key)=>buttons.Any(pair=>pair.Value&&pair.Key.device is Gamepad pad&&pad.enabled&&!blockedGamepads.Contains(pad)&&ReferenceEquals(pair.Key,pad[key]));
        private bool ActionHeld(string context,string action)
        {
            if(Held(context,action))return true;
            return PadActionHeld(context,action);
        }
        private ButtonControl ChargeHoldControl(InputDevice device)
        {
            if (device is Keyboard keyboard && KeyboardProfile.Bindings.TryGetValue(("keyboard", "battle", "AttackPrimary"), out var key) && key != null)
                return keyboard[System.Enum.Parse<Key>(key)];
            if (device is Gamepad pad && GamepadProfile.Bindings.TryGetValue(("gamepad", "battle", "AttackPrimary"), out var id) && id != null)
                return pad[System.Enum.Parse<GamepadButton>(id)];
            return null;
        }
        private bool RawChargeHold() => buttons.Any(pair => pair.Value && pair.Key.device.enabled && ReferenceEquals(pair.Key, ChargeHoldControl(pair.Key.device)));
        private bool AnyExceptCharge() => physicalTouches.Count > 0 || buttons.Any(pair => pair.Value && pair.Key.device.enabled &&
            (!(pair.Key.device is Keyboard) || pair.Key is KeyControl) && !ReferenceEquals(pair.Key, ChargeHoldControl(pair.Key.device)));
        private readonly Dictionary<ButtonControl,long> selectionPressedAt=new Dictionary<ButtonControl,long>();
        private ButtonControl SelectionControl(string action,InputDevice device)
        {
            if(device is Keyboard keyboard&&KeyboardProfile.Bindings.TryGetValue(("keyboard","exploration",action),out var key)&&key!=null)return keyboard[System.Enum.Parse<Key>(key)];
            if(device is Gamepad pad&&pad.enabled&&GamepadProfile.Bindings.TryGetValue(("gamepad",OutsideGamepad ? "outside" : "exploration",action),out var button)&&button!=null)return pad[System.Enum.Parse<GamepadButton>(button)];
            return null;
        }
        private long RawSelectionPressedAt(string action)
        {
            long latest=long.MinValue;foreach(var device in InputSystem.devices){var control=SelectionControl(action,device);if(device.enabled&&control!=null&&buttons.TryGetValue(control,out var held)&&held&&selectionPressedAt.TryGetValue(control,out var time))latest=System.Math.Max(latest,time);}return latest;
        }
        private bool RawSelectionForDevice(string action,InputDevice device)
        {var control=SelectionControl(action,device);return device.enabled&&control!=null&&buttons.TryGetValue(control,out var down)&&down;}
        private bool RawSelectionHeld(string action)=>InputSystem.devices.Any(device=>device.enabled&&RawSelectionForDevice(action,device));
        private bool PadNeutral(InputDevice device)=>!buttons.Any(p=>p.Key.device==device&&p.Value)&&(!sticks.TryGetValue(device,out var stick)||stick.sqrMagnitude<.19f*.19f);
        // Battle復帰後、保持タメだけでneutral待ちを固定しない。入力edgeやsnapshotは生成しない。
        public void AllowChargeHoldGamepads()
        {
            if (GamepadGameplayActive?.Invoke() != true || GamepadContext?.Invoke() != "battle") return;
            blockedGamepads.RemoveWhere(device => device is Gamepad pad && pad.enabled &&
                ChargeHoldControl(pad) is ButtonControl attack && buttons.TryGetValue(attack, out var held) && held &&
                !buttons.Any(pair => pair.Key.device == pad && pair.Value && !ReferenceEquals(pair.Key, attack)) &&
                (!sticks.TryGetValue(pad, out var stick) || stick.sqrMagnitude < .19f * .19f));
        }
        public void StartEventCapture()
        {
            InputGuideActivity.EnsureInitialized();
            if (capturing) return;
            eventClockOffset = System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency - Time.realtimeSinceStartupAsDouble;
            capturing = true; InputSystem.onAfterUpdate += FinishFocusResnapshot; InputSystem.onEvent += CaptureEvent; InputSystem.onDeviceChange += DeviceChanged;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.pauseStateChanged += EditorPauseChanged;
#endif
            QueueSnapshot();
        }
        public void Dispose()
        {
            outsideInteractionPending=false;outsideInteractionContext=null;pcWheelKeys.Clear();pcWheelEvents.Clear();pcWheelMouse=null;pcWheelContext=null;pcWheelClick=false;OutsidePcWheelInputOwned=null;OutsidePadWheelInputOwned=null;padWheelSamples.Clear();
            if (!capturing) return;
            InputSystem.onAfterUpdate -= FinishFocusResnapshot; InputSystem.onEvent -= CaptureEvent; InputSystem.onDeviceChange -= DeviceChanged;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.pauseStateChanged -= EditorPauseChanged;
#endif
            capturing = false;focusResnapshotPending=false;selectionPressedAt.Clear(); blockedGamepads.Clear(); events.Clear(); touchMovement.Clear(); physicalTouches.Clear(); blockedTouches.Clear();
        }
#if UNITY_EDITOR
        private void EditorPauseChanged(UnityEditor.PauseState state)
        { if (state == UnityEditor.PauseState.Unpaused) QueueSnapshot(); }
#endif
        public TimestampedLogicalInput[] CaptureTimestamped()
        { var result = events.ToArray(); events.Clear(); return result; }
        // スティック方向の合成ButtonControlは旧Input.anyKeyの物理ボタンに含めない。
        private static IEnumerable<ButtonControl> Buttons(InputDevice device)
            => device is Touchscreen ? System.Array.Empty<ButtonControl>() : device.allControls.OfType<ButtonControl>().Where(button => !(button.parent is StickControl));
        private static StickControl Stick(InputDevice device) => device is Gamepad pad ? pad.leftStick : (device as Joystick)?.stick;
        // 復帰時のデバイス同期を新しい押下へ変換しない。方向のlevelはsnapshotに保持する。
        public void ResetCapturedInput() { events.Clear(); QueueSnapshot(); focusResnapshotPending=capturing; }
        private void FinishFocusResnapshot()
        {
            if(!focusResnapshotPending)return;
            // Focus通知の後に届く機器同期も含め、更新完了時のlevelから次の押下を判定する。
            events.Clear();QueueSnapshot();focusResnapshotPending=false;
        }
        public void QueueSnapshot()
        {
            gamepadPausePending=false;outsideInteractionPending=false;padWheelSamples.Clear();
            SnapshotTouches(); blockedGamepads.RemoveWhere(d=>!InputSystem.devices.Contains(d));buttons.Clear(); sticks.Clear();
            foreach (var device in InputSystem.devices.Where(d=>d.enabled))
            {
                foreach (var button in Buttons(device)) buttons[button] = button.isPressed;
                var stick = Stick(device); if (stick != null) sticks[device] = stick.ReadUnprocessedValue();
            }
            foreach(var pad in InputSystem.devices.OfType<Gamepad>()) {if(!pad.enabled||!PadNeutral(pad))blockedGamepads.Add(pad);else blockedGamepads.Remove(pad);}
            foreach(var control in selectionPressedAt.Keys.Where(c=>!InputSystem.devices.Contains(c.device)||!buttons.TryGetValue(c,out var held)||!held).ToArray())selectionPressedAt.Remove(control);
            SeedPcWheelInput();eventState = BuildState();eventState.SelectionSnapshot=true;
            events.Add(new TimestampedLogicalInput(System.Diagnostics.Stopwatch.GetTimestamp(), eventState.Copy()));
        }
        public event System.Action OnGamepadDisconnected;
        private void DeviceChanged(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Removed || change == InputDeviceChange.Disconnected ||
                change == InputDeviceChange.Disabled || change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected)
                QueueSnapshot();
            // Disabledはフォーカス喪失でも届くため、物理切断の通知と区別する。
            if (device is Gamepad && (change == InputDeviceChange.Removed || change == InputDeviceChange.Disconnected))
                OnGamepadDisconnected?.Invoke();
        }
        public enum OutsidePcWheelEventKind {Direction,Pointer,Confirm,Click,Toggle}
        public readonly struct OutsidePcWheelEvent
        {
            public readonly OutsidePcWheelEventKind Kind;public readonly Vector2 Value;public readonly int KeyboardId;
            public OutsidePcWheelEvent(OutsidePcWheelEventKind kind,Vector2 value,int keyboardId=-1){Kind=kind;Value=value;KeyboardId=keyboardId;}
        }
        public readonly struct OutsidePcWheelInput
        {
            public readonly bool KeyboardAvailable,ToggleDown,EnterDown,ClickDown,PointerAvailable,KeyboardChanged,PointerChanged;
            public readonly bool EnterHeld,ClickHeld;
            public readonly System.Collections.Generic.IReadOnlyList<OutsidePcWheelEvent> Events;
            public readonly Vector2 Direction,Pointer;public readonly long KeyboardOrder,PointerOrder;
            public OutsidePcWheelInput(bool available,bool toggle,bool enter,bool click,Vector2 direction,Vector2 pointer,bool pointerAvailable,bool keyboardChanged,bool pointerChanged,long keyboardOrder,long pointerOrder,bool enterHeld=false,bool clickHeld=false,System.Collections.Generic.IReadOnlyList<OutsidePcWheelEvent> events=null){Events=events??System.Array.Empty<OutsidePcWheelEvent>();KeyboardAvailable=available;ToggleDown=toggle;EnterDown=enter;ClickDown=click;Direction=direction;Pointer=pointer;PointerAvailable=pointerAvailable;KeyboardChanged=keyboardChanged;PointerChanged=pointerChanged;KeyboardOrder=keyboardOrder;PointerOrder=pointerOrder;EnterHeld=enterHeld;ClickHeld=clickHeld;}
        }
        private sealed class PcWheelKeyboard {public int Mask;public bool Toggle,Enter;public long ToggleOrder,DirectionOrder,ReadOrder;}
        private readonly Dictionary<Keyboard,PcWheelKeyboard> pcWheelKeys=new Dictionary<Keyboard,PcWheelKeyboard>();
        private readonly List<OutsidePcWheelEvent> pcWheelEvents=new List<OutsidePcWheelEvent>();
        private void QueuePcWheelEvent(OutsidePcWheelEvent value){if(value.Kind==OutsidePcWheelEventKind.Pointer&&pcWheelEvents.Count>0&&pcWheelEvents[pcWheelEvents.Count-1].Kind==OutsidePcWheelEventKind.Pointer)pcWheelEvents[pcWheelEvents.Count-1]=value;else pcWheelEvents.Add(value);}
        private object pcWheelContext;private Mouse pcWheelMouse;private Vector2 pcWheelPointer;private long pcWheelOrder,pcWheelMouseOrder,pcWheelMouseReadOrder;private bool pcWheelClick;
        public System.Func<bool> OutsidePcWheelInputOwned {get;set;}
        public bool HasPendingOutsidePcOpen=>OutsideGamepad&&pcWheelKeys.Any(p=>p.Key.enabled&&p.Value.Toggle);
        private bool PcKey(Keyboard keyboard,Key key)=>buttons.TryGetValue(keyboard[key],out var held)&&held;
        private int PcMask(Keyboard keyboard)=>(PcKey(keyboard,Key.W)?1:0)|(PcKey(keyboard,Key.A)?2:0)|(PcKey(keyboard,Key.S)?4:0)|(PcKey(keyboard,Key.D)?8:0);
        private static Vector2 PcDirection(int mask)=>new Vector2(((mask&8)!=0?1:0)-((mask&2)!=0?1:0),((mask&1)!=0?1:0)-((mask&4)!=0?1:0));
        private void SeedPcWheelInput()
        {
            pcWheelEvents.Clear();
            foreach(var key in pcWheelKeys.Keys.Where(k=>!InputSystem.devices.Contains(k)).ToArray())pcWheelKeys.Remove(key);
            foreach(var keyboard in InputSystem.devices.OfType<Keyboard>().Where(k=>k.enabled)){if(!pcWheelKeys.TryGetValue(keyboard,out var state))pcWheelKeys.Add(keyboard,state=new PcWheelKeyboard());state.Mask=PcMask(keyboard);state.Toggle=state.Enter=false;state.ReadOrder=state.DirectionOrder;}
            pcWheelMouse=Mouse.current!=null&&Mouse.current.enabled?Mouse.current:null;if(pcWheelMouse!=null)pcWheelPointer=pcWheelMouse.position.ReadValue();pcWheelClick=false;pcWheelMouseReadOrder=pcWheelMouseOrder;
        }
        private void CapturePcWheelInput(InputEventPtr evt,InputDevice device,List<ButtonControl> presses)
        {
            if(!OutsideGamepad){pcWheelEvents.Clear();return;}
            bool ordered=OutsidePcWheelInputOwned?.Invoke()==true;if(!ordered)pcWheelEvents.Clear();
            // 表示中だけ実イベント順を保存する。決定後の解放を、決定時の方向へ遡及しない。
            if(device is Keyboard keyboard&&keyboard.enabled){
                if(!pcWheelKeys.TryGetValue(keyboard,out var state))pcWheelKeys.Add(keyboard,state=new PcWheelKeyboard());int mask=PcMask(keyboard);if(mask!=state.Mask){state.Mask=mask;state.DirectionOrder=++pcWheelOrder;if(ordered)QueuePcWheelEvent(new OutsidePcWheelEvent(OutsidePcWheelEventKind.Direction,PcDirection(mask),keyboard.deviceId));}
                if(KeyboardProfile.Bindings.TryGetValue(("keyboard","outside","WheelPrimary"),out var key)&&key!=null&&presses.Any(c=>ReferenceEquals(c,keyboard[System.Enum.Parse<Key>(key)]))){state.Toggle=true;state.ToggleOrder=++pcWheelOrder;if(ordered)QueuePcWheelEvent(new OutsidePcWheelEvent(OutsidePcWheelEventKind.Toggle,Vector2.zero,keyboard.deviceId));}
                if(presses.Any(c=>ReferenceEquals(c,keyboard.enterKey)||ReferenceEquals(c,keyboard.numpadEnterKey))){state.Enter=true;if(ordered)QueuePcWheelEvent(new OutsidePcWheelEvent(OutsidePcWheelEventKind.Confirm,Vector2.zero,keyboard.deviceId));}
            }
            if(device is Mouse mouse&&mouse.enabled){pcWheelMouse=mouse;if(mouse.position.ReadValueFromEvent(evt,out Vector2 point)&&point!=pcWheelPointer){pcWheelPointer=point;pcWheelMouseOrder=++pcWheelOrder;if(ordered)QueuePcWheelEvent(new OutsidePcWheelEvent(OutsidePcWheelEventKind.Pointer,point));}if(presses.Any(c=>ReferenceEquals(c,mouse.leftButton))){pcWheelClick=true;if(ordered)QueuePcWheelEvent(new OutsidePcWheelEvent(OutsidePcWheelEventKind.Click,pcWheelPointer));}}
        }
        public OutsidePcWheelInput ReadOutsidePcWheel(object context,int ownerKeyboard,out int actualKeyboard)
        {
            bool fresh=!ReferenceEquals(pcWheelContext,context);pcWheelContext=context;
            var keyboard=ownerKeyboard>=0?InputSystem.GetDeviceById(ownerKeyboard) as Keyboard:pcWheelKeys.Where(p=>p.Key.enabled&&p.Value.Toggle).OrderByDescending(p=>p.Value.ToggleOrder).Select(p=>p.Key).FirstOrDefault()??Keyboard.current;
            actualKeyboard=keyboard!=null?keyboard.deviceId:-1;PcWheelKeyboard state=null;if(keyboard!=null)pcWheelKeys.TryGetValue(keyboard,out state);
            bool available=keyboard!=null&&keyboard.enabled&&state!=null;
            var ordered=!fresh&&context!=null&&available&&pcWheelEvents.Count>0?System.Array.AsReadOnly(pcWheelEvents.Where(e=>e.KeyboardId<0||e.KeyboardId==keyboard.deviceId).ToArray()):(System.Collections.Generic.IReadOnlyList<OutsidePcWheelEvent>)System.Array.Empty<OutsidePcWheelEvent>();
            var value=new OutsidePcWheelInput(available,!fresh&&context!=null&&available&&state.Toggle,!fresh&&available&&state.Enter,!fresh&&pcWheelClick,available?PcDirection(state.Mask):Vector2.zero,pcWheelPointer,pcWheelMouse!=null&&pcWheelMouse.enabled,!fresh&&available&&state.DirectionOrder>state.ReadOrder,!fresh&&pcWheelMouseOrder>pcWheelMouseReadOrder,available?state.DirectionOrder:0,pcWheelMouseOrder,available&&(PcKey(keyboard,Key.Enter)||PcKey(keyboard,Key.NumpadEnter)),pcWheelMouse!=null&&buttons.TryGetValue(pcWheelMouse.leftButton,out var clickHeld)&&clickHeld,ordered);
            foreach(var item in pcWheelKeys.Values){item.Toggle=item.Enter=false;item.ReadOrder=item.DirectionOrder;}pcWheelClick=false;pcWheelMouseReadOrder=pcWheelMouseOrder;pcWheelEvents.Clear();return value;
        }
        public string OutsideInteractionLabel {
            get{bool pad=InputGuideActivity.Current==InputGuideDevice.Gamepad;var profile=pad?GamepadProfile:KeyboardProfile;return profile.Bindings.TryGetValue((pad?"gamepad":"keyboard","outside","InteractionPrimary"),out var key)&&key!=null?(pad?GamepadBindingLabel(key):key):"ミワリアテ";}
        }
        private object outsideInteractionContext;private bool outsideInteractionPending;
        public bool OutsideInteractionPressed(object context)
        {
            bool pending=outsideInteractionPending;outsideInteractionPending=false;
            if(!ReferenceEquals(outsideInteractionContext,context)){outsideInteractionContext=context;return false;}
            return context!=null&&OutsideGamepad&&!GameplayPause.InputBlocked&&pending;
        }
        private bool IsOutsideInteractionControl(ButtonControl control)
        {
            if(control.device is Keyboard keyboard&&control is KeyControl key&&KeyboardProfile.Bindings.TryGetValue(("keyboard","outside","InteractionPrimary"),out var bound)&&bound!=null){var assigned=System.Enum.Parse<Key>(bound);return key.keyCode==assigned||assigned==Key.Enter&&key.keyCode==Key.NumpadEnter&&
                // 同時に使う別操作への明示割当を、Enter互換より優先する。保存行や直接割当は変えない。
                !KeyboardProfile.Bindings.Any(binding=>binding.Value==nameof(Key.NumpadEnter)&&KeyboardProfile.Conflicts(binding.Key,("keyboard","outside","InteractionPrimary")));}
            return control.device is Gamepad pad&&pad.enabled&&!blockedGamepads.Contains(pad)&&GamepadProfile.Bindings.TryGetValue(("gamepad","outside","InteractionPrimary"),out var value)&&value!=null&&ReferenceEquals(control,pad[System.Enum.Parse<GamepadButton>(value)]);
        }
        private bool KeyHeld(Key key) => buttons.Any(pair => pair.Value && pair.Key is KeyControl control && control.keyCode == key);
        // Wheelは時間停止中も読む。開始Padを固定し、切断/無効化は保持解除として扱う。
        public bool ReadOutsideWheel(int deviceId,out int actualDevice,out bool held,out bool confirm,out Vector2 direction)
        {
            actualDevice=deviceId;held=confirm=false;direction=Vector2.zero;
            if(!OutsideGamepad||!GamepadProfile.Bindings.TryGetValue(("gamepad","outside","WheelPrimary"),out var key)||key==null)return false;
            var button=System.Enum.Parse<GamepadButton>(key);
            var pad=InputSystem.devices.OfType<Gamepad>().FirstOrDefault(p=>p.enabled&&(deviceId>=0?p.deviceId==deviceId:!blockedGamepads.Contains(p)&&p[button].isPressed));
            if(pad==null)return false;
            actualDevice=pad.deviceId;held=pad[button].isPressed;direction=pad.leftStick.ReadValue();
            if(GamepadProfile.Bindings.TryGetValue(("gamepad","menu","Decide"),out var decide)&&decide!=null)confirm=pad[System.Enum.Parse<GamepadButton>(decide)].isPressed;
            return true;
        }
        public readonly struct OutsidePadWheelSample
        {
            public readonly int DeviceId;
            public readonly bool Held,Confirm;
            public readonly Vector2 Direction;
            public OutsidePadWheelSample(int deviceId,bool held,bool confirm,Vector2 direction){DeviceId=deviceId;Held=held;Confirm=confirm;Direction=direction;}
        }
        public System.Func<bool> OutsidePadWheelInputOwned {get;set;}
        private readonly List<OutsidePadWheelSample> padWheelSamples=new List<OutsidePadWheelSample>();
        // 表示中だけイベント時点の選択を保持する。開く前のA保持や別Padは決定へ流さない。
        private void CapturePadWheelInput(InputEventPtr evt,InputDevice device)
        {
            if(!OutsideGamepad||OutsidePadWheelInputOwned?.Invoke()!=true){padWheelSamples.Clear();return;}
            if(!(device is Gamepad pad)||!pad.enabled)return;
            if(!GamepadProfile.Bindings.TryGetValue(("gamepad","outside","WheelPrimary"),out var wheel)||wheel==null)return;
            bool held=buttons.TryGetValue(pad[System.Enum.Parse<GamepadButton>(wheel)],out var level)&&level;
            bool confirm=false;
            if(GamepadProfile.Bindings.TryGetValue(("gamepad","menu","Decide"),out var decide)&&decide!=null)confirm=buttons.TryGetValue(pad[System.Enum.Parse<GamepadButton>(decide)],out var value)&&value;
            var direction=pad.leftStick.ReadValue();
            if(pad.leftStick.ReadValueFromEvent(evt,out Vector2 atEvent))direction=atEvent;
            padWheelSamples.Add(new OutsidePadWheelSample(pad.deviceId,held,confirm,direction));
        }
        public OutsidePadWheelSample[] ReadOutsideWheelSamples(int deviceId)
        {
            var result=OutsideGamepad&&OutsidePadWheelInputOwned?.Invoke()==true?padWheelSamples.Where(v=>v.DeviceId==deviceId).ToArray():System.Array.Empty<OutsidePadWheelSample>();
            padWheelSamples.Clear();return result;
        }
        private bool OutsideGamepad => GamepadContext?.Invoke()=="outside";
        private bool TraversalHeld(string action)=>Held("exploration",action)||PadActionHeld(OutsideGamepad?"outside":"exploration",action);
        private Olca.Core.Logic.Integration.LogicalInput BuildState()
        {
            float x = (Held("battle", "RightPrimary") || Held("battle", "RightSecondary") ? 1 : 0) - (Held("battle", "LeftPrimary") || Held("battle", "LeftSecondary") ? 1 : 0);
            float y = (Held("battle", "UpPrimary") || Held("battle", "UpSecondary") ? 1 : 0) - (Held("battle", "DownPrimary") || Held("battle", "DownSecondary") ? 1 : 0);
            if(!OutsideGamepad)x += (PadActionHeld("battle","RightPrimary")?1:0)-(PadActionHeld("battle","LeftPrimary")?1:0);
            if(!OutsideGamepad)y += (PadActionHeld("battle","UpPrimary")?1:0)-(PadActionHeld("battle","DownPrimary")?1:0);
            x=Mathf.Clamp(x,-1,1);y=Mathf.Clamp(y,-1,1);
            foreach (var sample in sticks.Where(p=>p.Key.enabled&&!blockedGamepads.Contains(p.Key)))
            {
                var stick=sample.Value;
                // 既存InputManagerの軸0/1・dead=0.19と同じ範囲。キーは変更しない。
                if (Mathf.Abs(stick.x) >= .19f && Mathf.Abs(stick.x) > Mathf.Abs(x)) x = stick.x;
                if (Mathf.Abs(stick.y) >= .19f && Mathf.Abs(stick.y) > Mathf.Abs(y)) y = stick.y;
            }
            float outsideHorizontal=x;
            if(OutsideGamepad)foreach(var raw in sticks.Where(p=>p.Key.enabled))if(Mathf.Abs(raw.Value.x)>=.19f&&Mathf.Abs(raw.Value.x)>Mathf.Abs(outsideHorizontal))outsideHorizontal=raw.Value.x;
            return new Olca.Core.Logic.Integration.LogicalInput {
                HasOutsideHorizontalSample=OutsideGamepad,OutsideHorizontal=Mathf.Clamp(outsideHorizontal,-1,1),
                HasSelectionSample=true,AnyKeyExceptSelection=physicalTouches.Count>0||buttons.Any(p=>p.Value&&(!(p.Key.device is Keyboard)||p.Key is KeyControl)&&!ReferenceEquals(p.Key,SelectionControl("SelectionPrevious",p.Key.device))&&!ReferenceEquals(p.Key,SelectionControl("SelectionNext",p.Key.device))),
                SelectionPreviousHeld=RawSelectionHeld("SelectionPrevious"),SelectionNextHeld=RawSelectionHeld("SelectionNext"),SelectionPreviousAt=RawSelectionPressedAt("SelectionPrevious"),SelectionNextAt=RawSelectionPressedAt("SelectionNext"),
                HasInputSample = true, AnyKey = physicalTouches.Count>0 || buttons.Values.Any(pressed => pressed),
                HasChargeHoldSample = true, ChargeHoldButton = RawChargeHold(), AnyKeyExceptCharge = AnyExceptCharge(),
                Horizontal = touchMovement.Direction!=0 ? touchMovement.Direction : x, Vertical = y, BasicAttackButton = ActionHeld("battle", "AttackPrimary"),
                JumpButton = TraversalHeld("JumpPrimary"),
                DashButton = TraversalHeld("DashPrimary") || TraversalHeld("DashSecondary")
            };
        }
        private void CaptureEvent(InputEventPtr evt, InputDevice device)
        {
            if (focusResnapshotPending || (!evt.IsA<StateEvent>() && !evt.IsA<DeltaStateEvent>())) return;
            // 実ゲーム中のSouthを、以前フォーカスしたUIのSubmitへ重ねて送らない。
            if((device is Gamepad&&GamepadGameplayActive?.Invoke()==true)||(device is Keyboard&&OutsideGamepad&&(GamepadGameplayActive?.Invoke()==true||OutsidePcWheelInputOwned?.Invoke()==true)))
                UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
            bool selectionPrevious=RawSelectionForDevice("SelectionPrevious",device),selectionNext=RawSelectionForDevice("SelectionNext",device);
            string padContext=GamepadContext?.Invoke()??"battle";bool pauseBefore=PadActionHeld(padContext,"Pause");
            bool enter = KeyHeld(Key.Enter), numpadEnter = KeyHeld(Key.NumpadEnter), space = KeyHeld(Key.Space), escape = KeyHeld(Key.Escape);
            var pointer = device as Pointer;
            bool pointerWasPressed = pointer != null && buttons.TryGetValue(pointer.press, out var pressed) && pressed;
            bool basic = ActionHeld("battle", "AttackPrimary");
            bool jump = TraversalHeld("JumpPrimary"), card = CardActionHeld(), leftShift = TraversalHeld("DashPrimary"), rightShift = TraversalHeld("DashSecondary");
            bool leftAlt = ActionHeld("battle", "CustomPrimary"), rightAlt = ActionHeld("battle", "CustomSecondary");
            var selectionPresses=new List<ButtonControl>();
            foreach (var button in Buttons(device))
                if (button.ReadValueFromEvent(evt, out float value)) {
                    bool was=buttons.TryGetValue(button,out var before)&&before;bool down=value>=button.pressPointOrDefault;
                    buttons[button]=down;if(down&&!was)selectionPresses.Add(button);else if(!down)selectionPressedAt.Remove(button);
                }
            var stick = Stick(device);
            if (stick != null)
            {
                sticks.TryGetValue(device, out var position);
                if (stick.x.ReadUnprocessedValueFromEvent(evt, out float x)) position.x = x;
                if (stick.y.ReadUnprocessedValueFromEvent(evt, out float y)) position.y = y;
                sticks[device] = position;
            }
            if(device is Gamepad&&blockedGamepads.Contains(device)&&PadNeutral(device))blockedGamepads.Remove(device);
            int previousTouchCount=physicalTouches.Count;
            float touchDown=0; bool touchCanceled=false;
            if(device is Touchscreen screen) CaptureTouches(evt,screen,out touchDown,out touchCanceled);
            // DungeonのEscapeも停止中メニューと同じedge経路へ渡す。外界は既存の専用所有者に任せる。
            if(((device is Gamepad&&!pauseBefore&&PadActionHeld(padContext,"Pause"))||(device is Keyboard&&padContext!="outside"&&!escape&&KeyHeld(Key.Escape)))&&GamepadPauseAvailable?.Invoke()==true)gamepadPausePending=true;
            CapturePcWheelInput(evt,device,selectionPresses);
            CapturePadWheelInput(evt,device);
            if(OutsideGamepad&&!GameplayPause.InputBlocked&&GamepadGameplayActive?.Invoke()==true&&selectionPresses.Any(IsOutsideInteractionControl))outsideInteractionPending=true;
            var next = BuildState();
            // タッチの短い押下/取消はキーボードの立ち上がりと独立に併合する。
            next.TouchHorizontalDown=touchDown; next.CancelTouchTap=touchCanceled;
            next.HorizontalDown = device is Touchscreen ? 0 : eventState.Horizontal == 0 ? next.Horizontal : 0;
            next.JumpButtonDown = !jump && TraversalHeld("JumpPrimary");
            next.CardUseButtonDown = !card && CardActionHeld();
            next.BasicAttackButtonDown = !basic && ActionHeld("battle", "AttackPrimary");
            next.BasicAttackButtonUp = basic && !ActionHeld("battle", "AttackPrimary");
            next.DashButtonDown = (!leftShift && TraversalHeld("DashPrimary")) || (!rightShift && TraversalHeld("DashSecondary"));
            next.CustomScreenButtonDown = (!leftAlt && ActionHeld("battle", "CustomPrimary")) || (!rightAlt && ActionHeld("battle", "CustomSecondary"));
            long timestamp = (long)System.Math.Round((evt.time + eventClockOffset) * System.Diagnostics.Stopwatch.Frequency);
            next.OutsideItemDownMask=ItemPressMask(device,selectionPresses);
            next.CardUsePressedAt = next.CardUseButtonDown ? timestamp : 0;
            next.BasicAttackPressedAt = next.BasicAttackButtonDown ? timestamp : 0;
            next.SelectionPreviousDown=!selectionPrevious&&RawSelectionForDevice("SelectionPrevious",device);next.SelectionNextDown=!selectionNext&&RawSelectionForDevice("SelectionNext",device);
            foreach(var control in selectionPresses)selectionPressedAt[control]=timestamp;
            next.SelectionPreviousAt=RawSelectionPressedAt("SelectionPrevious");next.SelectionNextAt=RawSelectionPressedAt("SelectionNext");
            next.MenuConfirmButtonDown = (!enter && KeyHeld(Key.Enter)) || (!numpadEnter && KeyHeld(Key.NumpadEnter));
            next.MenuDecideButtonDown = !space && KeyHeld(Key.Space);
            next.MenuCancelButtonDown = !escape && KeyHeld(Key.Escape);
            if ((device is Touchscreen && physicalTouches.Count < previousTouchCount) || (pointerWasPressed && buttons.TryGetValue(pointer.press, out var pointerNow) && !pointerNow))
            { pointerReleaseTimestamp = timestamp; pointerReleaseRenderFrame = Time.frameCount; }
            events.Add(new TimestampedLogicalInput(timestamp, next)); eventState = next;
        }
        private float basicAttackButtonPressTime;
        private bool wasBasicAttackButtonPressed;
        private float lastHorizontal;

        public float Horizontal => PolledInput.Axis(false);

        public float HorizontalDown
        {
            get
            {
                float current = PolledInput.Axis(false);
                // 前フレームが0で、今フレームが0でない場合に立ち上がり
                if (lastHorizontal == 0f && current != 0f)
                {
                    return current;
                }
                return 0f;
            }
        }

        public float Vertical => PolledInput.Axis(true);

        public bool JumpButtonDown => PolledInput.Down(Key.Space);

        public bool DashButton => PolledInput.Held(Key.LeftShift) || PolledInput.Held(Key.RightShift);

        public bool CardUseButtonDown => PolledInput.Down(Key.X);

        public bool BasicAttackButton => PolledInput.Held(Key.Z);

        public float BasicAttackButtonHoldTime => basicAttackButtonPressTime;

        public bool CustomScreenButtonDown => PolledInput.Down(Key.C);

        public Olca.Core.Logic.Integration.LogicalInput CaptureLogical()
        {
            float horizontal = PolledInput.Axis(false);
            var value = new Olca.Core.Logic.Integration.LogicalInput {
                Horizontal = horizontal, HorizontalDown = lastHorizontal == 0 ? horizontal : 0,
                Vertical = PolledInput.Axis(true), JumpButton = PolledInput.Held(Key.Space), JumpButtonDown = PolledInput.Down(Key.Space),
                CardUseButtonDown = PolledInput.Down(Key.Space), BasicAttackButton = PolledInput.Held(Key.Z),
                DashButton = DashButton,
                DashButtonDown = PolledInput.Down(Key.LeftShift) || PolledInput.Down(Key.RightShift),
                CustomScreenButtonDown = PolledInput.Down(Key.LeftAlt) || PolledInput.Down(Key.RightAlt)
            };
            lastHorizontal = horizontal;
            return value;
        }

        /// <summary>
        /// 毎フレーム呼び出して状態を更新
        /// </summary>
        public void Update()
        {
            // 固有攻撃ボタンの長押し時間を計測
            if (BasicAttackButton)
            {
                if (!wasBasicAttackButtonPressed)
                {
                    // ボタンが押された瞬間
                    basicAttackButtonPressTime = 0f;
                    wasBasicAttackButtonPressed = true;
                }
                else
                {
                    // 押され続けている
                    basicAttackButtonPressTime += UnityEngine.Time.deltaTime;
                }
            }
            else
            {
                // ボタンが離された
                basicAttackButtonPressTime = 0f;
                wasBasicAttackButtonPressed = false;
            }

            // 前フレームの横方向入力を記録（HorizontalDownの立ち上がり検出用）
            lastHorizontal = PolledInput.Axis(false);
        }
    }
    /// <summary>表示・非同期演出と入力のポーズ境界。Coreの停止理由とは独立して扱う。</summary>
    public static class GameplayPause
    {
        public static bool IsPaused { get; private set; }
        private static bool awaitRelease;
        private static int resumeFrames;
        public static bool InputBlocked => IsPaused || awaitRelease || resumeFrames > 0;
        // 表示時計の取得元を分離し、停止判定は常にこの境界で適用する。
        private static Olca.Core.Interfaces.ITimeProvider timeProvider = new UnityTimeProvider();
        public static float DeltaTime => IsPaused ? 0f : timeProvider.DeltaTime;
        public static void SetPaused(bool paused)
        {
            if (IsPaused == paused) return;
            IsPaused = paused;
            if (!paused) { awaitRelease = true; resumeFrames = 2; }
        }
        public static void UpdateInputBarrier() => UpdateInputBarrier(PolledInput.AnyPhysicalButton);
        public static void UpdateInputBarrier(bool anyKey)
        {
            if (!IsPaused && awaitRelease && !anyKey)
            { awaitRelease = false; resumeFrames = 2; }
        }
        public static void AdvanceLogicalFrame() { if (!IsPaused && !awaitRelease && resumeFrames > 0) resumeFrames--; }
        public static async Cysharp.Threading.Tasks.UniTask WaitAsync(System.Threading.CancellationToken ct = default)
        {
            while (IsPaused) await Cysharp.Threading.Tasks.UniTask.Yield(Cysharp.Threading.Tasks.PlayerLoopTiming.Update, ct);
            ct.ThrowIfCancellationRequested();
        }
        public static async Cysharp.Threading.Tasks.UniTask NextFrame(System.Threading.CancellationToken ct = default)
        {
            await Cysharp.Threading.Tasks.UniTask.Yield(Cysharp.Threading.Tasks.PlayerLoopTiming.Update, ct);
            await WaitAsync(ct);
        }
        public static async Cysharp.Threading.Tasks.UniTask Delay(int milliseconds, System.Threading.CancellationToken cancellationToken = default)
        {
            await WaitAsync(cancellationToken);
            float remaining = milliseconds / 1000f;
            while (remaining > 0f) { await NextFrame(cancellationToken); remaining -= DeltaTime; }
        }
        public static Cysharp.Threading.Tasks.UniTask Delay(System.TimeSpan duration, System.Threading.CancellationToken cancellationToken = default)
            => Delay((int)duration.TotalMilliseconds, cancellationToken);
    }
}

namespace Olca.Unity
{
    /// <summary>ゲーム保存と独立したキーボード設定。未知版・破損を上書きしない。</summary>
    public sealed class KeyboardBindingFileStore : GameplayBindingFileStore { public KeyboardBindingFileStore(string directory,CheckpointFileIo io=null):base(directory,false,io){} }
    public sealed class GamepadBindingFileStore : GameplayBindingFileStore { public GamepadBindingFileStore(string directory,CheckpointFileIo io=null):base(directory,true,io){} }
    public class GameplayBindingFileStore
    {
        private readonly bool gamepad;
        private string Device=>gamepad?"gamepad":"keyboard";
        private bool ValidateProfile(Olca.Core.Domain.InputBindingProfile value,out string error)=>gamepad?UnityInputProvider.ValidateGamepadProfile(value,out error):UnityInputProvider.ValidateKeyboardProfile(value,out error);
        [System.Runtime.Serialization.DataContract]
        private sealed class Document
        {
            [System.Runtime.Serialization.DataMember(IsRequired=true)] public int Version;
            [System.Runtime.Serialization.DataMember(IsRequired=true)] public string Device;
            [System.Runtime.Serialization.DataMember(IsRequired=true)] public Slot[] Slots;
        }
        [System.Runtime.Serialization.DataContract]
        private sealed class Slot
        {
            [System.Runtime.Serialization.DataMember(IsRequired=true)] public string Context;
            [System.Runtime.Serialization.DataMember(IsRequired=true)] public string Action;
            [System.Runtime.Serialization.DataMember(IsRequired=true)] public string Key;
        }
        private readonly CheckpointFileIo io;
        public string DirectoryPath { get; }
        public string ActivePath => System.IO.Path.Combine(DirectoryPath,Device+"-gameplay.json");
        private string BackupPath => System.IO.Path.Combine(DirectoryPath,Device+"-gameplay.backup.json");
        protected GameplayBindingFileStore(string directory, bool gamepad, CheckpointFileIo io=null)
        {
            this.gamepad=gamepad;
            DirectoryPath=System.IO.Path.GetFullPath(directory ?? throw new System.ArgumentNullException(nameof(directory)));
            this.io=io ?? new CheckpointFileIo();
        }
        private byte[] Encode(Olca.Core.Domain.InputBindingProfile profile)
        {
            var doc=new Document{Version=1,Device=Device,Slots=profile.Bindings.OrderBy(p=>p.Key.Context,System.StringComparer.Ordinal)
                .ThenBy(p=>p.Key.Action,System.StringComparer.Ordinal).Select(p=>new Slot{Context=p.Key.Context,Action=p.Key.Action,Key=p.Value}).ToArray()};
            using(var stream=new System.IO.MemoryStream()){
                new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Document)).WriteObject(stream,doc);return stream.ToArray();}
        }
        private Olca.Core.Domain.InputBindingProfile Decode(byte[] bytes)
        {
            if(bytes.Length==0 || bytes.Length>65536)throw new System.IO.InvalidDataException();
            Document doc;using(var stream=new System.IO.MemoryStream(bytes))
                doc=(Document)new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Document)).ReadObject(stream);
            if(doc==null || doc.Version!=1 || doc.Device!=Device || doc.Slots==null)throw new System.IO.InvalidDataException();
            var slots=new Dictionary<(string Device,string Context,string Action),string>();
            foreach(var slot in doc.Slots){if(slot==null)throw new System.IO.InvalidDataException();slots.Add((Device,slot.Context,slot.Action),slot.Key);}
            var profile=UnityInputProvider.DecodeSelectionSlots(slots,gamepad);
            if(!ValidateProfile(profile,out _))throw new System.IO.InvalidDataException();
            return profile;
        }
        private static bool Failure(System.Exception e) => e is System.IO.IOException || e is System.IO.InvalidDataException || e is System.UnauthorizedAccessException ||
            e is System.Runtime.Serialization.SerializationException || e is System.Xml.XmlException || e is System.ArgumentException || e is System.Security.SecurityException;
        public bool TryRead(out Olca.Core.Domain.InputBindingProfile profile,out string error)
        {
            profile=null;error=null;
            try{
                if(!System.IO.File.Exists(ActivePath)){
                    if(System.IO.Directory.Exists(ActivePath) || System.IO.File.Exists(BackupPath) || System.IO.Directory.Exists(BackupPath))throw new System.IO.InvalidDataException();
                    profile=gamepad?UnityInputProvider.CreateDefaultGamepadProfile():UnityInputProvider.CreateDefaultKeyboardProfile();return true;}
                profile=Decode(System.IO.File.ReadAllBytes(ActivePath));return true;
            }catch(System.Exception e)when(Failure(e)){error="操作設定を読み込めません。保存済みデータは変更していません。";return false;}
        }
        private bool writing;
        public bool TrySave(Olca.Core.Domain.InputBindingProfile profile,out string error)
        {
            error=null;
            if(!io.TryRequireWritable(ActivePath,BackupPath,out error))return false;
            if(writing){error="操作設定を保存中です";return false;}
            if(!ValidateProfile(profile,out error))return false;
            if(!TryRead(out _,out error))return false;
            var bytes=Encode(profile);string temporary=null;writing=true;
            try{
                if(AtomicSettingsWrite.TryCommit(io,DirectoryPath,ActivePath,BackupPath,"."+Device+"-",bytes,b=>{Decode(b);},Failure,out temporary))return true;
                error="操作設定を保存できません。現在の割当を維持します。";return false;
            }finally{writing=false;AtomicSettingsWrite.Cleanup(temporary,Failure);}

        }
    }
    /// <summary>変身演出だけの独立設定。攻略の保存・初期化と混ぜない。</summary>
    public sealed class TransformationPresentationFileStore
    {
        [System.Runtime.Serialization.DataContract] private sealed class Document {
            [System.Runtime.Serialization.DataMember(IsRequired=true)] public int Version;
            [System.Runtime.Serialization.DataMember(IsRequired=true)] public bool Short;
        }
        private readonly string directory;
        private readonly CheckpointFileIo io;
        private bool writing;
        public string ActivePath => System.IO.Path.Combine(directory,"transformation-presentation.json");
        private string BackupPath => ActivePath+".backup";
        public TransformationPresentationFileStore(string directory,CheckpointFileIo io=null)
        {this.directory=System.IO.Path.GetFullPath(directory);this.io=io??new CheckpointFileIo();}
        private static byte[] Encode(bool shortened){using(var stream=new System.IO.MemoryStream()){
            new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Document)).WriteObject(stream,new Document{Version=1,Short=shortened});return stream.ToArray();}}
        private static bool Decode(byte[] bytes){if(bytes.Length==0||bytes.Length>4096)throw new System.IO.InvalidDataException();
            using(var stream=new System.IO.MemoryStream(bytes)){var doc=(Document)new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Document)).ReadObject(stream);
                if(doc==null||doc.Version!=1)throw new System.IO.InvalidDataException();return doc.Short;}}
        private static bool Failure(System.Exception e)=>e is System.IO.IOException||e is System.UnauthorizedAccessException||e is System.Runtime.Serialization.SerializationException||e is System.Xml.XmlException||e is System.ArgumentException||e is System.Security.SecurityException;
        public bool TryRead(out bool shortened,out string error){shortened=false;error=null;try{
            if(!System.IO.File.Exists(ActivePath)){if(System.IO.Directory.Exists(ActivePath)||System.IO.File.Exists(BackupPath))throw new System.IO.IOException();return true;}
            shortened=Decode(System.IO.File.ReadAllBytes(ActivePath));return true;
        }catch(System.Exception e)when(Failure(e)){error="変身演出の設定を読めません。保存内容は変更していません。";return false;}}
        public bool TrySave(bool shortened,out string error){error=null;if(!io.TryRequireWritable(ActivePath,BackupPath,out error))return false;if(writing){error="演出設定を保存中です";return false;}if(!TryRead(out _,out error))return false;
            var bytes=Encode(shortened);string temporary=null;writing=true;try{
                if(AtomicSettingsWrite.TryCommit(io,directory,ActivePath,BackupPath,".form-",bytes,b=>{Decode(b);},Failure,out temporary))return true;
                error="演出設定を保存できません。現在の設定を維持します。";return false;
            }finally{writing=false;AtomicSettingsWrite.Cleanup(temporary,Failure);}

        }
    }

    /// <summary>百分率。既定100は既存のソース音量を増幅せず維持する。</summary>
    public sealed class AudioVolumeSettings
    {
        public int Master { get; } public int Bgm { get; } public int Effects { get; } public int Voice { get; }
        public AudioVolumeSettings(int master=100,int bgm=100,int effects=100,int voice=100)
        {if(new[]{master,bgm,effects,voice}.Any(v=>v<0||v>100))throw new System.ArgumentOutOfRangeException();Master=master;Bgm=bgm;Effects=effects;Voice=voice;}
        public float Gain(GameplayAudioChannel channel)=>Master*.01f*(channel==GameplayAudioChannel.Bgm?Bgm:channel==GameplayAudioChannel.Effects?Effects:Voice)*.01f;
    }
    public enum GameplayAudioChannel { Bgm,Effects,Voice }
    /// <summary>既存の全体Listenerには触れず、登録した実ソースへ全体×系統×元音量を反映する。</summary>
    public sealed class GameplayAudioRouter : System.IDisposable
    {
        private sealed class Route { public AudioSource Source;public GameplayAudioChannel Channel;public float BaseVolume; }
        private readonly List<Route> routes=new List<Route>();
        private readonly List<GameObject> owned=new List<GameObject>();
        private AudioVolumeSettings settings=new AudioVolumeSettings();private bool disposed;
        private bool bgmPending;
        public bool IsPaused { get; private set; }
        public AudioSource Bgm { get; } public AudioSource Effects { get; } public AudioSource Voice { get; }
        public GameplayAudioRouter(Transform parent)
        {
            AudioSource Create(string name,GameplayAudioChannel channel){var obj=new GameObject(name);obj.transform.SetParent(parent,false);owned.Add(obj);
                var source=obj.AddComponent<AudioSource>();source.playOnAwake=false;source.spatialBlend=0;source.loop=channel==GameplayAudioChannel.Bgm;Register(source,channel);return source;}
            Bgm=Create("GameplayBgmAudio",GameplayAudioChannel.Bgm);Effects=Create("GameplayEffectsAudio",GameplayAudioChannel.Effects);Voice=Create("GameplayVoiceAudio",GameplayAudioChannel.Voice);
        }
        public void Register(AudioSource source,GameplayAudioChannel channel)
        {
            if(disposed||source==null||!System.Enum.IsDefined(typeof(GameplayAudioChannel),channel))throw new System.ArgumentException();
            var prior=routes.FirstOrDefault(r=>r.Source==source);if(prior!=null){if(prior.Channel!=channel)throw new System.ArgumentException("音声系統は重複登録できません");return;}
            var route=new Route{Source=source,Channel=channel,BaseVolume=source.volume};routes.Add(route);source.volume=route.BaseVolume*settings.Gain(channel);if(IsPaused)source.Pause();
        }
        public void Unregister(AudioSource source)
        {
            var route = routes.FirstOrDefault(r => ReferenceEquals(r.Source, source));
            if (route == null) return;
            if (source != null) source.volume = route.BaseVolume;
            routes.Remove(route);
        }
        public void Apply(AudioVolumeSettings value){if(disposed)throw new System.ObjectDisposedException(nameof(GameplayAudioRouter));settings=value??throw new System.ArgumentNullException(nameof(value));
            foreach(var route in routes)if(route.Source!=null)route.Source.volume=route.BaseVolume*settings.Gain(route.Channel);}
        public void SetPaused(bool paused){if(disposed)return;if(IsPaused!=paused){IsPaused=paused;foreach(var route in routes)if(route.Source!=null){if(paused)route.Source.Pause();else route.Source.UnPause();}if(!paused&&Bgm!=null&&Bgm.clip!=null&&!Bgm.isPlaying)bgmPending=true;}if(!paused)StartPendingBgm();}
        public void PlayBgm(AudioClip clip){if(disposed)return;if(Bgm.clip!=clip){Bgm.Stop();Bgm.clip=clip;bgmPending=clip!=null;}StartPendingBgm();}
        // 非アクティブな所有者の曲指定は保持し、有効化・ポーズ解除で一度だけ開始する。
        private void StartPendingBgm(){if(!bgmPending||IsPaused||Bgm==null||!Bgm.isActiveAndEnabled||Bgm.clip==null)return;Bgm.Play();bgmPending=false;}
        public void PlayEffect(AudioClip clip){if(!disposed&&!IsPaused&&clip!=null)Effects.PlayOneShot(clip);}
        public void PlayVoice(AudioClip clip){if(disposed||clip==null||IsPaused)return;Voice.Stop();Voice.clip=clip;Voice.Play();}
        public void Dispose(){if(disposed)return;disposed=true;foreach(var route in routes)if(route.Source!=null){if(owned.Contains(route.Source.gameObject))route.Source.Stop();route.Source.volume=route.BaseVolume;}
            foreach(var obj in owned)if(obj!=null){if(UnityEngine.Application.isPlaying)Object.Destroy(obj);else Object.DestroyImmediate(obj);}routes.Clear();owned.Clear();}
    }
    public sealed class AudioVolumeFileStore
    {
        [System.Runtime.Serialization.DataContract] private sealed class Document {
            [System.Runtime.Serialization.DataMember(IsRequired=true)] public int Version;
            [System.Runtime.Serialization.DataMember(IsRequired=true)] public int Master;
            [System.Runtime.Serialization.DataMember(IsRequired=true)] public int Bgm;
            [System.Runtime.Serialization.DataMember(IsRequired=true)] public int Effects;
            [System.Runtime.Serialization.DataMember(IsRequired=true)] public int Voice;
        }
        private readonly string directory;private readonly CheckpointFileIo io;private bool writing;
        public string ActivePath=>System.IO.Path.Combine(directory,"audio-volumes.json");private string BackupPath=>ActivePath+".backup";
        public AudioVolumeFileStore(string directory,CheckpointFileIo io=null){this.directory=System.IO.Path.GetFullPath(directory);this.io=io??new CheckpointFileIo();}
        private static byte[] Encode(AudioVolumeSettings value){using(var stream=new System.IO.MemoryStream()){
            new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Document)).WriteObject(stream,new Document{Version=1,Master=value.Master,Bgm=value.Bgm,Effects=value.Effects,Voice=value.Voice});return stream.ToArray();}}
        private static AudioVolumeSettings Decode(byte[] bytes){if(bytes.Length==0||bytes.Length>4096)throw new System.IO.InvalidDataException();using(var stream=new System.IO.MemoryStream(bytes)){
            var doc=(Document)new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Document)).ReadObject(stream);if(doc==null||doc.Version!=1)throw new System.IO.InvalidDataException();return new AudioVolumeSettings(doc.Master,doc.Bgm,doc.Effects,doc.Voice);}}
        private static bool Failure(System.Exception e)=>e is System.IO.IOException||e is System.IO.InvalidDataException||e is System.UnauthorizedAccessException||e is System.Runtime.Serialization.SerializationException||e is System.Xml.XmlException||e is System.ArgumentException||e is System.Security.SecurityException;
        public bool TryRead(out AudioVolumeSettings value,out string error){value=new AudioVolumeSettings();error=null;try{
            if(!System.IO.File.Exists(ActivePath)){if(System.IO.Directory.Exists(ActivePath)||System.IO.File.Exists(BackupPath)||System.IO.Directory.Exists(BackupPath))throw new System.IO.IOException();return true;}
            value=Decode(System.IO.File.ReadAllBytes(ActivePath));return true;
        }catch(System.Exception e)when(Failure(e)){value=new AudioVolumeSettings(0);error="音量設定を読み込めません。安全のため消音し、既存ファイルは変更していません。";return false;}}
        public bool TrySave(AudioVolumeSettings value,out string error){error=null;if(!io.TryRequireWritable(ActivePath,BackupPath,out error))return false;if(value==null){error="音量設定が必要です";return false;}if(writing){error="音量設定を保存中です";return false;}if(!TryRead(out _,out error))return false;
            var bytes=Encode(value);string temporary=null;writing=true;try{
                if(AtomicSettingsWrite.TryCommit(io,directory,ActivePath,BackupPath,".audio-",bytes,b=>{Decode(b);},Failure,out temporary))return true;
                error="音量設定を保存できません。適用済みの音量を維持します。";return false;
            }finally{writing=false;AtomicSettingsWrite.Cleanup(temporary,Failure);}

        }
    }
    public sealed class DialogueTextSettingsStore
    {
        [System.Runtime.Serialization.DataContract] private sealed class Document {
            [System.Runtime.Serialization.DataMember(IsRequired=true)] public int Version;
            [System.Runtime.Serialization.DataMember(IsRequired=true)] public int Speed;
        }
        private readonly string directory;
        private readonly CheckpointFileIo io;
        private bool writing;
        public string ActivePath => System.IO.Path.Combine(directory,"dialogue-text.json");
        private string BackupPath => ActivePath+".backup";
        public DialogueTextSettingsStore(string directory,CheckpointFileIo io=null)
        {this.directory=System.IO.Path.GetFullPath(directory);this.io=io??new CheckpointFileIo();}
        private static byte[] Encode(Olca.Core.Domain.DialogueTextSpeed speed){using(var stream=new System.IO.MemoryStream()){
            new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Document)).WriteObject(stream,new Document{Version=1,Speed=(int)speed});return stream.ToArray();}}
        private static Olca.Core.Domain.DialogueTextSpeed Decode(byte[] bytes){if(bytes.Length==0||bytes.Length>4096)throw new System.IO.InvalidDataException();
            using(var stream=new System.IO.MemoryStream(bytes)){var doc=(Document)new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Document)).ReadObject(stream);
                if(doc==null||doc.Version!=1)throw new System.IO.InvalidDataException();if(!System.Enum.IsDefined(typeof(Olca.Core.Domain.DialogueTextSpeed),doc.Speed))throw new System.IO.InvalidDataException();return (Olca.Core.Domain.DialogueTextSpeed)doc.Speed;}}
        private static bool Failure(System.Exception e)=>e is System.IO.IOException||e is System.IO.InvalidDataException||e is System.UnauthorizedAccessException||e is System.Runtime.Serialization.SerializationException||e is System.Xml.XmlException||e is System.ArgumentException||e is System.Security.SecurityException;
        public bool TryRead(out Olca.Core.Domain.DialogueTextSpeed speed,out string error){speed=Olca.Core.Domain.DialogueTextSpeed.Normal;error=null;try{
            if(!System.IO.File.Exists(ActivePath)){if(System.IO.Directory.Exists(ActivePath)||System.IO.File.Exists(BackupPath)||System.IO.Directory.Exists(BackupPath))throw new System.IO.IOException();return true;}
            speed=Decode(System.IO.File.ReadAllBytes(ActivePath));return true;
        }catch(System.Exception e)when(Failure(e)){error="文字表示速度の設定を読めません。保存内容は変更していません。";return false;}}
        public bool TrySave(Olca.Core.Domain.DialogueTextSpeed speed,out string error){error=null;if(!io.TryRequireWritable(ActivePath,BackupPath,out error))return false;if(!System.Enum.IsDefined(typeof(Olca.Core.Domain.DialogueTextSpeed),speed)){error="文字表示速度が不正です";return false;}if(writing){error="文字表示速度設定を保存中です";return false;}if(!TryRead(out _,out error))return false;
            var bytes=Encode(speed);string temporary=null;writing=true;try{
                if(AtomicSettingsWrite.TryCommit(io,directory,ActivePath,BackupPath,".dialogue-",bytes,b=>{Decode(b);},Failure,out temporary))return true;
                error="文字表示速度設定を保存できません。現在の設定を維持します。";return false;
            }finally{writing=false;AtomicSettingsWrite.Cleanup(temporary,Failure);}

        }
    }

}

namespace Olca.Unity
{
    public enum CustomPadCommand { Left,Right,Up,Down,Decide,Cancel,Confirm,Customize,Undo,Details,Transform,PageUp,PageDown }
    public readonly struct CustomPadEvent
    {
        public readonly CustomPadCommand Command;public readonly long Timestamp;public readonly int Epoch;
        public CustomPadEvent(CustomPadCommand command,long timestamp,int epoch){Command=command;Timestamp=timestamp;Epoch=epoch;}
    }
    /// <summary>カスタム画面専用。押下だけを採取し、標準UIの同じSubmitとの二重送信を防ぐ。</summary>
    public sealed class CustomGamepadInput:System.IDisposable
    {
        private sealed class State {public readonly Dictionary<GamepadButton,bool> Buttons=new Dictionary<GamepadButton,bool>();public Vector2 Stick;public bool Armed;public int X,Y;}
        private static readonly GamepadButton[] Keys=UnityInputProvider.BindingButtons;
        private readonly string context;private int profileVersion=-1;
        private readonly HashSet<Gamepad> neutralRequired=new HashSet<Gamepad>();
        private readonly System.Func<bool> ownsKeyboard;
        private readonly System.Func<bool> usable,ownsUi;private readonly Dictionary<Gamepad,State> states=new Dictionary<Gamepad,State>();private readonly List<CustomPadEvent> pending=new List<CustomPadEvent>();private bool active,disposed;private readonly double offset;
        public int Epoch{get;private set;}
        public bool HasGamepad=>InputSystem.devices.OfType<Gamepad>().Any(p=>p.enabled);
        public CustomGamepadInput(System.Func<bool> usable,System.Func<bool> ownsUi=null,bool ownsKeyboard=true,System.Func<bool> keyboardOwned=null,string context="custom"){InputGuideActivity.EnsureInitialized();this.context=context;this.ownsKeyboard=keyboardOwned??(()=>ownsKeyboard);this.usable=usable??throw new System.ArgumentNullException(nameof(usable));this.ownsUi=ownsUi??usable;offset=System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency-Time.realtimeSinceStartupAsDouble;InputSystem.onEvent+=OnEvent;InputSystem.onDeviceChange+=Changed;}
        private static bool Neutral(State state)=>!state.Buttons.Values.Any(v=>v)&&state.Stick.sqrMagnitude<.25f;
        public void Reset(){Epoch++;pending.Clear();states.Clear();active=false;}
        private bool CheckActive()
        {
            if(profileVersion!=UnityInputProvider.GamepadProfileVersion){Reset();profileVersion=UnityInputProvider.GamepadProfileVersion;}
            bool now=!disposed&&usable();if(!now){if(active)Reset();return false;}if(active)return true;active=true;Epoch++;
            foreach(var pad in InputSystem.devices.OfType<Gamepad>().Where(p=>p.enabled)){var state=new State{Stick=pad.leftStick.ReadValue()};foreach(var key in Keys)state.Buttons[key]=pad[key].isPressed;state.Armed=Neutral(state)&&!neutralRequired.Contains(pad);states[pad]=state;}return true;
        }
        private void Changed(InputDevice device,InputDeviceChange change)
        {
            if(!(device is Gamepad pad))return;
            if(change==InputDeviceChange.Removed){Reset();neutralRequired.Remove(pad);}
            else if(change==InputDeviceChange.Disconnected||change==InputDeviceChange.Disabled||change==InputDeviceChange.Reconnected||change==InputDeviceChange.Enabled||change==InputDeviceChange.Added){Reset();neutralRequired.Add(pad);}
        }
        private void OnEvent(InputEventPtr evt,InputDevice device)
        {
            // キー側も既存カーソル／論理決定が所有する。マウスが残したButtonへのSubmitを重ねない。
            if(!disposed&&ownsKeyboard()&&device is Keyboard&&ownsUi()){UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);return;}
            if(!(device is Gamepad pad)||!pad.enabled||(!evt.IsA<StateEvent>()&&!evt.IsA<DeltaStateEvent>())||disposed)return;
            if(ownsUi())UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
            if(!CheckActive())return;
            if(!states.TryGetValue(pad,out var state))return;
            var before=new Dictionary<GamepadButton,bool>(state.Buttons);
            foreach(var key in Keys)if(pad[key].ReadValueFromEvent(evt,out float value))state.Buttons[key]=value>=pad[key].pressPointOrDefault;
            if(pad.leftStick.x.ReadUnprocessedValueFromEvent(evt,out float x))state.Stick.x=x;if(pad.leftStick.y.ReadUnprocessedValueFromEvent(evt,out float y))state.Stick.y=y;
            if(!state.Armed){if(Neutral(state)){state.Armed=true;neutralRequired.Remove(pad);}return;}
            long stamp=(long)System.Math.Round((evt.time+offset)*System.Diagnostics.Stopwatch.Frequency);
            void Add(CustomPadCommand command)=>pending.Add(new CustomPadEvent(command,stamp,Epoch));
            bool Held(string action)=>UnityInputProvider.ActiveGamepadProfile.Bindings.TryGetValue(("gamepad",context,action),out var value)&&value!=null&&state.Buttons[System.Enum.Parse<GamepadButton>(value)];
            bool Down(string action)=>UnityInputProvider.ActiveGamepadProfile.Bindings.TryGetValue(("gamepad",context,action),out var value)&&value!=null&&Held(action)&&!before[System.Enum.Parse<GamepadButton>(value)];
            int nextX=Held("Right")?1:Held("Left")?-1:state.Stick.x>.5f?1:state.Stick.x<-.5f?-1:0;
            int nextY=Held("Up")?1:Held("Down")?-1:state.Stick.y>.5f?1:state.Stick.y<-.5f?-1:0;
            if(nextX!=0&&nextX!=state.X)Add(nextX>0?CustomPadCommand.Right:CustomPadCommand.Left);else if(nextY!=0&&nextY!=state.Y)Add(nextY>0?CustomPadCommand.Up:CustomPadCommand.Down);state.X=nextX;state.Y=nextY;
            foreach(var command in new[]{CustomPadCommand.Cancel,CustomPadCommand.PageUp,CustomPadCommand.PageDown,CustomPadCommand.Details,CustomPadCommand.Transform,CustomPadCommand.Customize,CustomPadCommand.Undo,CustomPadCommand.Confirm,CustomPadCommand.Decide})if(Down(command.ToString())){Add(command);break;}

        }
        public CustomPadEvent[] Read(){CheckActive();var result=pending.ToArray();pending.Clear();return result;}
        public void Dispose(){if(disposed)return;disposed=true;InputSystem.onEvent-=OnEvent;InputSystem.onDeviceChange-=Changed;Reset();neutralRequired.Clear();}
    }
}

namespace Olca.Unity
{
    /// <summary>停止中メニューの画面内ナビゲーション。UI標準Updateの後のLateUpdateから呼ぶ。</summary>
    public sealed class MenuPadScope:System.IDisposable
    {
        private readonly CustomGamepadInput input;private readonly System.Func<bool> top;private readonly System.Func<IEnumerable<UnityEngine.UI.Button>> external;
        private UnityEngine.UI.Selectable[] linked=System.Array.Empty<UnityEngine.UI.Selectable>();
        private bool keyboardCancelArmed;
        private readonly System.Func<(bool held,bool down)> keyboardCancelState;
        private bool directionScroll=true;private Vector2 linkedScrollPosition;private bool linkedScrollTracked;
        private Transform root;private System.Action cancel;private UnityEngine.UI.ScrollRect scroll;private UnityEngine.UI.Selectable focused;private string preferred;private Vector2 lastPoint;private bool havePoint;private int version;private static int cancelFrame=-1;
        public string FocusName=>focused!=null?focused.name:null;
        private System.Func<UnityEngine.UI.Selectable,Vector2,UnityEngine.UI.Selectable> navigationResolver;
        public System.Func<UnityEngine.UI.Selectable,Vector2,UnityEngine.UI.Selectable> NavigationResolver
        {get=>navigationResolver;set{if(navigationResolver==value)return;navigationResolver=value;linked=System.Array.Empty<UnityEngine.UI.Selectable>();}}

        /// <summary>ゲーム操作を併用する表示では、メニュー決定/方向を採用せず取消だけ受ける。</summary>
        public bool CancelOnly {get;set;}
        public bool SuppressPadCancel {get;set;}
        public static bool IsTopmost(Transform root)
        {
            if(root==null||!root.gameObject.activeInHierarchy)return false;var es=UnityEngine.EventSystems.EventSystem.current;if(es==null)return true;
            var hits=new List<UnityEngine.EventSystems.RaycastResult>();es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es){position=new Vector2(Screen.width/2f,Screen.height/2f)},hits);
            return hits.Count==0||hits[0].gameObject.transform==root||hits[0].gameObject.transform.IsChildOf(root);
        }
        public MenuPadScope(System.Func<bool> top,System.Func<IEnumerable<UnityEngine.UI.Button>> external=null,System.Func<bool> keyboardOwned=null,System.Func<(bool held,bool down)> keyboardCancelState=null)
        {this.top=top;this.external=external;this.keyboardCancelState=keyboardCancelState??(()=> (PolledInput.Held(Key.Escape),PolledInput.Down(Key.Escape)));input=new CustomGamepadInput(Usable,Usable,ownsKeyboard:false,keyboardOwned:keyboardOwned,context:"menu");}
        private bool Typing()=>root!=null&&root.GetComponentsInChildren<UnityEngine.UI.InputField>().Any(f=>f.isFocused);
        private bool Usable()=>root!=null&&root.gameObject.activeInHierarchy&&top()&&!Typing();
        private UnityEngine.UI.Selectable[] Buttons()=>root==null?System.Array.Empty<UnityEngine.UI.Selectable>():root.GetComponentsInChildren<UnityEngine.UI.Selectable>().Concat((external?.Invoke()??System.Array.Empty<UnityEngine.UI.Button>()).Cast<UnityEngine.UI.Selectable>()).Where(b=>b!=null&&(b is UnityEngine.UI.Button||b is UnityEngine.UI.Slider||b is UnityEngine.UI.Toggle)&&b.gameObject.activeInHierarchy&&b.IsInteractable()).Distinct().ToArray();
        private static Vector2 Point(UnityEngine.UI.Selectable b)=>RectTransformUtility.WorldToScreenPoint(null,b.transform.TransformPoint(((RectTransform)b.transform).rect.center));
        private static UnityEngine.UI.Selectable Near(UnityEngine.UI.Selectable from,Vector2 direction,UnityEngine.UI.Selectable[] buttons)
        {var p=Point(from);return buttons.Where(b=>b!=from&&Vector2.Dot(Point(b)-p,direction)>.01f).OrderByDescending(b=>Vector2.Dot(Point(b)-p,direction)/(Point(b)-p).sqrMagnitude).FirstOrDefault();}
        private UnityEngine.UI.Selectable Neighbor(UnityEngine.UI.Selectable from,Vector2 direction,UnityEngine.UI.Selectable[] buttons)
        {if(navigationResolver==null)return Near(from,direction,buttons);var next=navigationResolver(from,direction);return next!=null&&buttons.Contains(next)?next:null;}
        public void Bind(Transform root,string preferred,System.Action cancel,UnityEngine.UI.ScrollRect scroll=null,bool restorePosition=false,bool directionScroll=true)
        {version++;input.Reset();var openingCancel=keyboardCancelState();keyboardCancelArmed=!openingCancel.held&&!openingCancel.down;this.root=root;this.preferred=preferred;this.cancel=cancel;this.scroll=scroll;this.directionScroll=directionScroll;linked=System.Array.Empty<UnityEngine.UI.Selectable>();focused=null;if(!restorePosition)havePoint=false;
            if(Usable()){var initial=Buttons().FirstOrDefault(b=>b.name==preferred);if(initial!=null)Focus(initial);}Refresh();}
        public void Suspend(){version++;input.Reset();NavigationResolver=null;root=null;focused=null;cancel=null;scroll=null;}
        private void Focus(UnityEngine.UI.Selectable button,bool follow=true)
        {focused=button;if(button==null)return;preferred=button.name;lastPoint=Point(button);havePoint=true;button.Select();if(follow)Follow(button);RefreshLinks(Buttons());}
        private void Follow(UnityEngine.UI.Selectable button)
        {
            foreach(var area in root.GetComponentsInChildren<UnityEngine.UI.ScrollRect>()){
                if(area.content==null||area.viewport==null||!button.transform.IsChildOf(area.content))continue;
                var corners=new Vector3[4];((RectTransform)button.transform).GetWorldCorners(corners);var topPoint=area.viewport.InverseTransformPoint(corners[1]);var bottomPoint=area.viewport.InverseTransformPoint(corners[0]);float move=topPoint.y>area.viewport.rect.yMax?area.viewport.rect.yMax-topPoint.y:bottomPoint.y<area.viewport.rect.yMin?area.viewport.rect.yMin-bottomPoint.y:0;
                if(move!=0){area.StopMovement();area.content.anchoredPosition+=new Vector2(0,move);}
            }
        }
        // 手動スクロール後は行と固定操作の実座標で方向ナビを更新する。
        private void RefreshLinks(UnityEngine.UI.Selectable[] buttons)
        {
            bool tracking=scroll!=null&&scroll.content!=null;var position=tracking?scroll.content.anchoredPosition:Vector2.zero;
            if(!linked.SequenceEqual(buttons)||tracking&&(!linkedScrollTracked||position!=linkedScrollPosition)){linked=buttons;foreach(var b in buttons)b.navigation=new UnityEngine.UI.Navigation{mode=UnityEngine.UI.Navigation.Mode.Explicit,selectOnLeft=b is UnityEngine.UI.Slider?null:Neighbor(b,Vector2.left,buttons),selectOnRight=b is UnityEngine.UI.Slider?null:Neighbor(b,Vector2.right,buttons),selectOnUp=Neighbor(b,Vector2.up,buttons),selectOnDown=Neighbor(b,Vector2.down,buttons)};}
            linkedScrollTracked=tracking;linkedScrollPosition=position;
        }
        private void Refresh()
        {
            if(!Usable())return;var buttons=Buttons();
            RefreshLinks(buttons);
            var selected=UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;var actual=buttons.FirstOrDefault(b=>b.gameObject==selected);
            if(actual!=null){bool changed=focused!=actual;focused=actual;preferred=actual.name;lastPoint=Point(actual);havePoint=true;if(changed){Follow(actual);RefreshLinks(buttons);}return;}
            var previous=focused;
            if(focused==null||!buttons.Contains(focused))focused=buttons.FirstOrDefault(b=>b.name==preferred)??(havePoint?buttons.OrderBy(b=>(Point(b)-lastPoint).sqrMagnitude).FirstOrDefault():buttons.FirstOrDefault());
            Focus(focused,focused!=previous);
        }
        public void Tick()
        {
            var commands=input.Read();if(!Usable())return;Refresh();
            var selected=UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
            // 開いた押下を戻るへ持ち越さず、完全な解放更新の後だけ新しいEscapeを受ける。
            var keyboardCancel=keyboardCancelState();
            if(!keyboardCancelArmed&&!keyboardCancel.held&&!keyboardCancel.down)keyboardCancelArmed=true;
            if(keyboardCancelArmed&&keyboardCancel.down&&cancelFrame!=Time.frameCount&&(selected==null||selected.GetComponent<UnityEngine.UI.InputField>()==null)){cancelFrame=Time.frameCount;cancel?.Invoke();return;}
            int current=version;
            foreach(var e in commands){if(current!=version||e.Epoch!=input.Epoch||!Usable())break;
                if(e.Command==CustomPadCommand.Cancel){if(!SuppressPadCancel)cancel?.Invoke();continue;}
                if(CancelOnly)continue;
                if(scroll!=null&&(e.Command==CustomPadCommand.PageUp||e.Command==CustomPadCommand.PageDown||directionScroll&&(e.Command==CustomPadCommand.Up||e.Command==CustomPadCommand.Down))){scroll.verticalNormalizedPosition=Mathf.Clamp01(scroll.verticalNormalizedPosition+(e.Command==CustomPadCommand.Up||e.Command==CustomPadCommand.PageUp?.2f:-.2f));continue;}
                if(e.Command==CustomPadCommand.Decide){if(focused!=null&&focused.IsInteractable()){if(focused is UnityEngine.UI.Button button)button.onClick.Invoke();else if(focused is UnityEngine.UI.Toggle toggle)toggle.isOn=!toggle.isOn;}continue;}
                if(focused is UnityEngine.UI.Slider slider&&(e.Command==CustomPadCommand.Left||e.Command==CustomPadCommand.Right)){float step=slider.wholeNumbers?1:(slider.maxValue-slider.minValue)*.1f;slider.value=Mathf.Clamp(slider.value+(e.Command==CustomPadCommand.Right?step:-step),slider.minValue,slider.maxValue);continue;}
                Vector2 direction=e.Command==CustomPadCommand.Left?Vector2.left:e.Command==CustomPadCommand.Right?Vector2.right:e.Command==CustomPadCommand.Up?Vector2.up:e.Command==CustomPadCommand.Down?Vector2.down:Vector2.zero;
                if(direction!=Vector2.zero&&focused!=null)Focus(Neighbor(focused,direction,Buttons())??focused);
            }
            if(scroll!=null){if(directionScroll&&PolledInput.Down(Key.UpArrow)||PolledInput.Down(Key.PageUp))scroll.verticalNormalizedPosition=Mathf.Clamp01(scroll.verticalNormalizedPosition+.2f);if(directionScroll&&PolledInput.Down(Key.DownArrow)||PolledInput.Down(Key.PageDown))scroll.verticalNormalizedPosition=Mathf.Clamp01(scroll.verticalNormalizedPosition-.2f);}
        }
        public void Dispose(){input.Dispose();Suspend();}
    }
}

namespace Olca.Unity
{
    /// <summary>カスタム中の戦闘描画だけを停止する時計。UI入力とUI演出は既存時計を使う。</summary>
    public static class BattleVisualClock
    {
        private static readonly System.Collections.Generic.HashSet<object> owners=new System.Collections.Generic.HashSet<object>();
        private static readonly System.Collections.Generic.Dictionary<UnityEngine.Animator,float> animators=new System.Collections.Generic.Dictionary<UnityEngine.Animator,float>();
        private static readonly System.Collections.Generic.HashSet<UnityEngine.ParticleSystem> particles=new System.Collections.Generic.HashSet<UnityEngine.ParticleSystem>();
        public static bool IsPaused=>owners.Count>0;
        public static float DeltaTime=>IsPaused?0f:GameplayPause.DeltaTime;
        public static void SetPaused(object owner,bool paused)
        {
            if(paused){owners.Add(owner);Refresh();return;}
            owners.Remove(owner);if(IsPaused)return;
            foreach(var entry in animators)if(entry.Key!=null)entry.Key.speed=entry.Value;
            foreach(var particle in particles)if(particle!=null&&particle.isPaused)particle.Play(false);
            animators.Clear();particles.Clear();
        }
        public static void Refresh()
        {
            if(!IsPaused)return;
            foreach(var animator in UnityEngine.Object.FindObjectsByType<UnityEngine.Animator>(UnityEngine.FindObjectsSortMode.None)){
                if(animator.GetComponentInParent<UnityEngine.Canvas>()!=null)continue;
                if(!animators.ContainsKey(animator))animators.Add(animator,animator.speed);
                animator.speed=0f;
            }
            foreach(var particle in UnityEngine.Object.FindObjectsByType<UnityEngine.ParticleSystem>(UnityEngine.FindObjectsSortMode.None)){
                if(particle.GetComponentInParent<UnityEngine.Canvas>()!=null||!particle.isPlaying)continue;
                particles.Add(particle);particle.Pause(false);
            }
        }
        public static async Cysharp.Threading.Tasks.UniTask NextFrame(System.Threading.CancellationToken ct=default)
        {
            await GameplayPause.NextFrame(ct);
            while(IsPaused)await GameplayPause.NextFrame(ct);
        }
        public static async Cysharp.Threading.Tasks.UniTask Delay(int milliseconds,System.Threading.CancellationToken cancellationToken=default)
        {
            while(IsPaused)await NextFrame(cancellationToken);
            await GameplayPause.WaitAsync(cancellationToken);
            float remaining=milliseconds/1000f;
            while(remaining>0f){await NextFrame(cancellationToken);remaining-=DeltaTime;}
        }
        public static Cysharp.Threading.Tasks.UniTask Delay(System.TimeSpan duration,System.Threading.CancellationToken cancellationToken=default)
            =>Delay((int)duration.TotalMilliseconds,cancellationToken);
    }
}

namespace Olca.Unity
{
    public enum InputGuideDevice { KeyboardMouse, Gamepad, Touch }
    /// <summary>入力の処理や割当を変えず、実際に操作した機器だけを表示側へ伝える。</summary>
    public static class InputGuideActivity
    {
        public static InputGuideDevice Current { get; private set; } = InputGuideDevice.KeyboardMouse;
        private static bool initialized;
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            UnityEngine.InputSystem.InputSystem.onEvent-=Observe;
            initialized=false;Current=InputGuideDevice.KeyboardMouse;EnsureInitialized();
        }
        public static void EnsureInitialized()
        {
            if(initialized)return;initialized=true;UnityEngine.InputSystem.InputSystem.onEvent+=Observe;
        }
        private static void Observe(UnityEngine.InputSystem.LowLevel.InputEventPtr evt,UnityEngine.InputSystem.InputDevice device)
        {
            if(device==null||!device.enabled||(!evt.IsA<UnityEngine.InputSystem.LowLevel.StateEvent>()&&!evt.IsA<UnityEngine.InputSystem.LowLevel.DeltaStateEvent>()))return;
            foreach(var control in evt.EnumerateChangedControls(device,magnitudeThreshold:.19f)){
                if(control.noisy||control.synthetic)continue;
                if(device is UnityEngine.InputSystem.Gamepad||device is UnityEngine.InputSystem.Joystick){Current=InputGuideDevice.Gamepad;return;}
                if(device is UnityEngine.InputSystem.Keyboard||device is UnityEngine.InputSystem.Mouse){Current=InputGuideDevice.KeyboardMouse;return;}
                if(device is UnityEngine.InputSystem.Touchscreen){Current=InputGuideDevice.Touch;return;}
            }
        }
    }
}

namespace Olca.Unity
{
    /// <summary>メニューと旧IInputProvider互換APIのフレーム読取。ゲーム用60Hzイベント列は生成しない。</summary>
    public static class PolledInput
    {
        public static bool Held(Key key)=>key!=Key.None&&InputSystem.devices.OfType<Keyboard>().Any(k=>k.enabled&&k[key].isPressed);
        public static bool Down(Key key)=>key!=Key.None&&InputSystem.devices.OfType<Keyboard>().Any(k=>k.enabled&&k[key].wasPressedThisFrame);
        // 旧anyKeyと同様にスティックの方向を物理ボタン扱いしない。
        public static bool AnyPhysicalButton=>InputSystem.devices.Where(d=>d.enabled).SelectMany(d=>d.allControls).OfType<ButtonControl>().Any(b=>!(b.parent is StickControl)&&b.isPressed);
        public static float Axis(bool vertical)
        {
            float value=(Held(vertical?Key.UpArrow:Key.RightArrow)||Held(vertical?Key.W:Key.D)?1:0)-(Held(vertical?Key.DownArrow:Key.LeftArrow)||Held(vertical?Key.S:Key.A)?1:0);
            // 互換ポーリングだけの既存軸設定。製品の時刻付き入力と保存リバインドは既存処理を維持する。
            foreach(var device in InputSystem.devices.Where(d=>d.enabled)){
                var stick=device is Gamepad pad?pad.leftStick:(device as Joystick)?.stick;if(stick==null)continue;
                var raw=stick.ReadUnprocessedValue();float candidate=vertical?raw.y:raw.x;if(Mathf.Abs(candidate)<.19f)candidate=0;
                if(Mathf.Abs(candidate)>Mathf.Abs(value))value=candidate;
            }
            return value;
        }
    }
}

#if UNITY_EDITOR
namespace Olca.Unity
{
    // ProjectSettingsは復元ZIP管理のため、既存コピーも明示依頼された新方式へ一度だけ更新する。
    internal static class InputBackendMigration
    {
        [UnityEditor.InitializeOnLoadMethod]
        private static void Schedule()=>UnityEditor.EditorApplication.delayCall+=EnsureNewInputBackend;
        [UnityEditor.MenuItem("Olca/設定/Input System のみを使用")]
        private static void EnsureNewInputBackend()
        {
            if(UnityEditor.AssetDatabase.IsAssetImportWorkerProcess()||UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)return;
            var assets=UnityEditor.AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if(assets.Length==0){UnityEngine.Debug.LogWarning("入力設定を読めません。Player SettingsでInput Systemのみを選択してください");return;}
            var settings=new UnityEditor.SerializedObject(assets[0]);var handler=settings.FindProperty("activeInputHandler");
            if(handler==null){UnityEngine.Debug.LogWarning("入力設定の項目を読めません。Player Settingsを確認してください");return;}
            if(handler.intValue==1)return;
            try{
                var root=System.IO.Directory.GetParent(UnityEngine.Application.dataPath).FullName;
                var backup=System.IO.Path.Combine(root,"Library","OlcaInputSystemMigration","ProjectSettings-before.asset");
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(backup));
                if(!System.IO.File.Exists(backup))System.IO.File.Copy(System.IO.Path.Combine(root,"ProjectSettings","ProjectSettings.asset"),backup,false);
                handler.intValue=1;settings.ApplyModifiedPropertiesWithoutUndo();
                UnityEngine.Debug.Log("入力設定をInput Systemのみに更新しました。Editorを一度再起動すると旧Input Managerが無効になります。元設定はLibrary/OlcaInputSystemMigrationに保全しました");
            }catch(System.Exception e)when(e is System.IO.IOException||e is System.UnauthorizedAccessException){UnityEngine.Debug.LogWarning("入力設定の保全に失敗したため自動更新しません: "+e.GetType().Name);}
        }
    }
}
#endif
