using PolledInput = Olca.Unity.PolledInput;
using Key = UnityEngine.InputSystem.Key;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Cysharp.Threading.Tasks;
using Olca.Core.Interfaces;
using Olca.Core.Logic.Battle;
using Olca.Core.Domain;
using Olca.Presentation.CustomScreen.CustomizeMode;

namespace Olca.Presentation.CustomScreen
{
    /// <summary>
    /// カスタム画面（カード選択UI）
    /// </summary>
    public class CustomScreenView : MonoBehaviour, ICustomScreenView, ICombatantInspectionView
    {
        /// <summary>
        /// 確定ボタンが押されてカスタム画面が確定された時に発行されるイベント。
        /// DungeonBattleController など外部コントローラーが購読して画面を閉じる処理を行う。
        /// </summary>
        public event System.Action OnCustomScreenConfirmed;
        [SerializeField] private CardVisualEntry[] cardVisuals=System.Array.Empty<CardVisualEntry>();
        private readonly Dictionary<string,Sprite> registeredIllustrations=new Dictionary<string,Sprite>();
        public Sprite GetCardIllustration(string id)
        {
            var assigned=cardVisuals?.FirstOrDefault(v=>v!=null&&v.CardId==id)?.Illustration;if(assigned!=null)return assigned;
            // 初期試用カードも本絵とミニアイコンを独立して解決する。明示登録は上で優先する。
            if(id!="sword"&&id!="fire_sword"&&id!="bomb"&&id!="heal"&&id!="shield"&&id!="tuning"&&id!="fire"&&id!="ice"&&!TrialInitialCardDefinitions.IsId(id))return null;
            if(!registeredIllustrations.TryGetValue(id,out var result)||result==null){
                var texture=Resources.Load<Texture2D>("OlcaCards/"+id);if(texture==null)return null;
                result=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f));result.name="OlcaCardArt_"+id;registeredIllustrations[id]=result;
            }
            return result;
        }
        /// <summary>同じIDでも既存フォールバックが攻撃定義なら、回復/防御能力を本絵で捏造しない。</summary>
        public Sprite GetCardIllustrationForCard(Card card)
        {
            if (card == null) return null;
            var assigned = cardVisuals?.FirstOrDefault(v => v != null && v.CardId == card.Id)?.Illustration;
            if (assigned != null) return assigned;
            return GetCardIllustration(UsesFallbackSword(card) ? "sword" : card.Id);
        }
        private static bool UsesFallbackSword(Card card) => card.Category == CardCategory.Attack && card.Series == CardSeries.Sword && (card.Id == "heal" || card.Id == "shield");
        public Sprite GetCardIconForCard(Card card)
        {
            if (card == null) return null;
            var assigned = cardVisuals?.FirstOrDefault(v => v != null && v.CardId == card.Id)?.CustomIcon;
            return assigned != null ? assigned : GetCardIcon(UsesFallbackSword(card) ? "sword" : card.Id);
        }
        private readonly Dictionary<string, Sprite> generatedMiniIcons = new Dictionary<string, Sprite>();
        public Sprite GetCardIcon(string id)
        {
            var assigned=cardVisuals?.FirstOrDefault(v=>v!=null&&v.CardId==id)?.CustomIcon;
            if(assigned!=null||(!TrialInitialCardDefinitions.IsId(id)&&id!="sword"&&id!="fire_sword"&&id!="heal"&&id!="shield"&&id!="bomb"&&id!="tuning"&&id!="fire"&&id!="ice"))return assigned;
            if(!generatedMiniIcons.TryGetValue(id,out var icon)||icon==null){
                icon=TrialInitialCardDefinitions.IsId(id)?TrialInitialMiniIcon.Create(id):(id=="sword"||id=="fire_sword"||id=="fire"||id=="ice")?SwordMiniIcon.Create(id=="fire_sword"):SupportMiniIcon.Create(id);
                generatedMiniIcons[id]=icon;
            }
            return icon;
        }
        public void ConfigureCardVisuals(IEnumerable<CardVisualEntry> entries)
        {
            var values=(entries??System.Array.Empty<CardVisualEntry>()).ToArray();var seen=new HashSet<string>();
            foreach(var value in values){
                if(value==null||string.IsNullOrWhiteSpace(value.CardId)||!seen.Add(value.CardId))throw new System.ArgumentException("カード素材IDが不正または重複しています");
                if(value.Illustration!=null&&value.Illustration==value.CustomIcon)throw new System.ArgumentException("本絵と専用miniは別Spriteが必要です");
            }
            cardVisuals=values.Select(v=>v.Copy()).ToArray();
            foreach(var view in handCardViews)if(view!=null)view.RefreshArtwork();
            if(customScreen!=null&&cursor!=null)UpdateCursorCardDisplay(cursor.CurrentIndex);
            UpdateSelectedCardDisplay();
        }

        [SerializeField] private TransformationVisualEntry[] transformationVisuals=System.Array.Empty<TransformationVisualEntry>();
        public string GetTransformationName(string id)
            => transformationVisuals?.FirstOrDefault(v=>v!=null&&v.Id==id)?.DisplayNameKana ?? CustomDisplay.Katakana(id);
        public Sprite GetTransformationIcon(string id)
            => transformationVisuals?.FirstOrDefault(v=>v!=null&&v.Id==id)?.Icon;
        public void ConfigureTransformationVisuals(IEnumerable<TransformationVisualEntry> entries)
        {
            var values=(entries??System.Array.Empty<TransformationVisualEntry>()).ToArray();
            var ids=new HashSet<string>();
            foreach(var value in values){
                if(value==null||string.IsNullOrWhiteSpace(value.Id)||!ids.Add(value.Id)||string.IsNullOrWhiteSpace(value.DisplayNameKana)||
                    System.Text.RegularExpressions.Regex.IsMatch(value.DisplayNameKana,@"[一-鿿々]"))
                    throw new System.ArgumentException("変身のIDとカナ名称を重複なく指定してください");
            }
            transformationVisuals=values.Select(v=>v.Copy()).ToArray();RefreshTransformationButtons();
        }
        private string TransformationStatusText()
        {
            if(transformations==null)return "";
            var value=transformations.HasActive?GetTransformationName(transformations.ActiveId)+" ノコリ "+transformations.RemainingPhases+" カイ":"変身なし（残り0回）";
            return transformations.PendingId==null?value:value+"\nカリセンタク "+GetTransformationName(transformations.PendingId)+"（カクテイゴ3カイ）";
        }

        [Header("カード配置")]
        [SerializeField] private Transform handCardContainer;
        [SerializeField] private GameObject handCardPrefab;
        [SerializeField] private Transform[] cardPositionMarkers; // カード位置マーカー（10個）

        [Header("壁マーカー（アニメーション用）")]
        [SerializeField] private RectTransform rightWall;
        [SerializeField] private RectTransform topWall;
        [SerializeField] private RectTransform bottomWall;

        [Header("UI要素")]
        [SerializeField] private Button confirmButton;
        [SerializeField] private Text costDisplay;
        [SerializeField] private Image selectedCardImage;
        [SerializeField] private Text selectedCardDescription;

        [Header("アニメーション設定")]
        [SerializeField] private float cardShootDuration = 0.35f;  // カード1枚あたりの射出時間
        [SerializeField] private float cardShootInterval = 0.05f; // カード間の射出間隔

        [Header("カーソル設定")]
        [SerializeField] private GameObject cursorIndicator;  // カーソル表示用のUI要素（枠線等）
        [SerializeField] private CanvasGroup screenCanvasGroup;  // 一時非表示用

        [Header("カスタマイズモード")]
        [SerializeField] private CustomizeModeView customizeModeView; // カスタマイズモードUI（子オブジェクト）
        [SerializeField] private Image customizeModeOverlay;          // モード中に画面全体にかける半透明オーバーレイ

        private CustomScreenSystem customScreen;
        private TransformationSelectionState transformations;
        private Text transformationStatus;
        private readonly List<Button> transformationButtons = new List<Button>();
        private void RefreshTransformationButtons()
        {
            int count = transformations?.AvailableDefinitions.Count ?? 0;
            if(transformationStatus==null&&confirmButton!=null){
                var obj=new GameObject("CustomTransformationStatus",typeof(RectTransform),typeof(Text));obj.transform.SetParent(confirmButton.transform.parent,false);
                transformationStatus=obj.GetComponent<Text>();transformationStatus.font=confirmButton.GetComponentInChildren<Text>()?.font;
                transformationStatus.fontSize=24;transformationStatus.alignment=TextAnchor.MiddleLeft;Olca.Presentation.Dungeon.UiLook.Label(transformationStatus);
                var rect=transformationStatus.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.anchoredPosition=new Vector2(350,-80);rect.sizeDelta=new Vector2(650,80);
            }
            if(transformationStatus!=null){
                transformationStatus.gameObject.SetActive(transformations!=null&&customScreen!=null&&customScreen.IsOpen&&(count>0||transformations.HasActive));
                transformationStatus.text=TransformationStatusText();
            }
            while (transformationButtons.Count > count) {
                var last = transformationButtons[transformationButtons.Count - 1];
                transformationButtons.RemoveAt(transformationButtons.Count - 1); Destroy(last.gameObject);
            }
            while (transformationButtons.Count < count && confirmButton != null) {
                int index = transformationButtons.Count;
                var obj = Instantiate(confirmButton.gameObject, confirmButton.transform.parent);obj.SetActive(true);
                obj.name = "TransformationChoice" + index;
                var button = obj.GetComponent<Button>(); button.onClick = new Button.ButtonClickedEvent();
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => {
                    if (!CanOpenTouchDetails()) return;
                    var state = transformations; var id = state.AvailableDefinitions[index].Id;int requestedView=padViewVersion;
                    System.Action select = () => {
                        if (this != null && isScreenVisible && !DetailsInputBlocked && requestedView==padViewVersion && ReferenceEquals(state, transformations) && !Olca.Unity.GameplayPause.InputBlocked) customScreen.Commands.Execute(new CustomScreenCommand(CustomCommandKind.PreviewTransformation, id));
                    };
                    if (queueConfirmation == null) select(); else queueConfirmation(pointerClickTimestamp(), select);
                });
                var rect = (RectTransform)obj.transform;
                rect.sizeDelta = new Vector2(230f, 64f);
                rect.anchoredPosition = AuthoredConfirmPosition + new Vector2(110f + (index % 2) * 250f, 550f + (index / 2) * 76f);
                var label = obj.GetComponentInChildren<Text>();
                if (label != null) {
                    label.fontSize=24;label.resizeTextForBestFit=true;label.resizeTextMinSize=16;label.resizeTextMaxSize=24;
                    label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;
                    label.rectTransform.offsetMin=new Vector2(8,4);label.rectTransform.offsetMax=new Vector2(-8,-4);
                    label.horizontalOverflow=HorizontalWrapMode.Wrap;label.verticalOverflow=VerticalWrapMode.Truncate;
                }
                ConfigureTouchDetails(button, () => ShowTouchTransformationDetails(index));
                transformationButtons.Add(button);
            }
            for (int i=0;i<transformationButtons.Count;i++) {
                var button=transformationButtons[i];var definition=transformations.AvailableDefinitions[i];
                bool visible=customScreen != null && customScreen.IsOpen && !customScreen.IsConfirming;
                button.gameObject.SetActive(visible);
                button.interactable=visible && !handAnimating && !transformations.IsUsed(definition.Id) && !Olca.Unity.GameplayPause.InputBlocked;
                var label=button.GetComponentInChildren<Text>();
                if(label!=null)label.text=(padTransformationIndex==i?"▶ ":"")+GetTransformationName(definition.Id)+"\n"+(transformations.IsUsed(definition.Id)?"使用済み":transformations.PendingId==definition.Id?"選択中":$"手札+{definition.HandSizeBonus}");
                var iconTransform=button.transform.Find("TransformationIcon");
                var sprite=GetTransformationIcon(definition.Id);
                if(iconTransform==null&&sprite!=null){
                    var obj=new GameObject("TransformationIcon",typeof(RectTransform),typeof(Image));obj.transform.SetParent(button.transform,false);iconTransform=obj.transform;
                    var rect=(RectTransform)iconTransform;rect.anchorMin=rect.anchorMax=new Vector2(0,.5f);rect.anchoredPosition=new Vector2(32,0);rect.sizeDelta=new Vector2(48,48);
                }
                if(iconTransform!=null){var image=iconTransform.GetComponent<Image>();image.sprite=sprite;image.preserveAspect=true;image.raycastTarget=false;iconTransform.gameObject.SetActive(sprite!=null);}
                if(label!=null)label.rectTransform.offsetMin=new Vector2(sprite!=null?62:8,4);

            }
        }
        private void OnHandChanged()
        {
            ResetCustomPad(false);
            if(customScreen==null || !customScreen.IsOpen || customScreen.IsConfirming)return;
            customizeSelectedCards.Clear();
            if(customizeModeView!=null)customizeModeView.Exit();
            if(customizeModeOverlay!=null)customizeModeOverlay.gameObject.SetActive(false);
            RefreshHandCardViews(); RefreshSelection();
        }
        public void BindTransformations(TransformationSelectionState transformations)
        {
            ResetCustomPad();
            UnbindTransformations();
            this.transformations = transformations;
            if (transformations != null) transformations.OnPreviewChanged += RefreshSelection;
            RefreshTransformationButtons();
        }

        private void UnbindTransformations()
        {
            if(transformations!=null)transformations.OnPreviewChanged-=RefreshSelection;
            transformations=null;
        }

        private void RefreshSelection()
        {
            if (customScreen == null) return;
            foreach (var view in handCardViews)
                view.UpdateSelection(customScreen.SelectedCards.Contains(view.Card));
            UpdateConfirmButton();
            UpdateCostDisplay();
            UpdateSelectedCardDisplay();
            RefreshTransformationButtons();
        }
        private System.Action<long, System.Action> queueConfirmation;
        private System.Func<long> pointerClickTimestamp;
        public void ConfigureLogicalConfirmation(System.Action<long, System.Action> queue, System.Func<long> pointerTimestamp)
        { queueConfirmation = queue; pointerClickTimestamp = pointerTimestamp; }

        public void HandleLogicalConfirmation(Olca.Core.Logic.Integration.LogicalInput input)
        {
            if (lastModeInputFrame==Time.frameCount||lastDetailsCloseFrame==Time.frameCount||lastPadFrame==Time.frameCount||DetailsInputBlocked||queueConfirmation == null || customScreen == null || !customScreen.IsOpen ||
                Olca.Unity.GameplayPause.InputBlocked || (customizeModeView != null && customizeModeView.IsActive)) return;
            if (!isScreenVisible) {
                // 復帰も取消と同じ論理入力で消費し、描画側で復帰した押下が後から選択取消へ届くのを防ぐ。
                if (input.MenuCancelButtonDown) ToggleCustomPresentation();
                return;
            }
            if (input.MenuDecideButtonDown) OnDecidePressed(true);
            if (input.MenuConfirmButtonDown) customScreen.Commands.Execute(new CustomScreenCommand(CustomCommandKind.Confirm));
            if (input.MenuCancelButtonDown) CancelSelection();
        }
        private List<HandCardView> handCardViews = new List<HandCardView>();
        private List<Card> inputHand = new List<Card>();
        private bool handAnimating;
        private CancellationTokenSource animationCts;
        private CustomScreenCursor cursor;
        private bool isScreenVisible = true;
        private Button undoCustomizationButton;
        private bool undoInProgress;
        private int lastUndoFrame = -1;

        // カスタマイズ選択中のカード（統合リスト）
        private readonly List<Card> customizeSelectedCards = new List<Card>();

        public void Initialize(CustomScreenSystem customScreen)
        {
            ApplyNarrowLayout(0f);
            StopHandPresentation();
            Olca.Unity.BattleVisualClock.SetPaused(this,false);
            // 再利用する共通ボタンの濃色文字は、背景用の白文字へ戻さない。
            foreach(var text in GetComponentsInChildren<Text>(true))
                if(text.GetComponent<Olca.Presentation.Dungeon.UiKanaLabel>()==null || text.GetComponentInParent<Button>(true)==null)
                    text.color=Color.white;
            // 明るい案内パネルはButton配下ではないため、再戦時も濃色を再適用する。
            Olca.Presentation.Dungeon.UiLook.Label(padGuide);
            Olca.Presentation.Dungeon.UiLook.Button(confirmButton);
            if(confirmButton!=null){var label=confirmButton.GetComponentInChildren<Text>();if(label!=null)label.text="確定";}
            if(cursorIndicator!=null){var image=cursorIndicator.GetComponent<Image>();if(image!=null){image.sprite=Resources.Load<Sprite>("OlcaUI/button-selected");image.type=Image.Type.Sliced;image.fillCenter=false;image.color=Color.white;}}
            Olca.Presentation.Dungeon.UiLook.Label(costDisplay);
            Olca.Presentation.Dungeon.UiLook.Label(selectedCardDescription);
            if(costDisplay!=null){costDisplay.fontSize=30;costDisplay.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,56);}
            if(selectedCardDescription!=null)selectedCardDescription.fontSize=28;
            // BgCustomはSceneに保存された元のsprite/colorを保持する。背景を共通部品で上書きしない。
            if(costDisplay!=null)costDisplay.color=Color.white;
            if(selectedCardDescription!=null)selectedCardDescription.color=Color.white;

            // 再初期化と破棄で同じ購読対応表を使う。
            if(this.customScreen!=null)UnbindCustomScreen();

            if (cursor != null) cursor.OnCursorMoved -= OnCursorMoved;
            gamepadInput?.Dispose();gamepadInput=new Olca.Unity.CustomGamepadInput(()=>IsCustomPadUiActive()&&!handAnimating,IsCustomPadUiActive);
            ResetCustomPad();
            this.customScreen = customScreen;
            if(isActiveAndEnabled&&customScreen.IsOpen)Olca.Unity.BattleVisualClock.SetPaused(this,true);
            customizeSelectedCards.Clear();
            if (customizeModeView != null) customizeModeView.Exit();
            if (customizeModeOverlay != null) customizeModeOverlay.gameObject.SetActive(false);
            if (selectedCardDescription != null)
            {
                EnsureCardDescriptionScroll();
            }
            EnsureUndoButton();
            UpdateUndoButton();

            // 確定ボタン
            confirmButton.onClick.AddListener(OnConfirmClicked);

            // イベント購読
            customScreen.OnScreenOpened += OnScreenOpened;
            customScreen.OnScreenClosed += OnBattleScreenClosed;
            customScreen.OnHandChanged += OnHandChanged;
            customScreen.OnConfirmed += OnConfirmed;

            // カーソル初期化
            cursor = new CustomScreenCursor();
            cursor.OnCursorMoved += OnCursorMoved;

            // カーソル表示を初期非表示
            if (cursorIndicator != null)
            {
                cursorIndicator.SetActive(false);
            }

            // カスタマイズ操作イベント購読
            customScreen.OnExceeded += OnCustomizeOperationCompleted;
            customScreen.OnTuned += OnCustomizeOperationCompleted;
            customScreen.OnFused += OnCustomizeOperationCompleted;
            customScreen.OnCustomizationUndone += OnCustomizationUndone;
            customScreen.OnSelectionFailed += OnCustomizeSelectionFailed;

            // CustomizeModeView のイベント購読
            if (customizeModeView != null)
            {
                customizeModeView.OnExecuteRequested -= OnCustomizeExecuteRequested;
                customizeModeView.OnCancelled -= OnCustomizeModeCancelled;
                customizeModeView.OnExecuteRequested += OnCustomizeExecuteRequested;
                customizeModeView.OnCancelled += OnCustomizeModeCancelled;
            }
            if (customScreen.IsOpen && !customScreen.IsConfirming) OnScreenOpened(new List<Card>(customScreen.CurrentHand));
        }

        private void Update()
        {
            if(customScreen!=null&&customScreen.IsOpen)Olca.Unity.BattleVisualClock.Refresh();
            bool padHandled=HandleCustomGamepad();
            UpdateUndoButton();
            RefreshHiddenCustomControls();
            RefreshTransformationButtons();
            if(!isScreenVisible)HideCustomGraphics();
            // 未初期化またはカスタム画面が開いていない場合は入力を受け付けない
            if (customScreen == null || !customScreen.IsOpen || customScreen.IsConfirming) return;

            if(!padHandled)
            {
                if(HandleCustomTap())return;
                HandleInput();
            }
        }

        private BattleSystem inspectionBattle;
        private readonly List<RaycastResult> outsideTapHits = new List<RaycastResult>();

        private readonly Queue<(Vector2 start,Vector2 end)> completedCustomTaps = new Queue<(Vector2,Vector2)>();
        private UnityEngine.InputSystem.Controls.TouchControl customTapTouch;
        private UnityEngine.InputSystem.LowLevel.IInputStateChangeMonitor customTapMonitor;
        private void RefreshCustomTapCapture()
        {
            if (UnityEngine.InputSystem.LowLevel.InputState.currentUpdateType != UnityEngine.InputSystem.LowLevel.InputUpdateType.Dynamic) return;
            completedCustomTaps.Clear();
            var current=Touchscreen.current?.primaryTouch;
            if (current==customTapTouch) return;
            StopCustomTapMonitor();
            customTapTouch=current;
            if(current!=null) customTapMonitor=UnityEngine.InputSystem.LowLevel.InputState.AddChangeMonitor(current.tap,(control,time,eventPtr,index)=>{
                // tapの瞬間のphaseと座標を同じ状態変更から取得する。後続接触の状態を読まない。
                if(eventPtr.valid && IsCustomPadUiActive() && current.tap.isPressed && current.phase.ReadValue()==UnityEngine.InputSystem.TouchPhase.Ended)
                    completedCustomTaps.Enqueue((current.startPosition.ReadValue(),current.position.ReadValue()));
            });
        }
        private void StopCustomTapMonitor()
        {
            if(customTapMonitor!=null && customTapTouch?.device.added==true)
                UnityEngine.InputSystem.LowLevel.InputState.RemoveChangeMonitor(customTapTouch.tap,customTapMonitor);
            customTapMonitor=null;customTapTouch=null;completedCustomTaps.Clear();
        }
        private bool HandleCustomTap()
        {
            if (!IsCustomPadUiActive() || handAnimating || DetailsInputBlocked ||
                (customizeModeView != null && customizeModeView.IsActive))
            { completedCustomTaps.Clear(); return false; }
            while(completedCustomTaps.Count>0){
                var tap=completedCustomTaps.Dequeue();
                if(HandleCompletedCustomTap(tap.start,tap.end)){completedCustomTaps.Clear();return true;}
            }
            return false;
        }
        private bool HandleCompletedCustomTap(Vector2 start,Vector2 end)
        {
            var battleView = GetComponentInParent<Olca.Presentation.Battle.BattleView>();
            if (battleView != null && battleView.ContainsPlayerStatusPoint(start) &&
                battleView.ContainsPlayerStatusPoint(end))
            {
                OpenCombatantDetails(0);
                return true;
            }

            if (!isScreenVisible) return false;

            var panel = transform.Find("BgCustom") as RectTransform
                ?? transform.parent?.Find("BgCustom") as RectTransform;
            var eventSystem = EventSystem.current;
            if (panel == null || eventSystem == null) return false;

            var canvas = panel.GetComponentInParent<Canvas>()?.rootCanvas;
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera : null;

            bool IsOutsidePanel(Vector2 position)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(panel, position, camera))
                    return false;

                // 画面外側のポーズなど、独立したUI操作を優先する。
                eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = position }, outsideTapHits);
                return !outsideTapHits.Exists(hit => hit.module is GraphicRaycaster &&
                    ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit.gameObject) != null);
            }

            if (!IsOutsidePanel(start) || !IsOutsidePanel(end))
                return false;

            ToggleCustomPresentation();
            return true;
        }
        private GameObject hiddenCustomControls;
        private readonly Dictionary<Graphic,(bool enabled,bool raycast)> hiddenCustomGraphics=new Dictionary<Graphic,(bool,bool)>();
        public bool IsCustomPresentationHidden => !isScreenVisible;
        public void ToggleCustomPresentation()
        {
            if(!IsCustomPadUiActive()||handAnimating||customizeModeView!=null&&customizeModeView.IsActive)return;
            lastModeInputFrame=Time.frameCount;padViewVersion++;
            ClosePadDetails();SetScreenVisibility(!isScreenVisible);
        }
        private void HideCustomGraphics()
        {
            foreach(var graphic in GetComponentsInChildren<Graphic>(true)){
                if(detailsPanel!=null&&graphic.transform.IsChildOf(detailsPanel.transform)||hiddenCustomControls!=null&&graphic.transform.IsChildOf(hiddenCustomControls.transform))continue;
                if(!hiddenCustomGraphics.ContainsKey(graphic))hiddenCustomGraphics.Add(graphic,(graphic.enabled,graphic.raycastTarget));
                graphic.enabled=false;graphic.raycastTarget=false;
            }
            if(hiddenCustomControls!=null)hiddenCustomControls.SetActive(detailsPanel==null||!detailsPanel.activeSelf);
        }
        private void EnsureHiddenCustomControls()
        {
            if(hiddenCustomControls!=null||confirmButton==null)return;
            hiddenCustomControls=new GameObject("HiddenCustomControls",typeof(RectTransform));hiddenCustomControls.transform.SetParent(transform,false);
            var area=(RectTransform)hiddenCustomControls.transform;area.anchorMin=Vector2.zero;area.anchorMax=Vector2.one;area.offsetMin=area.offsetMax=Vector2.zero;
            for(int i=0;i<2;i++){
                int action=i;var obj=Instantiate(confirmButton.gameObject,hiddenCustomControls.transform);obj.SetActive(true);obj.name=i==0?"RestoreCustomPresentation":"InspectEnemies";
                var button=obj.GetComponent<Button>();button.onClick=new Button.ButtonClickedEvent();button.navigation=new Navigation{mode=Navigation.Mode.None};
                button.onClick.AddListener(()=>{if(!IsCustomPadUiActive())return;if(action==0)ToggleCustomPresentation();else OpenCombatantDetails(1);});
                var rect=(RectTransform)obj.transform;rect.anchorMin=rect.anchorMax=new Vector2(.33f+i*.34f,.96f);rect.anchoredPosition=Vector2.zero;rect.sizeDelta=new Vector2(270,52);
                var label=obj.GetComponentInChildren<Text>();if(label!=null){label.text=i==0?"カスタムにもどる":"テキのジョウタイ";label.fontSize=24;}
                Olca.Presentation.Dungeon.UiLook.Button(button);
            }
            hiddenCustomControls.SetActive(false);
        }
        private int inspectionIndex=>detailsDialog!=null?detailsDialog.InspectionIndex:-1;
        public void BindCombatants(BattleSystem battle)
        {
            inspectionBattle=battle;ClosePadDetails();SetScreenVisibility(true);RefreshHiddenCustomControls();
        }
        private Enemy[] InspectionEnemies()=>inspectionBattle?.Enemies.Where(e=>!e.IsDead).ToArray()??System.Array.Empty<Enemy>();
        private void RefreshHiddenCustomControls()
        {
            bool visible=inspectionBattle!=null&&!inspectionBattle.IsGameOver&&customScreen!=null&&customScreen.IsOpen&&!customScreen.IsConfirming;
            if(!visible&&!isScreenVisible)SetScreenVisibility(true);

            if(DetailsOpen&&inspectionIndex>=0&&!visible)ClosePadDetails();
        }
        public void OpenCombatantDetails(int index)
        {
            if(!IsCustomPadUiActive()||handAnimating||inspectionBattle==null||inspectionBattle.IsGameOver||index<0)return;
            var enemies=InspectionEnemies();if(index>enemies.Length)return;
            if(index>0&&isScreenVisible)return;
            if(!CanStartDetails())return;EnsureDetailsDialog().SetCombatants(inspectionBattle,index);OpenDetailsDialog();
        }

        private void EnsureUndoButton()
        {
            if (undoCustomizationButton != null || confirmButton == null) return;
            // 既存の確定ボタンの見た目を使い、選択順表示を避けて確定ボタンの右隣へ置く。
            var obj = Instantiate(confirmButton.gameObject, confirmButton.transform.parent);obj.SetActive(true);
            obj.name = "UndoCustomizationButton";
            undoCustomizationButton = obj.GetComponent<Button>();
            undoCustomizationButton.onClick = new Button.ButtonClickedEvent();
            undoCustomizationButton.onClick.AddListener(OnUndoClicked);
            undoCustomizationButton.navigation = new Navigation { mode = Navigation.Mode.None };
            var rect = (RectTransform)obj.transform;
            var confirmRect = (RectTransform)confirmButton.transform;
            rect.sizeDelta = new Vector2(280f, confirmRect.sizeDelta.y);
            rect.anchoredPosition = AuthoredConfirmPosition + new Vector2(320f, 0f);
            var label = obj.GetComponentInChildren<Text>();
            if (label != null)
            {
                label.text = "加工を戻す";
                label.fontSize = 28;
                label.resizeTextForBestFit = false;
                var textRect = label.rectTransform;
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            }
        }

        private void UpdateUndoButton()
        {
            Olca.Presentation.Dungeon.UiLook.Button(undoCustomizationButton);
            if (undoCustomizationButton == null) return;
            // 閉鎖位置ではボタン右端がHUD側へ残るため、操作画面の表示中だけ描画する。
            bool visible = customScreen != null && customScreen.IsOpen && !customScreen.IsConfirming && !(customizeModeView!=null&&customizeModeView.IsActive);
            undoCustomizationButton.gameObject.SetActive(visible);
            undoCustomizationButton.interactable = visible && customScreen.CanUndoCustomization &&
                !undoInProgress && lastUndoFrame != Time.frameCount;
        }

        private void OnUndoClicked()
        {
            if (Olca.Unity.GameplayPause.InputBlocked || DetailsInputBlocked) return;
            if (customScreen == null || !customScreen.CanUndoCustomization || undoInProgress || lastUndoFrame == Time.frameCount) return;
            undoInProgress = true;
            lastUndoFrame = Time.frameCount;
            try { customScreen.Commands.Execute(new CustomScreenCommand(CustomCommandKind.Undo)); }
            finally { undoInProgress = false; UpdateUndoButton(); }
        }

        private void OnCustomizationUndone()
        {
            ResetCustomPad();
            customizeSelectedCards.Clear();
            if (customizeModeView != null) customizeModeView.Exit();
            if (customizeModeOverlay != null) customizeModeOverlay.gameObject.SetActive(false);
            RefreshHandCardViews();
            // 加工結果以降の選択解除を使用順アイコンにも反映する。
            UpdateSelectedCardDisplay();
            UpdateUndoButton();
        }

        /// <summary>
        /// 入力処理
        /// </summary>
        private bool IsCustomPadUiActive()=>this!=null&&gameObject.activeInHierarchy&&customScreen!=null&&customScreen.IsOpen&&!customScreen.IsConfirming&&!Olca.Unity.GameplayPause.InputBlocked;
        private Olca.Unity.CustomGamepadInput gamepadInput;
        private int padTransformationIndex=-1,lastPadFrame=-1,padViewVersion,lastModeInputFrame=-1;
        private int lastDetailsCloseFrame=-1;
        private Olca.Presentation.Management.DialogManager detailsDialogs;
        private Olca.Presentation.Management.DialogOwnerScope detailsOwner;
        private bool DetailsInputBlocked=>customScreen==null||(detailsPanel!=null&&detailsPanel.activeSelf)||(detailsDialogs!=null&&(detailsDialogs.ActiveCount>0||detailsDialogs.Blocks(detailsOwner)||lastDetailsCloseFrame==Time.frameCount));
        public void ConfigureDetailsManagement(Olca.Presentation.Management.DialogManager dialogs){ClosePadDetails();detailsOwner?.Dispose();detailsOwner=null;detailsDialogs=dialogs;}
        // システムポーズへ入力所有を渡す前に、読取専用Popupのticketだけを返す。
        public void CloseDetailsForSystemPause(){if(detailsDialogs!=null)ClosePadDetails();}
        private CustomCardDetailsDialog detailsDialog;
        private bool DetailsOpen=>detailsDialog!=null&&detailsDialog.IsOpen;
        private GameObject detailsPanel=>detailsDialog!=null?detailsDialog.gameObject:null;
        private GameObject padGuidePanel;private Text padGuide;
        private void DismissPadDetails(){if(detailsDialog!=null)detailsDialog.Dismiss();}
        private void ResetCustomPad(bool resetFocus=true){foreach(var hold in touchDetailHolds)hold.CancelPress();padViewVersion++;gamepadInput?.Reset();if(resetFocus)padTransformationIndex=-1;ClosePadDetails();SetScreenVisibility(true);}
        private void OnEnable()
        {
            InputSystem.onBeforeUpdate-=RefreshCustomTapCapture;
            InputSystem.onBeforeUpdate+=RefreshCustomTapCapture;
            RefreshCustomTapCapture();
            Canvas.preWillRenderCanvases+=RefreshKana;
            if(customScreen!=null&&customScreen.IsOpen){
                Olca.Unity.BattleVisualClock.SetPaused(this,true);
                // 無効化前のタスクを再利用せず、現在の手札から表示を作り直す。
                if(cursor!=null&&handCardPrefab!=null)RefreshHandCardViews();
            }
        }
        private string authoredPadGuideText, narrowPadGuideText;
        private NarrowCustomLayout narrowLayout;
        private float narrowLayoutAmount;
        // 幅を保ったまま、狭い比率で余る高さを本文と操作の間隔へ配分する。
        public void ApplyNarrowLayout(float amount)
        {
            if (amount <= 0f && narrowLayout == null){RefreshHierarchyLayout();return;}
            if (narrowLayout == null) narrowLayout = new NarrowCustomLayout();
            narrowLayoutAmount = Mathf.Clamp01(amount);
            narrowLayout.Apply(this, narrowLayoutAmount);
            if (!handAnimating)
            {
                for (int i=0;i<handCardViews.Count;i++)
                    if(handCardViews[i]!=null)((RectTransform)handCardViews[i].transform).anchoredPosition=GetCardPosition(i);
                if(cursorIndicator!=null&&cursorIndicator.activeSelf&&cursor!=null)UpdateCursorIndicator(cursor.CurrentIndex);
            }
            RefreshHierarchyLayout();
        }
        private Vector2 AuthoredConfirmPosition => narrowLayout?.Position((RectTransform)confirmButton.transform) ?? ((RectTransform)confirmButton.transform).anchoredPosition;

        private Text focusHeading, handHeading, selectionHeading, selectionHint, primaryGuide;
        private Image readingSurface;
        private bool processingHierarchyHidden, processingCostWasActive, processingQueueWasActive;
        internal int SelectionOrdinal(Card card)
        {
            if(customScreen==null)return 0;
            for(int i=0;i<customScreen.SelectedCards.Count;i++)if(ReferenceEquals(customScreen.SelectedCards[i],card))return i+1;
            return 0;
        }
        private Text HierarchyLabel(ref Text label,string name)
        {
            if(label!=null)return label;
            var obj=new GameObject(name,typeof(RectTransform),typeof(Text));obj.transform.SetParent(transform,false);label=obj.GetComponent<Text>();
            label.font=selectedCardDescription!=null?selectedCardDescription.font:costDisplay.font;label.raycastTarget=false;label.alignment=TextAnchor.MiddleLeft;
            label.horizontalOverflow=HorizontalWrapMode.Wrap;label.verticalOverflow=VerticalWrapMode.Truncate;
            var rect=label.rectTransform;rect.anchorMin=rect.anchorMax=((RectTransform)transform).pivot;rect.pivot=new Vector2(0,.5f);
            return label;
        }
        private void RefreshHierarchyLayout()
        {
            var bg=transform.Find("BgCustom");var hand=handCardContainer as RectTransform;
            if(bg==null||hand==null||costDisplay==null||selectedCardDescription==null||selectedCardDescription.font==null)return;
            float amount=narrowLayoutAmount,center=hand.localPosition.x,left=center-350;
            if(readingSurface==null){
                var obj=new GameObject("CustomReadingSurface",typeof(RectTransform),typeof(Image));obj.transform.SetParent(transform,false);obj.transform.SetSiblingIndex(bg.GetSiblingIndex()+1);
                readingSurface=obj.GetComponent<Image>();readingSurface.raycastTarget=false;readingSurface.color=new Color(.12f,.19f,.26f,.9f);
                var rect=readingSurface.rectTransform;rect.anchorMin=rect.anchorMax=((RectTransform)transform).pivot;
            }
            bool visible=customScreen!=null&&customScreen.IsOpen;bool processing=customizeModeView!=null&&customizeModeView.IsActive;readingSurface.gameObject.SetActive(visible);
            if(customizeModeOverlay!=null)customizeModeOverlay.color=Color.clear;
            readingSurface.rectTransform.localPosition=new Vector3(center-20,0,0);readingSurface.rectTransform.sizeDelta=new Vector2(860,Mathf.Lerp(900,1540,amount));
            void Place(Text label,float x,float y,float width,float height,int size){label.rectTransform.localPosition=new Vector3(x,y,0);label.rectTransform.sizeDelta=new Vector2(width,height);label.fontSize=size;label.resizeTextForBestFit=false;label.color=new Color(.72f,.9f,.96f,1);}
            var area=selectedCardImage!=null?selectedCardImage.transform.parent as RectTransform:null;
            var focus=HierarchyLabel(ref focusHeading,"FocusHeading");focus.gameObject.SetActive(visible);focus.text=processing?"ケッカ":"フォーカス";
            Place(focus,left,(area!=null?area.localPosition.y+area.rect.height*.5f:400)+Mathf.Lerp(16,28,amount),Mathf.Lerp(150,300,amount),Mathf.Lerp(30,44,amount),Mathf.RoundToInt(Mathf.Lerp(24,34,amount)));
            var heading=HierarchyLabel(ref handHeading,"HandHeading");heading.text=processing?$"ソザイをえらぶ　{inputHand.Count}マイ":$"テフダ　{inputHand.Count}マイ";
            Place(heading,left,hand.localPosition.y+Mathf.Lerp(137.5f,147.5f,amount),700,Mathf.Lerp(24,40,amount),Mathf.RoundToInt(Mathf.Lerp(22,32,amount)));
            // 変身候補の案内が同じ狭幅の余白を使う場合は、追加見出しだけを控える。
            heading.gameObject.SetActive(visible&&!(amount>.5f&&transformationStatus!=null&&transformationStatus.gameObject.activeSelf));
            var cost=costDisplay.rectTransform;cost.localPosition=new Vector3(center+200,cost.localPosition.y,cost.localPosition.z);costDisplay.alignment=TextAnchor.MiddleRight;
            var selected=HierarchyLabel(ref selectionHeading,"SelectionHeading");selected.gameObject.SetActive(visible);selected.text=processing?$"ソザイ　{customizeSelectedCards.Count} / 2":$"シヨウジュン　{customScreen?.SelectedCards.Count??0} / {customScreen?.MaxSelectionCount??5}";
            Place(selected,left,cost.localPosition.y,340,cost.rect.height,Mathf.RoundToInt(Mathf.Lerp(24,32,amount)));
            var guide=HierarchyLabel(ref primaryGuide,"CustomSelectionGuide");
            Place(guide,left,Mathf.Lerp(hand.localPosition.y,cost.localPosition.y,.62f),740,Mathf.Lerp(110,140,amount),Mathf.RoundToInt(Mathf.Lerp(22,30,amount)));
            RefreshPrimaryGuide();RefreshConfirmCaption();
            var indicator=transform.Find("SelectionIndicator") as RectTransform;
            // 通常使用のコストと取消列は、加工中だけ元のactive状態を保管して退避する。
            if(processing&&!processingHierarchyHidden){processingCostWasActive=costDisplay.gameObject.activeSelf;processingQueueWasActive=indicator!=null&&indicator.gameObject.activeSelf;processingHierarchyHidden=true;}
            if(processing){costDisplay.gameObject.SetActive(false);if(indicator!=null)indicator.gameObject.SetActive(false);}
            else if(processingHierarchyHidden){costDisplay.gameObject.SetActive(processingCostWasActive);if(indicator!=null)indicator.gameObject.SetActive(processingQueueWasActive);processingHierarchyHidden=false;}
            if(indicator!=null){foreach(Transform slot in indicator){var number=slot.Find("QueueOrder")?.GetComponent<Text>();if(number!=null)number.fontSize=Mathf.RoundToInt(Mathf.Lerp(18,28,amount));}var hint=HierarchyLabel(ref selectionHint,"SelectionHint");hint.gameObject.SetActive(visible&&!processing);hint.text="さいごの1マイ\nをもどす";Place(hint,indicator.localPosition.x+190,indicator.localPosition.y,210,indicator.rect.height,Mathf.RoundToInt(Mathf.Lerp(18,26,amount)));hint.color=new Color(.63f,.8f,.86f,.9f);}
            foreach(var view in handCardViews)if(view!=null)view.SetSelectionPresentation(amount);
        }

        private sealed class NarrowCustomLayout
        {
            private sealed class RectState
            {
                public Vector2 Position, Size; public float LocalY;
                public RectState(RectTransform rect){Position=rect.anchoredPosition;Size=rect.sizeDelta;LocalY=rect.localPosition.y;}
            }
            private sealed class Frame
            {
                public Image Image; public Sprite Original, Sliced; public Image.Type Type; public float Multiplier;
                public Frame(Image image,Vector4 border,float multiplier)
                {
                    Image=image;Original=image.sprite;Type=image.type;Multiplier=image.pixelsPerUnitMultiplier;
                    if(Original!=null){Sliced=Sprite.Create(Original.texture,Original.rect,Original.pivot/Original.rect.size,Original.pixelsPerUnit,0,SpriteMeshType.FullRect,border);Sliced.name=Original.name+"_NarrowFrame";}
                    NarrowMultiplier=multiplier;
                }
                private readonly float NarrowMultiplier;
                public void Apply(bool narrow){if(Image==null)return;Image.sprite=narrow&&Sliced!=null?Sliced:Original;Image.type=narrow&&Sliced!=null?Image.Type.Sliced:Type;Image.pixelsPerUnitMultiplier=narrow?NarrowMultiplier:Multiplier;}
                public void Dispose(){Apply(false);if(Sliced!=null){if(Application.isPlaying)Destroy(Sliced);else DestroyImmediate(Sliced);}}
            }
            private readonly Dictionary<RectTransform,RectState> rects=new Dictionary<RectTransform,RectState>();
            private sealed class TextState
            {
                public int Size, Min, Max; public bool BestFit;
                public TextState(Text text){Size=text.fontSize;BestFit=text.resizeTextForBestFit;Min=text.resizeTextMinSize;Max=text.resizeTextMaxSize;}
                public void Restore(Text text){text.fontSize=Size;text.resizeTextForBestFit=BestFit;text.resizeTextMinSize=Min;text.resizeTextMaxSize=Max;}
            }
            private readonly Dictionary<Text,TextState> fonts=new Dictionary<Text,TextState>();
            private readonly List<Text> deadFonts=new List<Text>();
            private readonly List<RectTransform> deadRects=new List<RectTransform>();
            private Frame backgroundFrame, trackFrame;
            private RectState State(RectTransform rect){if(!rects.TryGetValue(rect,out var state)){state=new RectState(rect);rects.Add(rect,state);}return state;}
            public Vector2 Position(RectTransform rect)=>rect!=null&&rects.TryGetValue(rect,out var state)?state.Position:rect.anchoredPosition;
            private void Move(RectTransform rect,float y,float amount,float? height=null,float? width=null,float offsetX=0)
            {
                if(rect==null)return;var state=State(rect);rect.anchoredPosition=state.Position+new Vector2(offsetX*amount,(y-state.LocalY)*amount);
                rect.sizeDelta=new Vector2(width.HasValue?Mathf.Lerp(state.Size.x,width.Value,amount):state.Size.x,height.HasValue?Mathf.Lerp(state.Size.y,height.Value,amount):state.Size.y);
            }
            private void Font(Text text,int size,float amount){if(text==null)return;if(!fonts.TryGetValue(text,out var original)){original=new TextState(text);fonts.Add(text,original);}text.fontSize=Mathf.RoundToInt(Mathf.Lerp(original.Size,size,amount));text.resizeTextForBestFit=false;}
            public void Apply(CustomScreenView owner,float amount)
            {
                // 手札の再生成で破棄されたUnity参照を保持し続けない。
                foreach(var key in fonts.Keys)if(key==null)deadFonts.Add(key);
                foreach(var key in deadFonts)fonts.Remove(key);deadFonts.Clear();
                foreach(var key in rects.Keys)if(key==null)deadRects.Add(key);
                foreach(var key in deadRects)rects.Remove(key);deadRects.Clear();
                if(amount==0){foreach(var pair in rects)if(pair.Key!=null){pair.Key.anchoredPosition=pair.Value.Position;pair.Key.sizeDelta=pair.Value.Size;}foreach(var pair in fonts)if(pair.Key!=null)pair.Value.Restore(pair.Key);backgroundFrame?.Apply(false);trackFrame?.Apply(false);if(owner.padGuide!=null&&owner.authoredPadGuideText!=null)owner.padGuide.text=owner.authoredPadGuideText;return;}
                var root=(RectTransform)owner.transform;
                var bg=root.Find("BgCustom") as RectTransform;
                if(bg!=null){
                    if(backgroundFrame==null&&bg.GetComponent<Image>()?.sprite!=null){var image=bg.GetComponent<Image>();backgroundFrame=new Frame(image,new Vector4(0,120,0,160),image.sprite.rect.height/bg.rect.height);}
                    Move(bg,0,amount,1640);backgroundFrame?.Apply(true);
                }
                Move(root.Find("PlayerHpText") as RectTransform,760,amount);
                var slider=root.Find("CustomGaugeContainer/CustomGaugeSlider") as RectTransform;
                if(slider!=null){var track=slider.Find("Background")?.GetComponent<Image>();if(trackFrame==null&&track?.sprite!=null)trackFrame=new Frame(track,new Vector4(32,32,32,32),track.sprite.rect.width/((RectTransform)track.transform).rect.width);Move(slider,0,amount,1390);trackFrame?.Apply(true);}
                if(owner.selectedCardImage!=null)Move(owner.selectedCardImage.rectTransform.parent as RectTransform,450,amount);
                float descriptionHeight=650;
                foreach(var button in owner.transformationButtons)if(button!=null&&button.gameObject.activeSelf){
                    var rect=(RectTransform)button.transform;var authored=State(rect);
                    descriptionHeight=Mathf.Max(120,Mathf.Min(descriptionHeight,590-(authored.LocalY+48+40)));
                    Move(rect,authored.LocalY,amount,96);Font(button.GetComponentInChildren<Text>(true),36,amount);
                }
                // 変身候補がある場合も本文と重ねず、続きは既存のスクロールで読む。
                if(owner.cardDescriptionScroll!=null)Move(owner.cardDescriptionScroll.viewport,140-descriptionHeight*.5f,amount,descriptionHeight,460,40);
                if(owner.transformationStatus!=null){Move(owner.transformationStatus.rectTransform,-50,amount,80,700,130);Font(owner.transformationStatus,32,amount);}
                Font(owner.selectedCardDescription,40,amount);
                Move(owner.handCardContainer as RectTransform,-230,amount);
                Move(owner.costDisplay?.rectTransform,-520,amount,70);Font(owner.costDisplay,40,amount);
                var indicator=root.Find("SelectionIndicator") as RectTransform;Move(indicator,-600,amount,84);
                if(indicator!=null)foreach(Transform slot in indicator){var rect=slot as RectTransform;if(rect!=null){var original=State(rect);rect.sizeDelta=Vector2.Lerp(original.Size,new Vector2(64,64),amount);}}
                Move(owner.confirmButton?.transform as RectTransform,-715,amount);
                Move(owner.undoCustomizationButton?.transform as RectTransform,-715,amount);
                foreach(var button in new[]{owner.confirmButton,owner.undoCustomizationButton}){
                    if(button==null)continue;
                    Font(button.GetComponentInChildren<Text>(true),button==owner.confirmButton?40:36,amount);
                }
                foreach(var hand in owner.handCardViews)if(hand!=null)foreach(var text in hand.GetComponentsInChildren<Text>(true))if(text.name=="CostText"){Move(text.rectTransform,-80,amount,70);Font(text,40,amount);}
                if(owner.padGuidePanel!=null){var rect=(RectTransform)owner.padGuidePanel.transform;Move(rect,830,amount,148-(rect.anchorMax.y-rect.anchorMin.y)*root.rect.height);Font(owner.padGuide,30,amount);if(owner.narrowPadGuideText!=null)owner.padGuide.text=owner.narrowPadGuideText;}
            }
            public void Dispose(){backgroundFrame?.Dispose();trackFrame?.Dispose();}
        }

        private ScrollRect cardDescriptionScroll;
        private string measuredCardDescription;
        private Vector2 cardDescriptionViewport,cardDescriptionContent;
        private float cardDescriptionPpu,cardDescriptionLineSpacing,cardDescriptionPosition=1;
        private int cardDescriptionFontSize;
        private bool cardDescriptionLayoutValid,refreshingCardDescription;
        private void EnsureCardDescriptionScroll()
        {
            if(selectedCardDescription==null||cardDescriptionScroll!=null)return;
            var text=selectedCardDescription.rectTransform;
            var area=new GameObject("CardDescriptionScroll",typeof(RectTransform),typeof(Image),typeof(RectMask2D),typeof(ScrollRect));
            var rect=(RectTransform)area.transform;rect.SetParent(text.parent,false);rect.SetSiblingIndex(text.GetSiblingIndex());
            rect.anchorMin=text.anchorMin;rect.anchorMax=text.anchorMax;rect.pivot=text.pivot;rect.anchoredPosition=text.anchoredPosition;rect.sizeDelta=text.sizeDelta;rect.localScale=text.localScale;
            area.GetComponent<Image>().color=Color.clear;
            text.SetParent(rect,false);text.anchorMin=new Vector2(0,1);text.anchorMax=Vector2.one;text.pivot=new Vector2(.5f,1);text.anchoredPosition=new Vector2(-6,0);text.sizeDelta=new Vector2(-24,0);
            selectedCardDescription.resizeTextForBestFit=false;selectedCardDescription.supportRichText=false;selectedCardDescription.raycastTarget=false;
            selectedCardDescription.horizontalOverflow=HorizontalWrapMode.Wrap;selectedCardDescription.verticalOverflow=VerticalWrapMode.Overflow;
            cardDescriptionScroll=area.GetComponent<ScrollRect>();cardDescriptionScroll.viewport=rect;cardDescriptionScroll.content=text;cardDescriptionScroll.horizontal=false;cardDescriptionScroll.scrollSensitivity=32;cardDescriptionScroll.movementType=ScrollRect.MovementType.Clamped;
            var track=new GameObject("CardDescriptionScrollbar",typeof(RectTransform),typeof(Image),typeof(Scrollbar));track.transform.SetParent(rect,false);var tr=(RectTransform)track.transform;tr.anchorMin=new Vector2(1,0);tr.anchorMax=Vector2.one;tr.pivot=new Vector2(1,.5f);tr.anchoredPosition=Vector2.zero;tr.sizeDelta=new Vector2(10,0);track.GetComponent<Image>().color=new Color(.5f,.8f,.9f,.15f);
            var handle=new GameObject("Handle",typeof(RectTransform),typeof(Image));handle.transform.SetParent(track.transform,false);var hr=(RectTransform)handle.transform;hr.anchorMin=Vector2.zero;hr.anchorMax=Vector2.one;hr.offsetMin=hr.offsetMax=Vector2.zero;handle.GetComponent<Image>().color=new Color(.75f,.93f,.99f,.8f);
            var bar=track.GetComponent<Scrollbar>();bar.handleRect=hr;bar.targetGraphic=handle.GetComponent<Image>();bar.direction=Scrollbar.Direction.BottomToTop;bar.navigation=new Navigation{mode=Navigation.Mode.None};cardDescriptionScroll.verticalScrollbar=bar;cardDescriptionScroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
        }
        private static void FitDetailContent(Text text,ScrollRect scroll)
        {
            // Canvas倍率の変更で同じ幅でも文字生成の丸めが変わる。毎描画で全行と余白を確保する。
            text.verticalOverflow=VerticalWrapMode.Overflow;
            float height=Mathf.Max(scroll.viewport.rect.height,Mathf.Ceil(text.preferredHeight)+text.fontSize*2);
            if(!Mathf.Approximately(height,text.rectTransform.rect.height))text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
        }
        private void RefreshCardDescription()
        {
            if(refreshingCardDescription||cardDescriptionScroll==null||selectedCardDescription==null)return;
            refreshingCardDescription=true;
            try {
                var text=selectedCardDescription;var scroll=cardDescriptionScroll;
                bool contentChanged=measuredCardDescription!=text.text;
                bool sameGeometry=cardDescriptionLayoutValid&&scroll.viewport.rect.size==cardDescriptionViewport&&text.rectTransform.rect.size==cardDescriptionContent&&Mathf.Approximately(text.pixelsPerUnit,cardDescriptionPpu)&&text.fontSize==cardDescriptionFontSize&&Mathf.Approximately(text.lineSpacing,cardDescriptionLineSpacing);
                if(contentChanged){cardDescriptionPosition=1;scroll.StopMovement();}
                // 全文fit中のgetterは読取位置を表さない。再overflowまで最後の操作位置を保持する。
                else if(sameGeometry&&cardDescriptionContent.y>cardDescriptionViewport.y+.1f)cardDescriptionPosition=Mathf.Clamp01(scroll.verticalNormalizedPosition);
                float previousHeight=text.rectTransform.rect.height;
                FitDetailContent(text,scroll);
                bool changed=contentChanged||!sameGeometry||!Mathf.Approximately(previousHeight,text.rectTransform.rect.height);
                // normalized setterはCanvas更新へ同期再入するため、今回の寸法を先に確定する。
                measuredCardDescription=text.text;cardDescriptionViewport=scroll.viewport.rect.size;cardDescriptionContent=text.rectTransform.rect.size;cardDescriptionPpu=text.pixelsPerUnit;cardDescriptionFontSize=text.fontSize;cardDescriptionLineSpacing=text.lineSpacing;cardDescriptionLayoutValid=true;
                if(changed)scroll.verticalNormalizedPosition=cardDescriptionPosition;
            } finally {refreshingCardDescription=false;}
        }
        private void RefreshKana(){
            ApplyNarrowLayout(narrowLayoutAmount);
            UpdateProcessingControls();ProcessingLayout(narrowLayoutAmount);RefreshProcessingHint();
            foreach(var label in GetComponentsInChildren<Text>(true))if(detailsPanel==null||!label.transform.IsChildOf(detailsPanel.transform))label.text=CustomDisplay.Katakana(label.text);
            RefreshCardDescription();
            if(detailsDialog!=null)detailsDialog.ConfigureLayout(narrowLayoutAmount,!isScreenVisible);
        }
        private void OnDisable(){InputSystem.onBeforeUpdate-=RefreshCustomTapCapture;StopCustomTapMonitor();StopHandPresentation();Canvas.preWillRenderCanvases-=RefreshKana;ResetCustomPad();Olca.Unity.BattleVisualClock.SetPaused(this,false);}
        private bool HandleCustomGamepad()
        {
            if(gamepadInput==null)return false;var commands=gamepadInput.Read();
            if(customScreen!=null&&customScreen.IsOpen&&!customScreen.IsConfirming)EnsurePadGuide();else {if(padGuidePanel!=null)padGuidePanel.SetActive(false);if(primaryGuide!=null)primaryGuide.gameObject.SetActive(false);}
            foreach(var input in commands){lastPadFrame=Time.frameCount;var owner=customScreen;int view=padViewVersion;System.Action execute=()=>{
                if(this==null||gamepadInput==null||input.Epoch!=gamepadInput.Epoch||view!=padViewVersion||!ReferenceEquals(owner,customScreen)||!owner.IsOpen||owner.IsConfirming||handAnimating||Olca.Unity.GameplayPause.InputBlocked)return;
                ApplyCustomPad(input.Command);
            };if(queueConfirmation==null)execute();else queueConfirmation(input.Timestamp,execute);}
            return commands.Length>0;
        }
        private void ApplyCustomPad(Olca.Unity.CustomPadCommand command)
        {
            bool mode=customizeModeView!=null&&customizeModeView.IsActive;
            if(detailsDialogs!=null&&(detailsPanel==null||!detailsPanel.activeSelf)&&DetailsInputBlocked)return;
            if(command==Olca.Unity.CustomPadCommand.PageUp){ToggleCustomPresentation();return;}
            if(command==Olca.Unity.CustomPadCommand.PageDown){OpenCombatantDetails(0);return;}
            if(!isScreenVisible&&(detailsPanel==null||!detailsPanel.activeSelf)){
                if(command==Olca.Unity.CustomPadCommand.Cancel)ToggleCustomPresentation();
                else if(command==Olca.Unity.CustomPadCommand.Details||command==Olca.Unity.CustomPadCommand.Left||command==Olca.Unity.CustomPadCommand.Right)OpenCombatantDetails(1);
                return;
            }
            if(DetailsOpen){detailsDialog.HandlePad(command);return;}
            if(command==Olca.Unity.CustomPadCommand.Details){ShowPadDetails();return;}
            if(command==Olca.Unity.CustomPadCommand.Transform){if(!mode&&transformations?.AvailableDefinitions.Count>0){padTransformationIndex=padTransformationIndex<0?0:-1;RefreshTransformationButtons();}return;}
            if(command==Olca.Unity.CustomPadCommand.Cancel){if(mode)OnCustomizeModeCancelled();else if(padTransformationIndex>=0){customScreen?.Commands.Execute(new CustomScreenCommand(CustomCommandKind.CancelTransformation));RefreshTransformationButtons();}else CancelSelection();return;}
            if(command==Olca.Unity.CustomPadCommand.Customize){if(mode)OnCustomizeModeCancelled();else{padTransformationIndex=-1;EnterCustomizeMode();}return;}
            if(command==Olca.Unity.CustomPadCommand.Undo){if(mode)OnCustomizeModeCancelled();OnUndoClicked();return;}
            if(command==Olca.Unity.CustomPadCommand.Confirm){if(mode){if(PreviewFromCommand(customizeSelectedCards).CanExecute)OnCustomizeExecuteRequested();}else if(customScreen.CanConfirm())customScreen.Commands.Execute(new CustomScreenCommand(CustomCommandKind.Confirm));return;}
            if(padTransformationIndex>=0&&transformations?.AvailableDefinitions.Count>0){
                int count=transformations.AvailableDefinitions.Count;
                if(command==Olca.Unity.CustomPadCommand.Left||command==Olca.Unity.CustomPadCommand.Up)padTransformationIndex=(padTransformationIndex+count-1)%count;
                else if(command==Olca.Unity.CustomPadCommand.Right||command==Olca.Unity.CustomPadCommand.Down)padTransformationIndex=(padTransformationIndex+1)%count;
                else if(command==Olca.Unity.CustomPadCommand.Decide){var id=transformations.AvailableDefinitions[padTransformationIndex].Id;if(!transformations.IsUsed(id))customScreen.Commands.Execute(new CustomScreenCommand(CustomCommandKind.PreviewTransformation, id));}
                RefreshTransformationButtons();return;
            }
            if(command==Olca.Unity.CustomPadCommand.Left)cursor.MoveLeft();else if(command==Olca.Unity.CustomPadCommand.Right)cursor.MoveRight();else if(command==Olca.Unity.CustomPadCommand.Up)cursor.MoveUp();else if(command==Olca.Unity.CustomPadCommand.Down)cursor.MoveDown();
            else if(command==Olca.Unity.CustomPadCommand.Decide){if(mode){int index=cursor.CurrentIndex;if(index>=0&&index<inputHand.Count)OnCardClicked(inputHand[index]);}else OnDecidePressed(true);}
        }
        private void EnsurePadGuide()
        {
            if(padGuide==null){
                padGuidePanel=new GameObject("CustomPadGuidePanel",typeof(RectTransform),typeof(Image));padGuidePanel.transform.SetParent(transform,false);var area=(RectTransform)padGuidePanel.transform;area.anchorMin=new Vector2(.02f,.94f);area.anchorMax=new Vector2(.98f,.995f);area.offsetMin=area.offsetMax=Vector2.zero;var face=padGuidePanel.GetComponent<Image>();Olca.Presentation.Dungeon.UiLook.Face(face);face.raycastTarget=false;
                var obj=new GameObject("CustomPadGuide",typeof(RectTransform),typeof(Text));obj.transform.SetParent(padGuidePanel.transform,false);padGuide=obj.GetComponent<Text>();padGuide.font=selectedCardDescription?.font??Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");padGuide.fontSize=18;padGuide.alignment=TextAnchor.MiddleCenter;padGuide.raycastTarget=false;Olca.Presentation.Dungeon.UiLook.Label(padGuide);var r=padGuide.rectTransform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=new Vector2(8,2);r.offsetMax=new Vector2(-8,-2);
            }
            var device=Olca.Unity.InputGuideActivity.Current;
            padGuidePanel.SetActive(gamepadInput.HasGamepad&&device==Olca.Unity.InputGuideDevice.Gamepad&&!Olca.Unity.GameplayPause.InputBlocked&&!(detailsPanel!=null&&detailsPanel.activeSelf));
            bool processing=customizeModeView!=null&&customizeModeView.IsActive;
            authoredPadGuideText=FormatPadGuide(processing,false,Olca.Unity.UnityInputProvider.ActiveGamepadProfile);
            narrowPadGuideText=FormatPadGuide(processing,true,Olca.Unity.UnityInputProvider.ActiveGamepadProfile);
            padGuide.text=narrowLayoutAmount>0?narrowPadGuideText:authoredPadGuideText;
            RefreshPrimaryGuide();

        }
        private void RefreshPrimaryGuide()
        {
            if(primaryGuide==null)return;
            bool visible=customScreen!=null&&customScreen.IsOpen&&!customScreen.IsConfirming&&isScreenVisible&&
                !(customizeModeView!=null&&customizeModeView.IsActive)&&!DetailsOpen&&!Olca.Unity.GameplayPause.InputBlocked;
            primaryGuide.gameObject.SetActive(visible);
            primaryGuide.text=FormatPrimaryGuide(Olca.Unity.InputGuideActivity.Current,Olca.Unity.UnityInputProvider.ActiveGamepadProfile);
        }
        private static string FormatPrimaryGuide(Olca.Unity.InputGuideDevice device,Olca.Core.Domain.InputBindingProfile profile)
        {
            if(device==Olca.Unity.InputGuideDevice.Touch)return "カードをタップ: 選択\n最後の1枚を戻す / 確定・戦闘へ";
            string select=device==Olca.Unity.InputGuideDevice.Gamepad?CustomGuideKey(profile,"Decide"):"Space";
            string cancel=device==Olca.Unity.InputGuideDevice.Gamepad?CustomGuideKey(profile,"Cancel"):"Esc";
            string confirm=device==Olca.Unity.InputGuideDevice.Gamepad?CustomGuideKey(profile,"Confirm"):"Enter";
            return select+": 選択　"+cancel+": 最後の1枚を取消\n"+confirm+": 確定して戦闘へ"+(device==Olca.Unity.InputGuideDevice.KeyboardMouse?"　C: 加工":"");
        }
        private static string CustomGuideKey(Olca.Core.Domain.InputBindingProfile profile,string action)
        {
            string binding=null;profile?.Bindings.TryGetValue(("gamepad","custom",action),out binding);
            return Olca.Unity.UnityInputProvider.GamepadBindingLabel(binding);
        }
        private static string FormatPadGuide(bool processing,bool narrow,Olca.Core.Domain.InputBindingProfile profile)
        {
            string Key(string action)=>CustomGuideKey(profile,action);
            string select=processing?"素材選択":"選択",cancel=processing?"取消して戻る":"取消",confirm=processing?"加工実行":"決定",customize=processing?"加工を閉じる":"加工";
            string first=$"Pad {Key("Decide")}: {select} / {Key("Cancel")}: {cancel}";
            string second=$"{Key("Confirm")}: {confirm} / {Key("Customize")}: {customize}";
            string third=processing?$"{Key("Undo")}: 加工を戻す / {Key("Details")}: 詳細":$"{Key("Undo")}: 加工を戻す / {Key("Transform")}: 変身";
            string fourth=(processing?"":$"{Key("Details")}: 詳細 / ")+$"{Key("PageUp")}: ガメン / {Key("PageDown")}: ジブン";
            if(!processing)return $"{Key("Customize")}: 加工 / {Key("Undo")}: 加工を戻す / {Key("Transform")}: 変身\n{Key("Details")}: 詳細 / {Key("PageUp")}: ガメン / {Key("PageDown")}: ジブン";
            return first+(narrow?"\n":" / ")+second+"\n"+third+(narrow?"\n":" / ")+fourth;
        }
        private enum ProcessingHintKind { First, Second, Invalid, Candidate, Ready }
        private ProcessingHintKind processingHintKind;
        private string processingHintOperation;
        private void SetProcessingHint(ProcessingHintKind kind,string operation=null){processingHintKind=kind;processingHintOperation=operation;RefreshProcessingHint();}
        private void RefreshProcessingHint()
        {
            if(customizeModeView!=null&&customizeModeView.IsActive)
                customizeModeView.UpdateOperationHint(FormatProcessingHint(processingHintKind,processingHintOperation,Olca.Unity.InputGuideActivity.Current,Olca.Unity.UnityInputProvider.ActiveGamepadProfile));
        }
        private static string FormatProcessingHint(ProcessingHintKind kind,string operation,Olca.Unity.InputGuideDevice device,Olca.Core.Domain.InputBindingProfile profile)
        {
            if(kind==ProcessingHintKind.First)return "最初の素材を選んでください";
            if(kind==ProcessingHintKind.Invalid)return "素材を選びなおすか、取消してください";
            string select=device==Olca.Unity.InputGuideDevice.Gamepad?CustomGuideKey(profile,"Decide"):"Space";
            string confirm=device==Olca.Unity.InputGuideDevice.Gamepad?CustomGuideKey(profile,"Confirm"):"Enter";
            if(kind==ProcessingHintKind.Second)return device==Olca.Unity.InputGuideDevice.Touch?"2枚目をタップ":select+"で2枚目を選択";
            if(kind==ProcessingHintKind.Candidate)return device==Olca.Unity.InputGuideDevice.Touch?"2枚目をタップ → 加工を実行":select+"で選択 → "+confirm+"で実行";
            return operation+": "+(device==Olca.Unity.InputGuideDevice.Touch?"「加工を実行」をタップ":confirm+"で実行");
        }
        private readonly HashSet<CustomDetailHold> touchDetailHolds = new HashSet<CustomDetailHold>();
        private bool CanOpenTouchDetails()=>isScreenVisible&&IsCustomPadUiActive()&&!handAnimating&&!DetailsInputBlocked&&(detailsDialogs==null||detailsDialogs.ActiveCount==0);
        public void ConfigureTouchDetails(Button button, System.Action show)
        {
            if(button==null)return;
            var hold=button.GetComponent<CustomDetailHold>()??button.gameObject.AddComponent<CustomDetailHold>();
            hold.Configure(button,CanOpenTouchDetails,show,touchDetailHolds);
        }
        public void ShowTouchCardDetails(HandCardView view)
        {
            if(!CanOpenTouchDetails()||view==null)return;
            int index=inputHand.IndexOf(view.Card);
            if(index<0||!handCardViews.Contains(view))return;
            padTransformationIndex=-1;cursor.MoveToCard(index);ShowPadDetails();
        }
        private void ShowTouchTransformationDetails(int index)
        {
            if(!CanOpenTouchDetails()||transformations==null||index<0||index>=transformations.AvailableDefinitions.Count||transformations.IsUsed(transformations.AvailableDefinitions[index].Id))return;
            padTransformationIndex=index;ShowPadDetails();
        }
        private void ClosePadDetails(){if(detailsDialog!=null)detailsDialog.Abort();}
        private void ShowPadDetails()
        {
            if(!CanStartDetails())return;
            Button origin=padTransformationIndex>=0&&padTransformationIndex<transformationButtons.Count?transformationButtons[padTransformationIndex]:cursor!=null&&cursor.CurrentIndex>=0&&cursor.CurrentIndex<handCardViews.Count?handCardViews[cursor.CurrentIndex].GetComponentInChildren<Button>(true):null;
            if(detailsDialogs!=null&&!DetailsOpen&&origin!=null&&origin.isActiveAndEnabled)UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(origin.gameObject);
            if(padTransformationIndex>=0&&transformations!=null&&padTransformationIndex<transformations.AvailableDefinitions.Count){var d=transformations.AvailableDefinitions[padTransformationIndex];EnsureDetailsDialog().SetTransformation(d,GetTransformationName(d.Id));}
            else{int index=cursor?.CurrentIndex??-1;if(index<0||index>=inputHand.Count)return;EnsureDetailsDialog().SetCard(inputHand[index]);}
            OpenDetailsDialog();
        }
        private bool CanStartDetails()=>confirmButton!=null&&(detailsDialogs==null||DetailsOpen||detailsDialogs.ActiveCount==0&&!detailsDialogs.Blocks(detailsOwner));
        private CustomCardDetailsDialog EnsureDetailsDialog()
        {
            if(detailsDialog==null){detailsDialog=CustomCardDetailsDialog.Create(transform,selectedCardDescription!=null?selectedCardDescription.font:Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),confirmButton);detailsDialog.Closed+=OnDetailsClosed;}
            return detailsDialog;
        }
        private void OnDetailsClosed(){lastDetailsCloseFrame=Time.frameCount;if(detailsDialogs!=null)padViewVersion++;}
        private void OpenDetailsDialog()
        {
            if(detailsDialog==null)return;bool wasOpen=DetailsOpen;
            detailsOwner??=detailsDialogs?.CreateOwner(()=>this!=null&&isActiveAndEnabled&&customScreen!=null&&customScreen.IsOpen&&!customScreen.IsConfirming);
            var captured=customScreen;
            detailsDialog.ConfigureLayout(narrowLayoutAmount,!isScreenVisible);
            if(detailsDialog.Open(detailsDialogs,detailsOwner,()=>this!=null&&isActiveAndEnabled&&ReferenceEquals(customScreen,captured)&&captured!=null&&captured.IsOpen&&!captured.IsConfirming,()=>this!=null&&IsCustomPadUiActive())){
                if(hiddenCustomControls!=null)hiddenCustomControls.SetActive(false);if(!wasOpen&&detailsDialogs!=null)padViewVersion++;
            }
        }
        // 旧検証/APIの本文入口も、表示と操作の所有はDialogへ渡す。
        private void ShowDetailsValue(string value){if(!CanStartDetails())return;EnsureDetailsDialog().SetText(value);OpenDetailsDialog();}
        private void ReleaseDetailsPresentation(){var old=detailsDialog;detailsDialog=null;if(old==null)return;old.Release();if(Application.isPlaying)Destroy(old.gameObject);else DestroyImmediate(old.gameObject);}

        private void HandleInput()
        {
            if (Olca.Unity.GameplayPause.InputBlocked||(detailsDialogs!=null&&(detailsPanel==null||!detailsPanel.activeSelf)&&DetailsInputBlocked)) return;
            if(PolledInput.Down(Key.Tab)){ToggleCustomPresentation();return;}
            if(!isScreenVisible&&(detailsPanel==null||!detailsPanel.activeSelf)){
                if(queueConfirmation==null&&PolledInput.Down(Key.Escape)){ToggleCustomPresentation();return;}
                if(PolledInput.Down(Key.LeftArrow)||PolledInput.Down(Key.RightArrow)||PolledInput.Down(Key.Space))OpenCombatantDetails(1);
                return;
            }
            if(DetailsOpen){detailsDialog.HandleKeyboard();return;}
            if(PolledInput.Down(Key.LeftArrow)||PolledInput.Down(Key.RightArrow)||PolledInput.Down(Key.UpArrow)||PolledInput.Down(Key.DownArrow)||PolledInput.Down(Key.A)||PolledInput.Down(Key.D)||PolledInput.Down(Key.W)||PolledInput.Down(Key.S))padTransformationIndex=-1;
            // カスタマイズモード中
            if (customizeModeView != null && customizeModeView.IsActive)
            {
                // カーソル移動（方向キー/WASD）
                if (PolledInput.Down(Key.LeftArrow) || PolledInput.Down(Key.A))
                    cursor.MoveLeft();
                else if (PolledInput.Down(Key.RightArrow) || PolledInput.Down(Key.D))
                    cursor.MoveRight();
                else if (PolledInput.Down(Key.UpArrow) || PolledInput.Down(Key.W))
                    cursor.MoveUp();
                else if (PolledInput.Down(Key.DownArrow) || PolledInput.Down(Key.S))
                    cursor.MoveDown();

                // Space でカーソル位置のカードを選択/解除
                if (PolledInput.Down(Key.Space))
                {
                    int cardIndex = cursor.CurrentIndex;
                    if (!cursor.IsOnConfirmButton && cardIndex >= 0 && cardIndex < handCardViews.Count)
                        OnCardClicked(handCardViews[cardIndex].Card);
                }

                // Enter/ESCはcustomizeModeViewに委譲
                customizeModeView.HandleKeyInput();
                return;
            }

            // カーソル移動（方向キー/WASD）
            // パッドはHandleCustomGamepadから同じカーソルへ接続する。
            if (PolledInput.Down(Key.LeftArrow) || PolledInput.Down(Key.A))
            {
                cursor.MoveLeft();
            }
            else if (PolledInput.Down(Key.RightArrow) || PolledInput.Down(Key.D))
            {
                cursor.MoveRight();
            }
            else if (PolledInput.Down(Key.UpArrow) || PolledInput.Down(Key.W))
            {
                cursor.MoveUp();
            }
            else if (PolledInput.Down(Key.DownArrow) || PolledInput.Down(Key.S))
            {
                cursor.MoveDown();
            }

            // 決定（Space）
            // パッドSouthは標準Submitと分離して処理する。
            if (queueConfirmation == null && PolledInput.Down(Key.Space))
            {
                OnDecidePressed();
            }

            // ショートカット確定（Enter）
            // パッドStartも同じ確定処理へ渡す。
            if (queueConfirmation == null && (PolledInput.Down(Key.Enter) || PolledInput.Down(Key.NumpadEnter)))
            {
                if (customScreen.CanConfirm())
                {
                    OnConfirmClicked();
                }
            }

            // カスタマイズモード開始（Cキー）
            // パッドNorthも同じ加工入口へ渡す。
            if (PolledInput.Down(Key.C))
            {
                EnterCustomizeMode();
                return;
            }

            // キャンセル（ESC）
            // パッドEastも同じ取消入口へ渡す。
            if (queueConfirmation == null && PolledInput.Down(Key.Escape))
            {
                CancelSelection();
            }
        }

        /// <summary>
        /// 画面の表示/非表示を切り替え
        /// </summary>
        private void SetScreenVisibility(bool visible)
        {
            if (isScreenVisible == visible) return;

            isScreenVisible = visible;

            if(!visible){EnsureHiddenCustomControls();HideCustomGraphics();}
            else {
                foreach(var pair in hiddenCustomGraphics)if(pair.Key!=null){pair.Key.enabled=pair.Value.enabled;pair.Key.raycastTarget=pair.Value.raycast;}
                hiddenCustomGraphics.Clear();if(hiddenCustomControls!=null)hiddenCustomControls.SetActive(false);
            }
            GetComponentInParent<Olca.Presentation.Battle.BattleView>()?.SetCustomInspectionHidden(!visible);
        }

        /// <summary>
        /// 決定ボタンが押された
        /// </summary>
        private void OnDecidePressed(bool logical = false)
        {
            if(DetailsInputBlocked)return;
            if (cursor.IsOnConfirmButton)
            {
                // 確定ボタンで決定 → 選択確定
                if (customScreen.CanConfirm())
                {
                    if (logical) customScreen.Commands.Execute(new CustomScreenCommand(CustomCommandKind.Confirm)); else OnConfirmClicked();
                }
            }
            else
            {
                // カードで決定 → 選択/解除トグル
                int cardIndex = cursor.CurrentIndex;
                if (cardIndex >= 0 && cardIndex < inputHand.Count)
                {
                    OnCardClicked(inputHand[cardIndex]);
                }
            }
        }

        /// <summary>
        /// 末尾のカード1枚、選択が空なら未確定の変身を取り消す。
        /// </summary>
        private void CancelSelection()
        {
            if (customScreen == null || !customScreen.IsOpen || customScreen.IsConfirming ||
                Olca.Unity.GameplayPause.InputBlocked || DetailsInputBlocked) return;
            var selected = customScreen.SelectedCards;
            if (selected.Count == 0)
            {
                customScreen?.Commands.Execute(new CustomScreenCommand(CustomCommandKind.CancelTransformation));
                return;
            }
            if (!customScreen.Commands.Execute(new CustomScreenCommand(CustomCommandKind.Deselect, customScreen.Commands.HandleOf(selected[selected.Count - 1]))).Accepted) return;
            RefreshSelection();
        }

        /// <summary>
        /// カーソル位置が変更された
        /// </summary>
        public void OnCardPointerEntered(HandCardView view)
        {
            if (Olca.Unity.GameplayPause.InputBlocked || handAnimating) return;
            if (customScreen == null || !customScreen.IsOpen || customScreen.IsConfirming) return;
            padTransformationIndex=-1;
            int index = handCardViews.IndexOf(view);
            if (index >= 0) cursor.MoveToCard(index);
        }

        public void OnCardPointerExited(HandCardView view)
        {
            if (Olca.Unity.GameplayPause.InputBlocked || handAnimating) return;
            // 領域外への移動や解像度変更だけでは、カードのフォーカス/本絵を消さない。
            // 次カードのEnterやキー/パッドの明示操作が移動先を決める。
        }

        private void OnCursorMoved(int index)
        {
            UpdateCursorIndicator(index);
            UpdateCursorCardDisplay(index);
        }

        /// <summary>
        /// アニメーション完了後にカーソルを表示
        /// </summary>
        private void ShowCursorAfterAnimation()
        {
            handAnimating = false;
            if (customScreen == null || !customScreen.IsOpen || customScreen.IsConfirming) return;
            // 表示完了で、演出中に操作したカーソル位置を巻き戻さない。
            OnCursorMoved(cursor.CurrentIndex);
        }

        /// <summary>
        /// カーソル表示を更新
        /// </summary>
        private void UpdateCursorIndicator(int index)
        {
            if (cursorIndicator == null) return;

            cursorIndicator.SetActive(true);

            RectTransform cursorRect = cursorIndicator.GetComponent<RectTransform>();
            // 枠は手札の後ろに描く。背景より前、カードの絵と文字より後ろを維持する。
            if(handCardContainer!=null&&handCardContainer.parent!=null){
                cursorRect.SetParent(handCardContainer.parent,true);
                int sibling=handCardContainer.GetSiblingIndex();
                if(cursorRect.GetSiblingIndex()<sibling)sibling--;
                cursorRect.SetSiblingIndex(sibling);
            }
            var cursorImage=cursorIndicator.GetComponent<Image>();
            if(cursorImage!=null)cursorImage.raycastTarget=false;

            if (index == -1)
            {
                // 確定ボタンにカーソル
                if (confirmButton != null)
                {
                    RectTransform buttonRect = confirmButton.GetComponent<RectTransform>();
                    cursorRect.position = buttonRect.position;
                    cursorRect.sizeDelta = buttonRect.sizeDelta;
                }
            }
            else if (index >= 0 && index < handCardViews.Count)
            {
                // カードにカーソル
                RectTransform cardRect = handCardViews[index].GetComponent<RectTransform>();
                cursorRect.position = cardRect.position;
                cursorRect.sizeDelta = cardRect.sizeDelta;
            }
        }

        private void InitializeInputHand(IEnumerable<Card> hand)
        {
            inputHand = hand.ToList();
            cursor.Initialize(inputHand.Count);
            if (inputHand.Count == 0) cursor.MoveToConfirmButton();
        }

        // スライドアウト開始・論理終了・再表示・破棄で同じ所有タスクを終了する。
        public void StopHandPresentation()
        {
            var previous = animationCts;
            animationCts = null;
            previous?.Cancel();
            previous?.Dispose();
            handAnimating = false;
        }

        private void OnBattleScreenClosed(List<Card> cards)
        {
            ClosePadDetails();
            StopHandPresentation();
            Olca.Unity.BattleVisualClock.SetPaused(this,false);
        }

        private void OnScreenOpened(List<Card> hand)
        {
            Olca.Unity.BattleVisualClock.SetPaused(this,true);
            ResetCustomPad();
            UpdateSelectedCardDisplay();
            // 射出演出を待たず、再オープン時の空選択と確定可否へ同期する。
            UpdateCostDisplay();
            UpdateConfirmButton();
            customizeSelectedCards.Clear();
            if (customizeModeView != null) customizeModeView.Exit();
            if (customizeModeOverlay != null) customizeModeOverlay.gameObject.SetActive(false);
            if (selectedCardDescription != null) selectedCardDescription.text = "カードを選択してください";
            // 前回のアニメーションをキャンセル
            StopHandPresentation();
            animationCts = new CancellationTokenSource();

            // 既存の手札Viewをクリア
            foreach (var view in handCardViews)
            {
                Destroy(view.gameObject);
            }
            handCardViews.Clear();

            // 入力対象とカーソルは演出を待たず、開いた時点の手札順で固定する。
            InitializeInputHand(hand);
            handAnimating = true;
            // 新しい手札View生成（アニメーション付き）
            if (isActiveAndEnabled) AnimateCardsShootAsync(new List<Card>(hand), animationCts.Token).Forget();

            // カーソルは非表示（アニメーション完了後に表示）
            if (cursorIndicator != null)
            {
                cursorIndicator.SetActive(false);
            }

            // カスタマイズ選択状態のリセット
            customizeSelectedCards.Clear();

            // 画面表示状態をリセット
            SetScreenVisibility(true);
            if (screenCanvasGroup != null)
            {
                screenCanvasGroup.alpha = 1f;
            }
        }

        /// <summary>
        /// 手札カードを順次射出するアニメーション
        /// </summary>
        private async UniTask AnimateCardsShootAsync(List<Card> hand, CancellationToken ct)
        {
            for (int i = 0; i < hand.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var card = hand[i];
                var cardObj = Instantiate(handCardPrefab, handCardContainer);
                var cardView = cardObj.GetComponent<HandCardView>();
                cardView.Initialize(card, this);
                cardView.UpdateSelection(customScreen.SelectedCards.Contains(card));
                handCardViews.Add(cardView);

                // カード射出アニメーション（非同期で並行実行）
                AnimateCardShootAsync(cardView, i, ct).Forget();

                // 次のカードまで少し待つ
                await Olca.Unity.GameplayPause.Delay((int)(cardShootInterval * 1000f), cancellationToken: ct);
            }

            // すべてのカードが配置されるまで待つ
            await Olca.Unity.GameplayPause.Delay((int)(cardShootDuration * 1000f), cancellationToken: ct);

            // UI更新
            UpdateConfirmButton();
            UpdateCostDisplay();
            UpdateSelectedCardDisplay();

            // アニメーション完了後、カーソルを表示
            ShowCursorAfterAnimation();
        }

        /// <summary>
        /// カード1枚の射出アニメーション（経路補間方式）
        /// </summary>
        private async UniTask AnimateCardShootAsync(HandCardView cardView, int index, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var rectTransform = cardView.GetComponent<RectTransform>();
            Vector2 targetPos = GetCardPosition(index);

            // 初期位置（画面外左）
            float startX = -400f;
            float startY = Random.Range(-200f, 200f);
            Vector2 startPos = new Vector2(startX, startY);

            // バウンド回数をランダムに決定（2回 or 3回）
            int bounceCount = Random.Range(2, 4); // 2 or 3
            int row = index / 5;
            int col = index % 5;

            // 経路生成
            Vector2[] pathPoints;
            if (bounceCount == 2)
            {
                var (bounce1, bounce2) = CalculateRandomBouncePoints(targetPos, row, col);
                pathPoints = new Vector2[] { startPos, bounce1, bounce2, targetPos };
            }
            else // bounceCount == 3
            {
                var (bounce1, bounce2, bounce3) = CalculateRandomBouncePoints3(targetPos, row, col);
                pathPoints = new Vector2[] { startPos, bounce1, bounce2, bounce3, targetPos };
            }

            // 回転の初期設定
            float startRotation = Random.Range(-180f, 180f);
            float totalRotations = Random.Range(2f, 4f); // 2〜4回転

            float elapsed = 0f;

            while (elapsed < cardShootDuration)
            {
                elapsed += Olca.Unity.GameplayPause.DeltaTime;
                float t = elapsed / cardShootDuration;

                // 経路上の位置を計算（Catmull-Rom補間）
                Vector2 currentPos = GetPointOnPath(pathPoints, t);

                // 回転計算（線形）
                float currentRotation = startRotation + (360f * totalRotations * t);

                // 位置と回転を適用
                rectTransform.anchoredPosition = currentPos;
                rectTransform.rotation = Quaternion.Euler(0f, 0f, currentRotation);

                await Olca.Unity.GameplayPause.NextFrame(ct);
            }

            // 最終位置と回転を保証
            rectTransform.anchoredPosition = targetPos;
            rectTransform.rotation = Quaternion.identity;
        }

        /// <summary>
        /// 経路上の位置を取得（距離ベースの線形補間）
        /// </summary>
        private Vector2 GetPointOnPath(Vector2[] points, float t)
        {
            // 各セグメントの距離を計算
            float[] segmentLengths = new float[points.Length - 1];
            float totalLength = 0f;

            for (int i = 0; i < points.Length - 1; i++)
            {
                float length = Vector2.Distance(points[i], points[i + 1]);
                segmentLengths[i] = length;
                totalLength += length;
            }

            // t に基づいて目標距離を計算
            float targetDistance = t * totalLength;
            float accumulatedDistance = 0f;

            // 目標距離が含まれるセグメントを探す
            for (int i = 0; i < segmentLengths.Length; i++)
            {
                if (accumulatedDistance + segmentLengths[i] >= targetDistance)
                {
                    // このセグメント内にある
                    float segmentT = (targetDistance - accumulatedDistance) / segmentLengths[i];
                    return Vector2.Lerp(points[i], points[i + 1], segmentT);
                }
                accumulatedDistance += segmentLengths[i];
            }

            // 最終点を返す（念のため）
            return points[points.Length - 1];
        }

        /// <summary>
        /// ランダムなバウンド位置を計算（2回バウンド）
        /// </summary>
        private (Vector2 bounce1, Vector2 bounce2) CalculateRandomBouncePoints(Vector2 targetPos, int row, int col)
        {
            Rect containerRect = GetContainerRect();

            // 矩形範囲のマージン（壁ギリギリを避ける）
            float marginX = 50f;
            float marginY = 50f;
            float minX = containerRect.xMin + marginX;
            float maxX = containerRect.xMax - marginX;
            float minY = containerRect.yMin + marginY;
            float maxY = containerRect.yMax - marginY;

            // 6パターンの壁組み合わせからランダム選択
            int pattern = Random.Range(0, 6);
            Vector2 bounce1, bounce2;

            switch (pattern)
            {
                case 0: // 右の壁 → 上の壁
                    bounce1 = new Vector2(maxX, Random.Range(minY, maxY));
                    bounce2 = new Vector2(Random.Range(minX, maxX), maxY);
                    break;

                case 1: // 右の壁 → 下の壁
                    bounce1 = new Vector2(maxX, Random.Range(minY, maxY));
                    bounce2 = new Vector2(Random.Range(minX, maxX), minY);
                    break;

                case 2: // 上の壁 → 右の壁
                    bounce1 = new Vector2(Random.Range(minX, maxX), maxY);
                    bounce2 = new Vector2(maxX, Random.Range(minY, maxY));
                    break;

                case 3: // 上の壁 → 下の壁
                    bounce1 = new Vector2(Random.Range(minX, maxX), maxY);
                    bounce2 = new Vector2(Random.Range(minX, maxX), minY);
                    break;

                case 4: // 下の壁 → 右の壁
                    bounce1 = new Vector2(Random.Range(minX, maxX), minY);
                    bounce2 = new Vector2(maxX, Random.Range(minY, maxY));
                    break;

                default: // 下の壁 → 上の壁
                    bounce1 = new Vector2(Random.Range(minX, maxX), minY);
                    bounce2 = new Vector2(Random.Range(minX, maxX), maxY);
                    break;
            }

            return (bounce1, bounce2);
        }

        /// <summary>
        /// ランダムなバウンド位置を計算（3回バウンド）
        /// 一度バウンドした壁には二度と当たらない
        /// </summary>
        private (Vector2 bounce1, Vector2 bounce2, Vector2 bounce3) CalculateRandomBouncePoints3(Vector2 targetPos, int row, int col)
        {
            Rect containerRect = GetContainerRect();

            // 矩形範囲のマージン（壁ギリギリを避ける）
            float marginX = 50f;
            float marginY = 50f;
            float minX = containerRect.xMin + marginX;
            float maxX = containerRect.xMax - marginX;
            float minY = containerRect.yMin + marginY;
            float maxY = containerRect.yMax - marginY;

            // 3つの壁 (0=右, 1=上, 2=下) をランダムにシャッフル
            List<int> walls = new List<int> { 0, 1, 2 };

            // Fisher-Yatesシャッフル
            for (int i = walls.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                int temp = walls[i];
                walls[i] = walls[j];
                walls[j] = temp;
            }

            // シャッフルされた順番で3つの壁にバウンド
            Vector2 bounce1 = GetWallPosition(walls[0], minX, maxX, minY, maxY);
            Vector2 bounce2 = GetWallPosition(walls[1], minX, maxX, minY, maxY);
            Vector2 bounce3 = GetWallPosition(walls[2], minX, maxX, minY, maxY);

            return (bounce1, bounce2, bounce3);
        }

        /// <summary>
        /// 指定された壁上のランダムな位置を取得
        /// </summary>
        private Vector2 GetWallPosition(int wall, float minX, float maxX, float minY, float maxY)
        {
            switch (wall)
            {
                case 0: // 右の壁
                    return new Vector2(maxX, Random.Range(minY, maxY));
                case 1: // 上の壁
                    return new Vector2(Random.Range(minX, maxX), maxY);
                default: // 下の壁
                    return new Vector2(Random.Range(minX, maxX), minY);
            }
        }

        /// <summary>
        /// コンテナの矩形範囲を取得
        /// </summary>
        private Rect GetContainerRect()
        {
            if (rightWall != null && topWall != null && bottomWall != null)
            {
                return new Rect(
                    0f,
                    bottomWall.anchoredPosition.y,
                    rightWall.anchoredPosition.x,
                    topWall.anchoredPosition.y - bottomWall.anchoredPosition.y
                );
            }

            // フォールバック
            return new Rect(0f, -270f, 790f, 320f);
        }

        /// <summary>
        /// カード位置マーカーからRectTransform位置を取得
        /// </summary>
        private Vector2 GetCardPosition(int index) => GetAuthoredCardPosition(index) + new Vector2(0,-40f*narrowLayoutAmount*(index/5));

        private Vector2 GetAuthoredCardPosition(int index)
        {
            if (cardPositionMarkers == null || index < 0 || index >= cardPositionMarkers.Length)
            {
                if (index >= 0 && cardPositionMarkers != null && cardPositionMarkers.Length >= 6) {
                    var first = ((RectTransform)cardPositionMarkers[0]).anchoredPosition;
                    var column = ((RectTransform)cardPositionMarkers[1]).anchoredPosition - first;
                    var rowStep = ((RectTransform)cardPositionMarkers[5]).anchoredPosition - first;
                    return first + column * (index % 5) + rowStep * (index / 5);
                }
                // フォールバック: マーカーが設定されていない場合は手動計算
                Debug.LogWarning($"CardPositionMarker[{index}] が設定されていません。デフォルト位置を使用します。");
                int row = index / 5;
                int col = index % 5;
                return new Vector2(col * 160f, -row * 160f); // 150px + 10px間隔
            }

            var markerRect = cardPositionMarkers[index] as RectTransform;
            return markerRect.anchoredPosition;
        }

        public void OnCardClicked(Card card)
        {
            if (!isScreenVisible || Olca.Unity.GameplayPause.InputBlocked || DetailsInputBlocked) return;
            padTransformationIndex=-1;
            // カスタマイズモード中はカスタマイズ選択へ転送
            if (customizeModeView != null && customizeModeView.IsActive)
            {
                OnCardClickedInCustomizeMode(card);
                return;
            }

            // ポインターが静止したままキー操作から戻っても、クリックした個体へ操作位置を揃える。
            // 選択で詰め直されるCurrentHandではなく、画面を開いた時の固定順を使う。
            int clickedIndex = inputHand.IndexOf(card);
            if (cursor != null && clickedIndex >= 0 && cursor.CurrentIndex != clickedIndex)
                cursor.MoveToCard(clickedIndex);

            // 通常モード: カード選択トグル
            if (customScreen.SelectedCards.Any(c => c == card))
            {
                customScreen.Commands.Execute(new CustomScreenCommand(CustomCommandKind.Deselect, customScreen.Commands.HandleOf(card)));
            }
            else
            {
                customScreen.Commands.Execute(new CustomScreenCommand(CustomCommandKind.Select, customScreen.Commands.HandleOf(card)));
            }

            // View更新（選択状態のハイライト）
            foreach (var view in handCardViews)
            {
                view.UpdateSelection(customScreen.SelectedCards.Any(c => c == view.Card));
            }

            // 確定ボタンの有効/無効を更新
            UpdateConfirmButton();

            // コスト表示を更新
            UpdateCostDisplay();

            // 選択カード表示エリアを更新
            UpdateSelectedCardDisplay();
        }

        /// <summary>
        /// カスタマイズモードに入る
        /// </summary>
        private void EnterCustomizeMode()
        {
            if(DetailsInputBlocked)return;
            padTransformationIndex=-1;
            if (customizeModeView == null) return;
            customizeSelectedCards.Clear();
            customizeModeView.ConfigurePresentation(selectedCardDescription?.font);
            customizeModeView.Enter();
            UpdateProcessingControls();UpdateUndoButton();
            if (customizeModeOverlay != null)
                customizeModeOverlay.gameObject.SetActive(true);
            UpdateCursorCardDisplay(cursor?.CurrentIndex ?? -1);
        }

        /// <summary>
        /// カスタマイズモード中のカード選択処理。
        /// カードをトグルし、組み合わせから操作種別を自動判定してUIを更新する。
        /// 1枚選択済みの場合は互換性のないカードの選択をブロックする。
        /// </summary>
        private void OnCardClickedInCustomizeMode(Card card)
        {
            if (customizeSelectedCards.Contains(card))
            {
                // 選択解除は常に許可
                customizeSelectedCards.Remove(card);
                customizeModeView.ClearError();
            }
            else
            {
                // 使用予定カードは、通常選択を解除して手札へ戻すまで加工素材にできない。
                if (!customScreen.CurrentHand.Contains(card))
                {
                    customizeModeView.ShowError("使用予定の選択を解除してから素材にしてください");
                    return;
                }

                // 1枚以上選択済みの場合は互換性チェック
                if (customizeSelectedCards.Count > 0 &&
                    !customScreen.IsCompatibleWithCurrentSelection(customizeSelectedCards, card))
                {
                    var invalid = PreviewFromCommand(customizeSelectedCards.Concat(new[] { card }).ToArray());
                    customizeModeView.ShowError(invalid.Reason ?? "このカードは現在の選択と組み合わせできません");
                    UpdateCursorCardDisplay(handCardViews.FindIndex(v => v.Card == card));
                    return;
                }
                customizeSelectedCards.Add(card);
                customizeModeView.ClearError();
            }

            // 操作種別を判定してUIに反映
            var opType = DetectCustomizeOperation();
            bool canExecute = PreviewFromCommand(customizeSelectedCards).CanExecute;
            customizeModeView.UpdateExecuteButton(canExecute);

            RefreshCustomizeHighlights(opType);
            UpdateCursorCardDisplay(cursor?.CurrentIndex ?? -1);
        }

        /// <summary>
        /// 選択中のカードから操作種別を自動判定する
        /// </summary>
        private CustomizationOperation DetectCustomizeOperation()
            => PreviewFromCommand(customizeSelectedCards).Operation;

        /// <summary>
        /// 実行ボタン押下: 自動判定した操作種別でカスタマイズを実行する
        /// </summary>
        private CustomizationPreview PreviewFromCommand(IReadOnlyList<Card> materials)
        {
            if (materials == null || materials.Count != 2) return CustomizationPreview.Invalid("素材を2枚選んでください");
            var response = customScreen.Commands.Execute(new CustomScreenCommand(CustomCommandKind.PreviewCustomization,
                materials.Select(customScreen.Commands.HandleOf).ToArray()));
            return response.Preview ?? CustomizationPreview.Invalid(response.Reason);
        }

        private void OnCustomizeExecuteRequested()
        {
            if (Olca.Unity.GameplayPause.InputBlocked || DetailsInputBlocked) return;
            lastModeInputFrame=Time.frameCount;
            var response = customScreen.Commands.Execute(new CustomScreenCommand(CustomCommandKind.ExecuteCustomization, customizeSelectedCards.Select(customScreen.Commands.HandleOf).ToArray()));
            var result = response.Preview ?? CustomizationPreview.Invalid(response.Reason);
            if (!result.CanExecute)
            {
                UpdateCursorCardDisplay(cursor?.CurrentIndex ?? -1);
                customizeModeView.ShowError(result.Reason);
            }
        }

        /// <summary>
        /// カスタマイズ操作成功時（超越・調律・融合いずれか）
        /// </summary>
        private void OnCustomizeOperationCompleted(Card resultCard)
        {
            ResetCustomPad();
            customizeSelectedCards.Clear();
            if (customizeModeView != null) customizeModeView.Exit();
            if (customizeModeOverlay != null)
                customizeModeOverlay.gameObject.SetActive(false);
            RefreshHandCardViews();
            UpdateUndoButton();
        }

        /// <summary>
        /// カスタマイズ選択失敗時（CustomScreenSystem.OnSelectionFailed）
        /// </summary>
        private void OnCustomizeSelectionFailed(string message)
        {
            if (customizeModeView != null && customizeModeView.IsActive)
                customizeModeView.ShowError(message);
        }

        /// <summary>
        /// カスタマイズモードキャンセル
        /// </summary>
        private void OnCustomizeModeCancelled()
        {
            if(DetailsInputBlocked)return;
            customScreen?.Commands.Execute(new CustomScreenCommand(CustomCommandKind.CancelCustomization));
            lastModeInputFrame=Time.frameCount;
            customizeSelectedCards.Clear();
            customizeModeView.Exit();
            if (customizeModeOverlay != null)
                customizeModeOverlay.gameObject.SetActive(false);
            RefreshAllHighlights();
            UpdateUndoButton();
            UpdateCursorCardDisplay(cursor?.CurrentIndex ?? -1);
        }

        /// <summary>
        /// 手札Viewを即時再描画する（カスタマイズ操作後に手札が変化した際に使用）
        /// </summary>
        private void RefreshHandCardViews()
        {
            StopHandPresentation();
            foreach (var view in handCardViews)
                Destroy(view.gameObject);
            handCardViews.Clear();

            var hand = customScreen.CurrentHand.Concat(customScreen.SelectedCards).ToList();
            InitializeInputHand(hand); handAnimating = false;
            for (int i = 0; i < hand.Count; i++)
            {
                var card = hand[i];
                var cardObj = Instantiate(handCardPrefab, handCardContainer);
                var cardView = cardObj.GetComponent<HandCardView>();
                cardView.Initialize(card, this);
                cardView.UpdateSelection(customScreen.SelectedCards.Contains(card));
                handCardViews.Add(cardView);

                var rectTransform = cardView.GetComponent<RectTransform>();
                rectTransform.anchoredPosition = GetCardPosition(i);
                rectTransform.rotation = Quaternion.identity;
            }

            RefreshAllHighlights();
            UpdateConfirmButton();
            UpdateCostDisplay();
        }

        /// <summary>
        /// 操作種別に応じたカードハイライトを全View に適用する。
        /// 1枚以上選択済みの場合、互換性のないカードは暗転表示する。
        /// </summary>
        private void RefreshCustomizeHighlights(CustomizationOperation opType)
        {
            bool hasSelection = customizeSelectedCards.Count > 0;

            foreach (var view in handCardViews)
            {
                var card = view.Card;
                bool isSelected = customizeSelectedCards.Contains(card);

                CardHighlightType highlightType;
                if (isSelected)
                {
                    switch (opType)
                    {
                        case CustomizationOperation.Exceed:
                            highlightType = CardHighlightType.ExceedMaterial;
                            break;
                        case CustomizationOperation.Tuning:
                            highlightType = customScreen.IsTuningMaterial(card)
                                ? CardHighlightType.TuningMaterial
                                : CardHighlightType.TuningTarget;
                            break;
                        default: // Fusion または None（選択中だが未確定）
                            highlightType = CardHighlightType.FusionMaterial;
                            break;
                    }
                }
                else if (hasSelection && !customScreen.IsCompatibleWithCurrentSelection(customizeSelectedCards, card))
                {
                    // 現在の選択と組み合わせ不可 → 暗転
                    highlightType = CardHighlightType.Incompatible;
                }
                else
                {
                    highlightType = CardHighlightType.None;
                }

                view.UpdateHighlight(highlightType);
            }
        }

        /// <summary>
        /// 通常モードのハイライト（デッキ選択状態）に戻す
        /// </summary>
        private void RefreshAllHighlights()
        {
            foreach (var view in handCardViews)
            {
                bool isSelected = customScreen.SelectedCards.Any(c => c == view.Card);
                view.UpdateHighlight(isSelected ? CardHighlightType.Selected : CardHighlightType.None);
            }
        }

        /// <summary>
        /// 確定ボタンの有効/無効を更新
        /// </summary>
        private void RefreshConfirmCaption()
        {
            var label=confirmButton!=null?confirmButton.GetComponentInChildren<Text>(true):null;if(label==null)return;
            label.text=CustomDisplay.Katakana("確定・戦闘へ");label.horizontalOverflow=HorizontalWrapMode.Wrap;label.verticalOverflow=VerticalWrapMode.Truncate;
            label.resizeTextForBestFit=true;label.resizeTextMinSize=Mathf.RoundToInt(Mathf.Lerp(18,24,narrowLayoutAmount));label.resizeTextMaxSize=label.fontSize;
        }
        private void UpdateConfirmButton()
        {
            if (confirmButton != null)
            {
                confirmButton.interactable = customScreen.CanConfirm();
                RefreshConfirmCaption();
            }
        }

        /// <summary>
        /// コスト表示を更新
        /// </summary>
        private void UpdateCostDisplay()
        {
            if (costDisplay != null)
            {
                int totalCost = customScreen.GetTotalUsedCost();
                int costLimit = customScreen.MaxCost;
                costDisplay.text = $"コスト: {totalCost} / {costLimit}";

                // コスト超過時は赤色表示
                if (totalCost > costLimit)
                {
                    costDisplay.color = new Color(1f, 0.39f, 0.39f); // R:255, G:100, B:100
                }
                else
                {
                    costDisplay.color = Color.white;
                }
            }
        }

        /// <summary>
        /// 選択カード表示エリアを更新（旧実装 - 非推奨）
        /// 現在はUpdateCursorCardDisplay()を使用
        /// </summary>
        private void CancelLastSelectedFromArea()
        {
            if(customScreen==null||customScreen.SelectedCards.Count==0||
                (detailsPanel!=null&&detailsPanel.activeSelf)||(customizeModeView!=null&&customizeModeView.IsActive))return;
            CancelSelection();
            UpdateCursorCardDisplay(cursor!=null?cursor.CurrentIndex:-1);
        }

        private void UpdateSelectedCardDisplay()
        {
            if (customScreen == null) return;
            var indicator = transform.Find("SelectionIndicator");
            if (indicator == null) return;
            // 既存800×50の行全体を受け付ける。空きスロット/隙間も同じ末尾取消にする。
            var area=indicator.GetComponent<Image>()??indicator.gameObject.AddComponent<Image>();
            area.color=Color.clear;area.raycastTarget=true;
            var cancel=indicator.GetComponent<Button>()??indicator.gameObject.AddComponent<Button>();
            cancel.targetGraphic=area;cancel.transition=Selectable.Transition.None;cancel.navigation=new Navigation{mode=Navigation.Mode.None};
            cancel.onClick.RemoveAllListeners();var owner=customScreen;
            cancel.interactable=owner.IsOpen&&!owner.IsConfirming;
            cancel.onClick.AddListener(()=>{if(ReferenceEquals(owner,customScreen)&&owner.IsOpen&&!owner.IsConfirming)CancelLastSelectedFromArea();});
            var images=indicator.Cast<Transform>().Select(v=>v.GetComponent<Image>()).Where(v=>v!=null).OrderBy(v=>v.rectTransform.anchoredPosition.x).ToArray();
            for(int i=0;i<images.Length;i++){
                var image=images[i];var card=i<owner.SelectedCards.Count?owner.SelectedCards[i]:null;
                image.gameObject.SetActive(i<owner.MaxSelectionCount);image.sprite=card==null?null:GetCardIconForCard(card);
                image.preserveAspect=true;image.color=card==null?new Color(.23f,.38f,.46f,.5f):Color.white;image.raycastTarget=false;
                var number=image.transform.Find("QueueOrder")?.GetComponent<Text>();
                if(number==null&&selectedCardDescription!=null&&selectedCardDescription.font!=null){var obj=new GameObject("QueueOrder",typeof(RectTransform),typeof(Text));obj.transform.SetParent(image.transform,false);number=obj.GetComponent<Text>();number.font=selectedCardDescription.font;number.alignment=TextAnchor.UpperLeft;number.raycastTarget=false;var rect=number.rectTransform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;}
                if(number!=null){number.text=(i+1).ToString();number.fontSize=Mathf.RoundToInt(Mathf.Lerp(18,28,narrowLayoutAmount));number.color=card==null?new Color(.65f,.83f,.9f,.7f):new Color(1,.91f,.58f,1);}

                var oldButton=image.GetComponent<Button>();if(oldButton!=null){oldButton.onClick.RemoveAllListeners();oldButton.enabled=false;}
            }
            foreach(var view in handCardViews)if(view!=null)view.SetSelectionOrder(SelectionOrdinal(view.Card));
            RefreshHierarchyLayout();
        }

        /// <summary>
        /// カーソル位置のカード情報を表示エリアに表示
        /// </summary>
        private void UpdateCursorCardDisplay(int cursorIndex)
        {
            CardAttackPropertyIcons.Clear(selectedCardDescription);
            if (customizeModeView != null && customizeModeView.IsActive)
            {
                UpdateCustomizationPreview(cursorIndex);
                return;
            }
            HideProcessingVisuals();
            if (cursorIndex >= 0 && cursorIndex < inputHand.Count)
            {
                // 表示の生成途中でも、操作対象のカード情報を使用する。
                var cursorCard = inputHand[cursorIndex];

                if (selectedCardDescription != null)
                {
                    CardAttackPropertyIcons.Bind(selectedCardDescription,cursorCard,CustomDisplay.CardDetails(cursorCard));
                }

                // 本絵の登録だけを参照する。未登録時に専用miniやUI部品を本絵へ流用しない。
                if (selectedCardImage != null)
                {
                    selectedCardImage.color = Color.white;
                    selectedCardImage.sprite=GetCardIllustrationForCard(cursorCard);
                    selectedCardImage.color=selectedCardImage.sprite!=null?Color.white:new Color(.35f,.7f,.77f,.16f);
                    selectedCardImage.preserveAspect=true;
                }
            }
            else if (cursorIndex == -1)
            {
                // 確定ボタンにカーソルがある場合
                if (selectedCardDescription != null)
                {
                    if (customScreen.SelectedCards.Count > 0)
                    {
                        selectedCardDescription.text = "選択したカードを確定します";
                    }
                    else
                    {
                        selectedCardDescription.text = "カードを選択してください";
                    }
                }

                if (selectedCardImage != null)
                {
                    selectedCardImage.color = new Color(.35f,.7f,.77f,.16f);
                    selectedCardImage.sprite=null;
                }
            }
            else
            {
                // カードが存在しない場合
                if (selectedCardDescription != null)
                {
                    selectedCardDescription.text = "カードがありません";
                }

                if (selectedCardImage != null)
                {
                    selectedCardImage.color = new Color(.35f,.7f,.77f,.16f);
                    selectedCardImage.sprite=null;
                }
            }
        }

        private Text processingArtCaption;
        private readonly Image[] processingMaterialFrames=new Image[2],processingMaterialIcons=new Image[2];
        private readonly Text[] processingMaterialLabels=new Text[2];
        private bool processingControlsHidden,processingConfirmWasActive;
        private void UpdateProcessingControls()
        {
            bool active=customizeModeView!=null&&customizeModeView.IsActive;
            if(!active&&processingArtCaption!=null&&processingArtCaption.gameObject.activeSelf){HideProcessingVisuals();if(selectedCardImage!=null){selectedCardImage.sprite=null;selectedCardImage.color=Color.clear;}}
            if(confirmButton!=null){if(active&&!processingControlsHidden){processingConfirmWasActive=confirmButton.gameObject.activeSelf;processingControlsHidden=true;confirmButton.gameObject.SetActive(false);}else if(!active&&processingControlsHidden){processingControlsHidden=false;confirmButton.gameObject.SetActive(processingConfirmWasActive);}}
        }
        private void ProcessingLayout(float amount)
        {
            customizeModeView?.ApplyLayout(amount);
            if(processingArtCaption!=null)processingArtCaption.fontSize=Mathf.RoundToInt(Mathf.Lerp(24,34,amount));
            for(int i=0;i<2;i++)if(processingMaterialFrames[i]!=null){var r=processingMaterialFrames[i].rectTransform;r.anchorMin=r.anchorMax=new Vector2(0,.5f);r.anchoredPosition=new Vector2(-50,(i==0?1:-1)*Mathf.Lerp(60,85,amount));r.sizeDelta=Vector2.Lerp(new Vector2(72,72),new Vector2(88,88),amount);processingMaterialIcons[i].rectTransform.anchoredPosition=new Vector2(0,0);processingMaterialIcons[i].rectTransform.sizeDelta=Vector2.one*Mathf.Lerp(48,64,amount);processingMaterialLabels[i].fontSize=Mathf.RoundToInt(Mathf.Lerp(22,32,amount));processingMaterialLabels[i].rectTransform.anchoredPosition=new Vector2(0,Mathf.Lerp(56,72,amount));processingMaterialLabels[i].rectTransform.sizeDelta=Vector2.Lerp(new Vector2(72,28),new Vector2(88,40),amount);}
        }
        private void ShowProcessingVisuals(IReadOnlyList<Card> materials,int selectedCount,Card result)
        {
            if(selectedCardImage==null)return;
            if(processingArtCaption==null){var obj=new GameObject("ProcessingArtCaption",typeof(RectTransform),typeof(Text));obj.transform.SetParent(selectedCardImage.transform,false);processingArtCaption=obj.GetComponent<Text>();processingArtCaption.font=selectedCardDescription?.font;processingArtCaption.color=Color.white;processingArtCaption.alignment=TextAnchor.MiddleCenter;processingArtCaption.raycastTarget=false;var rect=processingArtCaption.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,0);rect.anchoredPosition=new Vector2(0,-22);rect.sizeDelta=new Vector2(340,36);}
            processingArtCaption.gameObject.SetActive(true);processingArtCaption.enabled=false;processingArtCaption.text=result==null?"ケッカプレビュー":"ケッカ・ミジッコウ";
            for(int i=0;i<2;i++){
                if(processingMaterialFrames[i]==null){var frame=new GameObject("ProcessingMaterial_"+i,typeof(RectTransform),typeof(Image));frame.transform.SetParent(selectedCardImage.transform,false);processingMaterialFrames[i]=frame.GetComponent<Image>();processingMaterialFrames[i].sprite=Resources.Load<Sprite>("OlcaUI/window");processingMaterialFrames[i].type=Image.Type.Sliced;processingMaterialFrames[i].raycastTarget=false;
                    var icon=new GameObject("MaterialIcon",typeof(RectTransform),typeof(Image));icon.transform.SetParent(frame.transform,false);processingMaterialIcons[i]=icon.GetComponent<Image>();processingMaterialIcons[i].raycastTarget=false;processingMaterialIcons[i].preserveAspect=true;
                    var text=new GameObject("MaterialLabel",typeof(RectTransform),typeof(Text));text.transform.SetParent(frame.transform,false);processingMaterialLabels[i]=text.GetComponent<Text>();processingMaterialLabels[i].font=selectedCardDescription?.font;processingMaterialLabels[i].color=Color.white;processingMaterialLabels[i].alignment=TextAnchor.MiddleCenter;processingMaterialLabels[i].raycastTarget=false;}
                processingMaterialFrames[i].gameObject.SetActive(true);bool present=i<materials.Count,chosen=i<selectedCount;
                processingMaterialFrames[i].color=chosen?new Color(.8f,.95f,1,1):present?new Color(.45f,.68f,.75f,.75f):new Color(.3f,.45f,.52f,.5f);
                processingMaterialIcons[i].sprite=present?GetCardIconForCard(materials[i]):null;processingMaterialIcons[i].enabled=processingMaterialIcons[i].sprite!=null;
                processingMaterialLabels[i].text=(i+1).ToString()+(present&&!chosen?"?":"");processingMaterialLabels[i].color=chosen?new Color(1,.91f,.58f,1):new Color(.72f,.9f,.96f,.8f);
            }
            selectedCardImage.sprite=result==null?null:GetCardIllustrationForCard(result);selectedCardImage.color=selectedCardImage.sprite==null?Color.clear:Color.white;selectedCardImage.preserveAspect=true;ProcessingLayout(narrowLayoutAmount);
        }
        private void HideProcessingVisuals(){if(processingArtCaption!=null)processingArtCaption.gameObject.SetActive(false);foreach(var frame in processingMaterialFrames)if(frame!=null)frame.gameObject.SetActive(false);}

        private void UpdateCustomizationPreview(int cursorIndex)
        {
            var materials = new List<Card>(customizeSelectedCards);
            if (materials.Count == 1 && cursorIndex >= 0 && cursorIndex < handCardViews.Count)
            {
                var candidate = handCardViews[cursorIndex].Card;
                if (!materials.Contains(candidate)) materials.Add(candidate);
            }
            customizeModeView.ClearError();
            ShowProcessingVisuals(materials,customizeSelectedCards.Count,null);
            string sources=string.Join("\n",materials.Select((card,i)=>$"{i+1}: {card.Name}（{(i<customizeSelectedCards.Count?"選択中":"カーソル")}）"));
            customizeModeView.UpdateExecuteButton(PreviewFromCommand(customizeSelectedCards).CanExecute);
            if (materials.Count < 2)
            {
                SetProcessingHint(materials.Count==0?ProcessingHintKind.First:ProcessingHintKind.Second);
                if (selectedCardDescription != null) selectedCardDescription.text = sources;
                return;
            }
            var preview = PreviewFromCommand(materials);
            string operation = preview.Operation == CustomizationOperation.Exceed ? "超越" :
                preview.Operation == CustomizationOperation.Tuning ? "調律" : "融合";
            if (!preview.CanExecute)
            {
                string status = preview.Status == CustomizationPreviewStatus.Undefined ? "未定義" : "実行不可";
                SetProcessingHint(ProcessingHintKind.Invalid);
                if (selectedCardDescription != null)
                    selectedCardDescription.text = $"{operation} / {status}\n{preview.Reason}\n\n"+sources;
                return;
            }
            var result = preview.ResultCard;
            ShowProcessingVisuals(materials,customizeSelectedCards.Count,result);
            SetProcessingHint(customizeSelectedCards.Count>=2?ProcessingHintKind.Ready:ProcessingHintKind.Candidate,operation);
            if (selectedCardDescription != null) {
                // 実行判断に必要な結果名と素材の扱いを、詳細性能より先に読める順へ並べる。
                string details=CustomDisplay.CardDetails(result);int lineEnd=details.IndexOf('\n');
                string title=lineEnd<0?details:details.Substring(0,lineEnd),body=lineEnd<0?"":details.Substring(lineEnd+1);
                string consequence=preview.Operation==CustomizationOperation.Tuning?"調律素材を消費 / 対象を強化":"素材2枚 → 結果1枚";
                CardAttackPropertyIcons.Bind(selectedCardDescription,result,$"{operation}（ミジッコウ）\n{title}\n{consequence}\n{body}\n\n{sources}");
            }
        }

        private void OnConfirmClicked()
        {
            if (!isScreenVisible || lastModeInputFrame==Time.frameCount || Olca.Unity.GameplayPause.InputBlocked || DetailsInputBlocked) return;
            if (queueConfirmation == null) { customScreen.Commands.Execute(new CustomScreenCommand(CustomCommandKind.Confirm)); return; }
            var requestedScreen = customScreen;int requestedView=padViewVersion;
            queueConfirmation(pointerClickTimestamp(), () => {
                if (this == null || !isScreenVisible || requestedView!=padViewVersion || lastModeInputFrame==Time.frameCount || !ReferenceEquals(customScreen, requestedScreen) || Olca.Unity.GameplayPause.InputBlocked || DetailsInputBlocked) return;
                requestedScreen.Commands.Execute(new CustomScreenCommand(CustomCommandKind.Confirm));
            });
        }

        private void OnConfirmed(List<Card> selectedCards)
        {
            StopHandPresentation();
            ResetCustomPad();
            customizeSelectedCards.Clear();
            if (customizeModeView != null) customizeModeView.Exit();
            if (customizeModeOverlay != null) customizeModeOverlay.gameObject.SetActive(false);
            if (selectedCardDescription != null) selectedCardDescription.text = "選択したカードを確定しました";
            UpdateUndoButton();
            UpdateSelectedCardDisplay();
            // 購読者（BattleController・DungeonBattleControllerなど）に通知
            OnCustomScreenConfirmed?.Invoke();
        }

        private void UnbindCustomScreen()
        {
            if(customScreen!=null){
                customScreen.OnScreenOpened-=OnScreenOpened;
                customScreen.OnScreenClosed-=OnBattleScreenClosed;
                customScreen.OnHandChanged-=OnHandChanged;
                customScreen.OnConfirmed-=OnConfirmed;
                customScreen.OnExceeded-=OnCustomizeOperationCompleted;
                customScreen.OnTuned-=OnCustomizeOperationCompleted;
                customScreen.OnFused-=OnCustomizeOperationCompleted;
                customScreen.OnCustomizationUndone-=OnCustomizationUndone;
                customScreen.OnSelectionFailed-=OnCustomizeSelectionFailed;
            }
            if(confirmButton!=null)confirmButton.onClick.RemoveListener(OnConfirmClicked);
        }

        /// <summary>ホスト終了時は遅延Destroyより先に入力・モデル購読と論理確認delegateを返却する。</summary>
        public void ReleaseSessionPresentation()
        {
            StopHandPresentation();ResetCustomPad();ReleaseDetailsPresentation();detailsOwner?.Dispose();detailsOwner=null;detailsDialogs=null;gamepadInput?.Dispose();gamepadInput=null;
            UnbindCustomScreen();customScreen=null;
            if(customizeModeView!=null){customizeModeView.OnExecuteRequested-=OnCustomizeExecuteRequested;customizeModeView.OnCancelled-=OnCustomizeModeCancelled;}
            if(cursor!=null)cursor.OnCursorMoved-=OnCursorMoved;
            UnbindTransformations();inspectionBattle=null;
            ConfigureLogicalConfirmation(null,null);
            Olca.Unity.BattleVisualClock.SetPaused(this,false);
            ReleaseOwnedArtwork();
        }

        // 未表示のままresolverとして使う場合も、OnDestroyに依存せず所有生成物を返す。
        private void ReleaseOwnedArtwork()
        {
            foreach(var illustration in registeredIllustrations.Values)if(illustration!=null){if(Application.isPlaying)Destroy(illustration);else DestroyImmediate(illustration);}
            registeredIllustrations.Clear();
            foreach(var icon in generatedMiniIcons.Values)if(icon!=null){var texture=icon.texture;if(Application.isPlaying){Destroy(icon);Destroy(texture);}else{DestroyImmediate(icon);DestroyImmediate(texture);}}
            generatedMiniIcons.Clear();
        }

        private void OnDestroy()
        {
            ReleaseSessionPresentation();
            narrowLayout?.Dispose();
            SetScreenVisibility(true);
            if (undoCustomizationButton != null) undoCustomizationButton.onClick.RemoveListener(OnUndoClicked);
        }
    }
}

namespace Olca.Presentation.CustomScreen
{
    /// <summary>既存のカード・カスタムUI用語を、指定フォントで読めるカナ表記へ変換する。</summary>
    public static class CustomDisplay
    {
        // 旧試用定義との完全一致だけを識別し、同IDの正式定義や加工品には広げない。
        private static readonly HashSet<string> fallbackDefinitionHashes = new HashSet<string>(Olca.Core.Logic.Dungeon.CardRewardSystem.FallbackDefinitions.Select(CollectionDisplay.DefinitionHash));
        private static bool IsTrialFallbackSword(Card card) => card != null && card.Description == "Fallback card" && card.TuningCount == 0 && !card.IsEffectCopy && fallbackDefinitionHashes.Contains(CollectionDisplay.DefinitionHash(card));
        public static string CardDisplayName(Card card) => IsTrialFallbackSword(card) ? $"試用ソード（{card.Id}）" : card?.Name;
        public static string CardDisplayDescription(Card card) => IsTrialFallbackSword(card) ? "剣攻撃の仮カード\n回復・防御効果なし\n威力30・無属性" : card?.Description;

        // モデルを変更せず現在のカード補正と各調律を同じ表示へ集約する。
        public static string CardDetails(Card card)
        {
            if(card==null)return "カードなし";
            string Number(float value)=>value.ToString("G",System.Globalization.CultureInfo.InvariantCulture);
            string Signed(int value)=>value.ToString("+0;-0;0",System.Globalization.CultureInfo.InvariantCulture);
            string Modifier(CardModifier value){
                var lines=new List<string>();
                if(value.ZeroCost)lines.Add("コスト0カ");
                if(value.CostAdjustment!=0)lines.Add("コスト "+Signed(value.CostAdjustment));
                if(value.BonusDamage!=0)lines.Add("イリョク "+Signed(value.BonusDamage));
                if(value.DamageMultiplier!=1f)lines.Add("イリョク バイリツ "+Number(value.DamageMultiplier));
                if(value.ElementOverride.HasValue)lines.Add("ゾクセイ ヘンコウ "+ElementName(value.ElementOverride.Value));
                foreach(var effect in value.AdditionalEffects??new List<AdditionalEffect>()){
                    if(effect==null)continue;
                    var names=new[]{"なし","スプレッド","カンツウ","タダンヒット","マヒ","ドク","コンラン","モウモク","コオリパネル","マグマパネル","クサパネル","ヒビパネル","アナパネル","ゼンタイコオリ","ゼンタイマグマ","ゼンタイクサ","ゼンタイヒビ","ゼンタイアナ","カードレンケイ","チエントウテキ"};
                    int index=(int)effect.EffectType;string name=index>=0&&index<names.Length?names[index]:"ミテイギ";
                    var triggers=new[]{"ソクジ","ヒットジ","ダメージジ","動作後・ヒットあり","動作後・ダメージあり"};int trigger=(int)effect.Trigger;
                    string line=name+" / "+(trigger>=0&&trigger<triggers.Length?triggers[trigger]:"ミテイギ");
                    if(effect.Power!=0)line+=" / イリョク "+effect.Power;
                    if(effect.Duration!=0)line+=" / "+Number(effect.Duration)+" ビョウ";
                    if(effect.EffectType==AdditionalEffectType.MultiHit)line+=" / "+(effect.HitCount>0?effect.HitCount:3)+" ヒット";
                    if(effect.EffectType==AdditionalEffectType.Poison)line+=" / "+effect.PoisonKind+(effect.PoisonIntervalFrames.HasValue?" / "+effect.PoisonIntervalFrames+" フレーム":"");
                    if(effect.EffectType==AdditionalEffectType.ChainCard)line+=" / "+(effect.ChainCardId??"ジブン")+" / "+(effect.EffectOrigin==ChainEffectOrigin.PlayerPosition?"ジブンイチ":"ヒットイチ");
                    if(effect.EffectType==AdditionalEffectType.DelayedProjectile)line+=" / チエン "+Number(effect.DelayTime)+" ビョウ / イチ "+effect.TargetOffset.X+","+effect.TargetOffset.Y+(effect.CancelOnHole?" / 穴で無効":"");
                    lines.Add(line);
                }
                return lines.Count==0?"なし":string.Join("\n",lines);
            }
            string cost;try{cost=card.GetFinalCost().ToString(System.Globalization.CultureInfo.InvariantCulture);}catch(System.OverflowException){cost="ハンイガイ";}
            float scaled=card.Power*card.Modifier.DamageMultiplier;
            bool powerValid=!float.IsNaN(scaled)&&!float.IsInfinity(scaled)&&(double)scaled>=int.MinValue&&(double)scaled<=int.MaxValue;
            long total=powerValid?(long)(int)scaled+card.Modifier.BonusDamage:0;
            string power=card.AttackPowerBasisPoints!=0?CollectionDisplay.PowerText(card):powerValid&&total>=int.MinValue&&total<=int.MaxValue?card.GetFinalPower().ToString(System.Globalization.CultureInfo.InvariantCulture):"ハンイガイ";
            var result=$"{card.Name}\nコスト: {cost} / イリョク: {power}\nゾクセイ {ElementName(card.GetFinalElement())} / {Regulation(card.Rarity)} / {card.Series} / {(card.ExceedLevel==ExceedLevel.Normal?"ツウジョウ":"チョウエツ "+(int)card.ExceedLevel)}\n\n{card.Description}\n\nカードホセイ (ゴウケイ)\n{Modifier(card.Modifier)}";
            foreach(var grant in card.TuningHistory){
                result+="\n\nチョウリツ / コスト "+Signed(grant.FixedCostAdjustment)+(grant.ZeroCost?" / コスト0カ":"");
                foreach(var effect in grant.Effects){int stage=System.Math.Min(card.TuningCount,effect.MaxStage);result+="\nダンカイ "+stage+"\n"+(effect.TryGetStage(stage,out var value)?Modifier(value):"ミテイギ");}
            }
            return Katakana(result);
        }
        public static string ElementName(ElementType value) {
            switch(value){case ElementType.None:return "ムゾクセイ";case ElementType.Fire:return "ヒ";case ElementType.Water:return "ミズ";case ElementType.Wind:return "カゼ";case ElementType.Earth:return "ツチ";case ElementType.Metal:return "キン";case ElementType.Wood:return "キ";case ElementType.Yin:return "イン";case ElementType.Yang:return "ヨウ";default:return "ミテイギ";}
        }
        public static string Resistances(ElementResistances value,TimedStatusResistances status)
            =>$"ゾクセイタイセイ (%)\nヒ {value.Get(ElementType.Fire)} / ミズ {value.Get(ElementType.Water)} / キュウカゼ {value.Get(ElementType.Wind)} / ツチ {value.Get(ElementType.Earth)}\nキン {value.Get(ElementType.Metal)} / キ {value.Get(ElementType.Wood)} / イン {value.Get(ElementType.Yin)} / ヨウ {value.Get(ElementType.Yang)}"+(status==null?"":$"\nジョウタイタイセイ (%)\nドク {status.Poison} / マヒ {status.Paralyze} / コンラン {status.Confusion} / モウモク {status.Blind}");
        private static string Statuses(IReadOnlyList<StatusEffectSnapshot> values)
        {
            if(values.Count==0)return "ジョウタイイジョウ: なし";
            return "ジョウタイイジョウ\n"+string.Join("\n",values.Select(v=>v.Type==StatusEffectType.Poison
                ?$"ドク ({v.Kind}) / ダメージ {v.Damage}"+(v.IntervalFrames.HasValue?$" / カンカク {v.IntervalFrames} フレーム":"")
                :v.Type==StatusEffectType.Paralyze?"マヒ":v.Type==StatusEffectType.Confusion?"コンラン":"モウモク"));
        }
        private static string Protection(bool guard,int barrier,int aura,bool invincible,bool floating)
        {
            var values=new List<string>();if(guard)values.Add("ガード");if(barrier>0)values.Add("バリア HP "+barrier);if(aura>0)values.Add("オーラ キジュン "+aura);
            if(invincible)values.Add("ムテキ");if(floating)values.Add("フロート");return values.Count==0?"ボウギョ・ホジョ: なし":"ボウギョ・ホジョ\n"+string.Join(" / ",values);
        }
        public static string CombatantDetails(Enemy value)
        {
            if(value==null||value.IsDead)return "敵なし";
            return Katakana($"{value.Name}\nHP {value.CurrentHp}/{value.MaxHp} / ゾクセイ {ElementName(value.Element)}\nキョウジンド "+(value.Poise.HasValue?(value.IsStaggered?0:System.Math.Max(0,value.Poise.Value-value.AccumulatedPoiseDamage))+"/"+value.Poise.Value:"ミテイギ")+
                "\n"+Resistances(value.Resistances,value.StatusResistances)+"\n\n"+Statuses(value.InspectStatuses())+"\n"+Protection(value.Guard.IsActive,value.BarrierHp,value.AuraThreshold,value.IsInvincible,value.TerrainState.IsFloating)+(value.IsConcentrating?"\nシュウチュウ: 次のカード "+value.NextCardMultiplier.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+" バイ":"")+(value.IsStaggered?"\nのけぞり":""));
        }
        public static string CombatantDetails(PlayerCharacter value)
        {
            if(value==null)return "プレイヤーなし";
            return Katakana($"ジブン\nHP {value.CurrentHp}/{value.MaxHp} / コウゲキ {value.AttackPower} / ゾクセイ {ElementName(value.ActiveElement)}\nキョウジンド {(value.IsStaggered?0:System.Math.Max(0,value.Poise-value.AccumulatedDamage))}/{value.Poise} / カスタムソクド {value.CustomSpeed}\n"+
                Resistances(value.ActiveResistances,value.ActiveStatusResistances)+"\n\n"+Statuses(value.InspectStatuses())+"\n"+Protection(value.Guard.IsActive,value.BarrierHp,value.AuraThreshold,value.IsInvincible,value.TerrainState.IsFloating)+
                (value.IsConcentrating?"\nシュウチュウ: 次のカード "+value.NextCardMultiplier.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+" バイ":"")+(value.IsStaggered?"\nのけぞり":""));
        }

        // 表示用の呼称だけを変換し、既存enum・保存・マスターの識別子は維持する。
        public static string Regulation(CardRarity value) => value == CardRarity.Normal ? "スタンダード"
            : value == CardRarity.Limited ? "リミテッド" : value == CardRarity.Ultimate ? "アルティメット" : "？？？";

        private static readonly System.Collections.Generic.Dictionary<string,string> readings=CreateReadings();
        private static System.Collections.Generic.Dictionary<string,string> CreateReadings()
        {
            var result=new System.Collections.Generic.Dictionary<string,string>();
            foreach(var entry in "強化=キョウカ|不正=フセイ|付与=フヨ|以上=イジョウ|位置=イチ|使用=シヨウ|使用予定=シヨウヨテイ|使用済=シヨウズ|別=ベツ|前方=ゼンポウ|加工=カコウ|加工切替=カコウキリカエ|取消=トリケシ|合=ア|回復=カイフク|固有攻撃=コユウコウゲキ|土=ツチ|壁=カベ|変身=ヘンシン|威力=イリョク|実行=ジッコウ|実行不可=ジッコウフカ|対象=タイショウ|専用=センヨウ|属性=ゾクセイ|弱点=ジャクテン|強化効果=キョウカコウカ|強靭度削=キョウジンドケズ|必要=ヒツヨウ|戻=モド|手札=テフダ|手札上限=テフダジョウゲン|押下=オウカ|攻撃=コウゲキ|方向=ホウコウ|既存=キソン|時間定義=ジカンテイギ|最初=サイショ|未定義=ミテイギ|本絵=ホンエ|枚目=マイメ|枚選=マイエラ|枚選択中=マイセンタクチュウ|水=ミズ|火=ヒ|炎属性攻撃=ホノオゾクセイコウゲキ|現在=ゲンザイ|用=ヨウ|確定=カクテイ|秒=ビョウ|移動=イドウ|範囲攻撃=ハンイコウゲキ|素材=ソザイ|系統=ケイトウ|組=ク|結果=ケッカ|融合=ユウゴウ|要素=ヨウソ|解除=カイジョ|設定=セッテイ|詳細=ショウサイ|調律=チョウリツ|超越=チョウエツ|通常=ツウジョウ|選=エラ|選択=センタク|選択中=センタクチュウ|配置=ハイチ|重複=チョウフク|閉=ト|防御=ボウギョ|風=カゼ|一度=イチド|上位=ジョウイ|上限=ジョウゲン|仮選択=カリセンタク|初回手札=ショカイテフダ|別々=ベツベツ|回=カイ|変身定義=ヘンシンテイギ|復元=フクゲン|性能=セイノウ|戦闘=セントウ|指定=シテイ|最大=サイダイ|最大選択枚数=サイダイセンタクマイスウ|枚=マイ|枚固定=マイコテイ|残=ノコ|画面状態=ガメンジョウタイ|確定後=カクテイゴ|融合先=ユウゴウサキ|超=コ|開始前=カイシマエ|中=チュウ|離=ハナ|再押下=サイオウカ|短押=タンオ|長押=ナガオ|再開=サイカイ|停止=テイシ|完了=カンリョウ|発動=ハツドウ|中断=チュウダン|待機=タイキ|説明=セツメイ|出撃=シュツゲキ|出発=シュッパツ|所持=ショジ|編成=ヘンセイ|新規=シンキ|攻略=コウリャク|開始=カイシ|試作=シサク|保存=ホゾン|続行=ゾッコウ|未設定=ミセッテイ|敗北=ハイボク|撤退=テッタイ|帰還=キカン|総経験値=ソウケイケンチ|経験値=ケイケンチ|永続=エイゾク|装備=ソウビ|図鑑=ズカン|交換所=コウカンジョ|交換=コウカン|成長=セイチョウ|保持=ホジ|基本=キホン|無属性=ムゾクセイ|再=サイ|失=ウシナ|前回=ゼンカイ|次回=ジカイ|前=マエ|次=ツギ|通貨=ツウカ|獲得=カクトク|未割当=ミワリアテ|左=ヒダリ|右=ミギ|上=ウエ|下=シタ|十字=ジュウジ|自動=ジドウ|前進=ゼンシン|階=カイ".Split('|')){var pair=entry.Split('=');result.Add(pair[0],pair[1]);}
            foreach(var entry in "続=ツヅ|演出=エンシュツ|音量=オンリョウ|文字表示=モジヒョウジ|標準=ヒョウジュン|短縮=タンシュク|即時=ソクジ|速=ハヤ|失敗=シッパイ|再試行=サイシコウ|消去=ショウキョ".Split('|')){var pair=entry.Split('=');result.Add(pair[0],pair[1]);}
            foreach(var entry in "保存済=ホゾンズ|反映=ハンエイ|反映済=ハンエイズ|不可=フカ|予定=ヨテイ|超過変換=チョウカヘンカン|帰還後=キカンゴ|状態=ジョウタイ|全回復=ゼンカイフク".Split('|')){var pair=entry.Split('=');result.Add(pair[0],pair[1]);}
            foreach(var entry in "持=モ|帰=カエ|同=オナ|同時=ドウジ|画面=ガメン|隠=カク|自分=ジブン|敵=テキ|状態異常=ジョウタイイジョウ|補助=ホジョ|範囲=ハンイ|外=ガイ|動作後=ドウサゴ|穴=アナ|無効=ムコウ|情報=ジョウホウ|受=ウ|取=ト|進=スス|応=オウ|解放=カイホウ|済=ズ|一=イチ|満=マン|消費=ショウヒ|報酬=ホウシュウ|習得=シュウトク|時=ジ|異常=イジョウ|消=ケ".Split('|')){var pair=entry.Split('=');result.Add(pair[0],pair[1]);}
            foreach(var entry in "購入=コウニュウ|一致=イッチ|一覧=イチラン|上書=ウワガ|不完全=フカンゼン|不足=フソク|任意=ニンイ|会話=カイワ|使=ツカ|保全=ホゼン|保存先=ホゾンサキ|保存先設定=ホゾンサキセッテイ|保存可=ホゾンカ|元=モト|先=サキ|入力=ニュウリョク|入手=ニュウシュ|入手済=ニュウシュズ|全=ゼン|全体=ゼンタイ|全文表示=ゼンブンヒョウジ|公開=コウカイ|非表示=ヒヒョウジ|公開履歴=コウカイリレキ|公開情報=コウカイジョウホウ|共通=キョウツウ|共通制限=キョウツウセイゲン|内容=ナイヨウ|再使用待=サイシヨウマ|再抽選=サイチュウセン|再生経路=サイセイケイロ|再試行計画=サイシコウケイカク|再読込=サイヨミコミ|再起動=サイキドウ|分岐=ブンキ|分類=ブンルイ|切=キ|切替=キリカエ|初期化=ショキカ|初期化完了=ショキカカンリョウ|初期配置=ショキハイチ|別定義=ベツテイギ|削除=サクジョ|割=ワ|割当=ワリアテ|効果=コウカ|効果音=コウカオン|原因=ゲンイン|取引=トリヒキ|取得=シュトク|同名=ドウメイ|名称=メイショウ|含=フク|商品=ショウヒン|固定=コテイ|固有=コユウ|場面=バメン|売切=ウリキ|変=カ|変換=ヘンカン|変更=ヘンコウ|定義=テイギ|定義未解決=テイギミカイケツ|対応外=タイオウガイ|履歴=リレキ|帰還処理=キカンショリ|当=ア|形式=ケイシキ|復帰完了=フッキカンリョウ|復旧用=フッキュウヨウ|必須=ヒッス|所持枚数=ショジマイスウ|現在枚数=ゲンザイマイスウ|押=オ|押込=オシコミ|拠点=キョテン|持込=モチコミ|持帰=モチカエ|探索=タンサク|操作=ソウサ|操作設定=ソウサセッテイ|支払=シハライ|攻略中取得=コウリャクチュウシュトク|攻略進行=コウリャクシンコウ|攻略開始後=コウリャクカイシゴ|敵一体=テキイッタイ|敵定義元=テキテイギモト|文章=ブンショウ|新=アタラ|旧攻略=キュウコウリャク|早送=ハヤオク|時間=ジカン|更新=コウシン|替=カ|未入手=ミニュウシュ|未公開=ミコウカイ|未完了=ミカンリョウ|未対応=ミタイオウ|未特定=ミトクテイ|未登録=ミトウロク|未確定=ミカクテイ|未解放=ミカイホウ|未解決=ミカイケツ|本体=ホンタイ|枚条件必須=マイジョウケンヒッス|枚選択=マイセンタク|検証=ケンショウ|検証専用=ケンショウセンヨウ|永続入手=エイゾクニュウシュ|決定=ケッテイ|消音=ショウオン|減=ヘ|減少=ゲンショウ|無制限=ムセイゲン|独立保存=ドクリツホゾン|登録=トウロク|短=ミジカ|破棄=ハキ|確認=カクニン|終了=シュウリョウ|終了済=シュウリョウズ|編集=ヘンシュウ|置換=チカン|行動=コウドウ|表示=ヒョウジ|表示情報=ヒョウジジョウホウ|表示済=ヒョウジズ|被弾無敵=ヒダンムテキ|複製=フクセイ|解放履歴=カイホウリレキ|解消=カイショウ|計=ケイ|設定保存先=セッテイホゾンサキ|試聴音=シチョウオン|読=ヨ|読込=ヨミコミ|調整=チョウセイ|起動後=キドウゴ|込=コ|退出=タイシュツ|退出保存=タイシュツホゾン|退出時=タイシュツジ|途中状態=トチュウジョウタイ|通算=ツウサン|進行=シンコウ|進行保存先=シンコウホゾンサキ|進行文書=シンコウブンショ|達=タッ|適用=テキヨウ|遷移完了=センイカンリョウ|選択待=センタクマ|長=ナガ|開発=カイハツ|階層列=カイソウレツ|非装備=ヒソウビ|鳴=ナ".Split('|')){var pair=entry.Split('=');result.Add(pair[0],pair[1]);}
            result.Add("費用","ヒヨウ");
            return result;
        }
        public static string Katakana(string text)
        {
            if(string.IsNullOrEmpty(text))return text;
            // Replaceと同じ文字集合だけを判定する。対象なしは元の参照をそのまま返す。
            for(int i=0;i<text.Length;i++){
                char character=text[i];
                if((character>='\u4e00'&&character<='\u9fff')||character=='\u3005')return KatakanaWithKanji(text);
            }
            return text;
        }
        private static string KatakanaWithKanji(string text)
        {
            // 漢字の連続部分だけを読みへ置換し、元のひらがな/カタカナ/英数字/記号を維持する。
            text=System.Text.RegularExpressions.Regex.Replace(text,@"[一-鿿々]+",m=>{
                var result=new System.Text.StringBuilder();
                for(int i=0;i<m.Value.Length;){bool found=false;
                    for(int length=m.Value.Length-i;length>0;length--){
                        if(!readings.TryGetValue(m.Value.Substring(i,length),out var kana))continue;
                        if(m.Value.Substring(i,length)=="一"&&m.Index+i+length<text.Length&&text[m.Index+i+length]=='つ')kana="ヒト";
                        if(m.Value.Substring(i,length)=="支払"&&m.Index+i+length<text.Length&&text[m.Index+i+length]=='い')kana="シハラ";
                        if(m.Value.Substring(i,length)=="全"&&m.Index+i+length<text.Length&&text[m.Index+i+length]=='て')kana="スベ";
                        result.Append(kana);i+=length;found=true;break;
                    }
                    if(!found)result.Append(m.Value[i++]);
                }
                return result.ToString();
            });
            return text;
        }
    }
}

namespace Olca.Presentation.CustomScreen
{
    /// <summary>表示素材だけをIDに対応付ける。未登録の製品名称・画像を生成しない。</summary>
    [System.Serializable]
    public sealed class TransformationVisualEntry
    {
        public string Id;
        public string DisplayNameKana;
        public UnityEngine.Sprite Icon;
        public TransformationVisualEntry Copy()=>new TransformationVisualEntry{Id=Id,DisplayNameKana=DisplayNameKana,Icon=Icon};
    }
}

namespace Olca.Presentation.CustomScreen
{
    /// <summary>Custom内のカード/変身/対象詳細。表示・読取位置・閉鎖入力を所有し、選択や保存を実行しない。</summary>
    public sealed class CustomCardDetailsDialog : Olca.Presentation.Management.OwnedPopup
    {
        private enum DetailKind{Card,Transformation,Combatant}
        private DetailKind kind;private BattleSystem battle;private Card card;private int inspectionIndex=-1,contentVersion;private float narrowAmount;private bool allowCycle;
        private Text padDetailsText,detailsHeading;private ScrollRect padDetailsScroll;private string authored="";private System.Func<bool> inputAllowed;
        private Vector2 readingViewport,readingContent;private float readingPpu,readingLineSpacing,readingPosition=1;private int readingFontSize;private string readingText;private bool readingLayoutValid,refreshingPresentation;
        public int InspectionIndex=>kind==DetailKind.Combatant?inspectionIndex:-1;
        public Text Body=>padDetailsText;public ScrollRect Scroll=>padDetailsScroll;
        public event System.Action Closed;
        protected override bool AcceptsInput=>inputAllowed?.Invoke()??false;
        public static CustomCardDetailsDialog Create(Transform host,Font font,Button template)
        {
            var obj=new GameObject("CustomPadDetails",typeof(RectTransform),typeof(Image));obj.transform.SetParent(host,false);var value=obj.AddComponent<CustomCardDetailsDialog>();try{value.InitializeWidgets(font,template);obj.SetActive(false);return value;}catch{if(Application.isPlaying)Destroy(obj);else DestroyImmediate(obj);throw;}
        }
        private void InitializeWidgets(Font font,Button template)
        {

                var rect=(RectTransform)transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;var detailFace=GetComponent<Image>();detailFace.sprite=Resources.Load<Sprite>("OlcaUI/description");detailFace.type=Image.Type.Sliced;detailFace.color=Color.white;
                var heading=new GameObject("CustomDetailsHeading",typeof(RectTransform),typeof(Text));heading.transform.SetParent(transform,false);detailsHeading=heading.GetComponent<Text>();detailsHeading.font=font;detailsHeading.color=new Color(.74f,.91f,.97f);detailsHeading.alignment=TextAnchor.MiddleLeft;detailsHeading.supportRichText=false;detailsHeading.raycastTarget=false;var hr=detailsHeading.rectTransform;hr.anchorMin=new Vector2(.06f,1);hr.anchorMax=new Vector2(.94f,1);hr.pivot=new Vector2(.5f,1);hr.anchoredPosition=new Vector2(0,-32);hr.sizeDelta=new Vector2(0,72);
                var rule=new GameObject("CustomDetailsRule",typeof(RectTransform),typeof(Image));rule.transform.SetParent(transform,false);var rr=(RectTransform)rule.transform;rr.anchorMin=new Vector2(.06f,1);rr.anchorMax=new Vector2(.94f,1);rr.pivot=new Vector2(.5f,1);rr.anchoredPosition=new Vector2(0,-120);rr.sizeDelta=new Vector2(0,2);var ri=rule.GetComponent<Image>();ri.color=new Color(.55f,.85f,.94f,.3f);ri.raycastTarget=false;
                var area=new GameObject("CustomPadDetailsScroll",typeof(RectTransform),typeof(Image),typeof(RectMask2D),typeof(ScrollRect));area.transform.SetParent(transform,false);var ar=(RectTransform)area.transform;ar.anchorMin=new Vector2(.04f,.18f);ar.anchorMax=new Vector2(.96f,.96f);ar.offsetMin=ar.offsetMax=Vector2.zero;area.GetComponent<Image>().color=new Color(0,0,0,.02f);
                var text=new GameObject("CustomPadDetailsText",typeof(RectTransform),typeof(Text));text.transform.SetParent(area.transform,false);padDetailsText=text.GetComponent<Text>();padDetailsText.font=font;padDetailsText.fontSize=28;padDetailsText.supportRichText=false;padDetailsText.color=Color.white;padDetailsText.alignment=TextAnchor.UpperLeft;padDetailsText.rectTransform.anchorMin=new Vector2(0,1);padDetailsText.rectTransform.anchorMax=Vector2.one;padDetailsText.rectTransform.pivot=new Vector2(.5f,1);padDetailsText.rectTransform.anchoredPosition=Vector2.zero;padDetailsText.rectTransform.sizeDelta=Vector2.zero;
                padDetailsScroll=area.GetComponent<ScrollRect>();padDetailsScroll.viewport=ar;padDetailsScroll.content=padDetailsText.rectTransform;padDetailsScroll.horizontal=false;padDetailsScroll.movementType=ScrollRect.MovementType.Clamped;
                var close=Instantiate(template.gameObject,transform);close.SetActive(true);close.name="CloseCustomPadDetails";RestoreInspectionButtonGraphics(close);cancel=close.GetComponent<Button>();cancel.onClick=new Button.ButtonClickedEvent();var cr=(RectTransform)close.transform;cr.anchorMin=cr.anchorMax=new Vector2(.5f,.08f);cr.anchoredPosition=Vector2.zero;cr.sizeDelta=new Vector2(500,64);CaptureFeedback();

            var obj=new GameObject("CombatantDetailsBacking",typeof(RectTransform),typeof(Image));obj.transform.SetParent(transform,false);obj.transform.SetAsFirstSibling();var br=(RectTransform)obj.transform;br.anchorMin=Vector2.zero;br.anchorMax=Vector2.one;br.offsetMin=new Vector2(8,8);br.offsetMax=new Vector2(-8,-8);var ink=Olca.Presentation.Dungeon.UiLook.Ink;obj.GetComponent<Image>().color=new Color(ink.r,ink.g,ink.b,.995f);
            manageMenu=false;inputScroll=padDetailsScroll;
        }
        private void OnEnable(){Canvas.preWillRenderCanvases+=RefreshPresentation;}
        private void OnDisable(){Canvas.preWillRenderCanvases-=RefreshPresentation;}
        public void ConfigureLayout(float narrow,bool cycle){narrowAmount=narrow;allowCycle=cycle;if(IsOpen)RefreshPresentation();}
        public void SetText(string value){kind=DetailKind.Card;inspectionIndex=-1;battle=null;card=null;SetValue(value);}
        public void SetCard(Card value){kind=DetailKind.Card;inspectionIndex=-1;battle=null;card=value;SetValue(CustomDisplay.CardDetails(value));}
        public void SetTransformation(TransformationDefenseDefinition value,string name)
        {
            kind=DetailKind.Transformation;inspectionIndex=-1;battle=null;card=null;
            string text=$"{name}\n手札上限 +{value.HandSizeBonus}\n弱点: {value.Weakness.Element} / {value.Weakness.Property}\n{CustomDisplay.Resistances(value.Resistances,null)}";if(value.Attack!=null)text+=$"\n固有攻撃: {value.Attack.Element} / 通常 {value.Attack.NormalPowerPercent}% / タメ {value.Attack.ChargedPowerPercent}% / {value.Attack.ChargeFrames}フレーム";SetValue(text);
        }
        public void SetCombatants(BattleSystem value,int index){kind=DetailKind.Combatant;battle=value;card=null;inspectionIndex=index;EnsureCycleControls();SetValue(CombatantText());}
        private Enemy[] Enemies()=>battle?.Enemies.Where(e=>!e.IsDead).ToArray()??System.Array.Empty<Enemy>();
        private string CombatantText(){var enemies=Enemies();inspectionIndex=Mathf.Min(inspectionIndex,enemies.Length);return inspectionIndex==0?CustomDisplay.CombatantDetails(battle.Player):CustomDisplay.CombatantDetails(enemies[inspectionIndex-1]);}
        private void EnsureCycleControls()
        {
            if(transform.Find("PreviousInspection")!=null)return;var template=cancel.gameObject;
            foreach(bool next in new[]{false,true}){var obj=Instantiate(template,transform);obj.SetActive(true);obj.name=next?"NextInspection":"PreviousInspection";RestoreInspectionButtonGraphics(obj);var button=obj.GetComponent<Button>();button.onClick=new Button.ButtonClickedEvent();var r=(RectTransform)obj.transform;r.anchorMin=r.anchorMax=new Vector2(next?.75f:.25f,.18f);r.anchoredPosition=Vector2.zero;r.sizeDelta=new Vector2(320,64);obj.GetComponentInChildren<Text>().text=next?"次の対象":"前の対象";Olca.Presentation.Dungeon.UiLook.Button(button);}
        }
        private static void RestoreInspectionButtonGraphics(GameObject button){foreach(var graphic in button.GetComponentsInChildren<Graphic>(true)){graphic.enabled=true;graphic.raycastTarget=graphic.transform==button.transform;}}
        private void SetValue(string value){authored=value??"";contentVersion++;if(IsOpen)DrawContent(true);}
        public bool Open(Olca.Presentation.Management.DialogManager manager,Olca.Presentation.Management.IDialogOwner owner,System.Func<bool> live,System.Func<bool> allowed)
        {if(IsOpen)return true;inputAllowed=allowed;if(!Begin(manager,owner,live)){ClearContent();inputAllowed=null;return false;}Redraw();return true;}
        protected override void Redraw(){DrawContent(true);RefreshPresentation();Rendered();}
        private void DrawContent(bool reset)
        {
            if(padDetailsText==null)return;
            if(reset){ResetReadingPosition();padDetailsScroll.verticalNormalizedPosition=1;}else RememberReadingPosition();
            RefreshDetailLayout();CardAttackPropertyIcons.Clear(padDetailsText);padDetailsText.text=authored;Canvas.ForceUpdateCanvases();FitReadingContent();
            if(card!=null){CardAttackPropertyIcons.Bind(padDetailsText,card,authored);Canvas.ForceUpdateCanvases();FitReadingContent();}
            int version=contentVersion;foreach(string name in new[]{"PreviousInspection","NextInspection"}){var button=transform.Find(name)?.GetComponent<Button>();if(button==null)continue;int direction=name=="NextInspection"?1:-1;button.onClick=new Button.ButtonClickedEvent();button.onClick.AddListener(()=>{if(version==contentVersion)Cycle(direction);});}
        }
        private void Cycle(int direction){if(!CanOperatePopup||kind!=DetailKind.Combatant||battle==null||battle.IsGameOver||!allowCycle||inspectionIndex<=0)return;int count=Enemies().Length;if(count==0){Abort();return;}inspectionIndex=((inspectionIndex-1+direction)%count+count)%count+1;SetValue(CombatantText());}
        public void Dismiss(){if(CanOperatePopup&&cancel!=null)cancel.onClick.Invoke();}
        public void HandlePad(Olca.Unity.CustomPadCommand command)
        {if(!CanOperatePopup)return;if(command==Olca.Unity.CustomPadCommand.Cancel||command==Olca.Unity.CustomPadCommand.Details)Dismiss();else if(command==Olca.Unity.CustomPadCommand.Left)Cycle(-1);else if(command==Olca.Unity.CustomPadCommand.Right)Cycle(1);else if(command==Olca.Unity.CustomPadCommand.Up)padDetailsScroll.verticalNormalizedPosition=Mathf.Clamp01(padDetailsScroll.verticalNormalizedPosition+.2f);else if(command==Olca.Unity.CustomPadCommand.Down)padDetailsScroll.verticalNormalizedPosition=Mathf.Clamp01(padDetailsScroll.verticalNormalizedPosition-.2f);}
        public void HandleKeyboard(){if(!CanOperatePopup)return;if(PolledInput.Down(Key.Escape))Dismiss();else if(PolledInput.Down(Key.LeftArrow))Cycle(-1);else if(PolledInput.Down(Key.RightArrow))Cycle(1);}
        private void LateUpdate()
        {RefreshLifetime();if(!IsOpen)return;if(kind==DetailKind.Combatant){if(battle==null||battle.IsGameOver||inspectionIndex>0&&Enemies().Length==0){Abort();return;}string value=CombatantText();if(value!=authored){authored=value;DrawContent(false);}}RefreshPresentation();}
        private void RefreshPresentation()
        {
            if(refreshingPresentation||!IsOpen||padDetailsText==null)return;
            refreshingPresentation=true;
            try {RememberReadingPosition();RefreshDetailLayout();foreach(var label in GetComponentsInChildren<Text>(true))label.text=CustomDisplay.Katakana(label.text);FitReadingContent();var labelClose=cancel.GetComponentInChildren<Text>();var device=Olca.Unity.InputGuideActivity.Current;string Key(string action){string binding=null;Olca.Unity.UnityInputProvider.ActiveGamepadProfile?.Bindings.TryGetValue(("gamepad","custom",action),out binding);return Olca.Unity.UnityInputProvider.GamepadBindingLabel(binding);}labelClose.text=CustomDisplay.Katakana(device==Olca.Unity.InputGuideDevice.Gamepad?"閉じる / "+Key("Cancel")+"・"+Key("Details"):device==Olca.Unity.InputGuideDevice.Touch?"閉じる":"閉じる / Esc");}
            finally {refreshingPresentation=false;}
        }
        private void RememberReadingPosition()
        {
            // layout更新後のgetterは、同じoffsetを新しいviewportで読んだ別の位置になる。
            // 前回と寸法が同じときの操作だけ採り、全文が収まる間の0/1は採用しない。
            if(readingLayoutValid&&padDetailsScroll.viewport.rect.size==readingViewport&&padDetailsText.rectTransform.rect.size==readingContent&&Mathf.Approximately(padDetailsText.pixelsPerUnit,readingPpu)&&padDetailsText.fontSize==readingFontSize&&Mathf.Approximately(padDetailsText.lineSpacing,readingLineSpacing)&&padDetailsText.text==readingText&&readingContent.y>readingViewport.y+.1f)
                readingPosition=Mathf.Clamp01(padDetailsScroll.verticalNormalizedPosition);
        }
        private void FitReadingContent()
        {
            var text=padDetailsText;var scroll=padDetailsScroll;text.verticalOverflow=VerticalWrapMode.Overflow;
            float height=Mathf.Max(scroll.viewport.rect.height,Mathf.Ceil(text.preferredHeight)+text.fontSize*2);
            bool changed=!readingLayoutValid||scroll.viewport.rect.size!=readingViewport||text.rectTransform.rect.size!=readingContent||!Mathf.Approximately(text.pixelsPerUnit,readingPpu)||text.fontSize!=readingFontSize||!Mathf.Approximately(text.lineSpacing,readingLineSpacing)||text.text!=readingText;
            if(!Mathf.Approximately(height,text.rectTransform.rect.height)){text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);changed=true;}
            // setterはCanvas更新を同期要求するため、再入する前に今回の寸法を確定する。
            readingViewport=scroll.viewport.rect.size;readingContent=text.rectTransform.rect.size;readingPpu=text.pixelsPerUnit;readingFontSize=text.fontSize;readingLineSpacing=text.lineSpacing;readingText=text.text;readingLayoutValid=true;
            if(changed)scroll.verticalNormalizedPosition=readingPosition;
        }
        private void ResetReadingPosition(){readingPosition=1;readingLayoutValid=false;readingText=null;}

        private void RefreshDetailLayout()
        {
            float narrow=narrowAmount;
            var rect=(RectTransform)transform;
            rect.offsetMin=new Vector2(0,-280*narrow);rect.offsetMax=new Vector2(0,280*narrow);
            if(detailsHeading!=null){detailsHeading.text=inspectionIndex>=0?"ジョウタイ ショウサイ":kind==DetailKind.Transformation?"ヘンシン ショウサイ":"カード ショウサイ";detailsHeading.fontSize=Mathf.RoundToInt(Mathf.Lerp(36,44,narrow));}
            bool cycle=allowCycle&&inspectionIndex>0;
            var viewport=padDetailsScroll.viewport;viewport.anchorMin=new Vector2(.06f,cycle?.26f:.14f);viewport.anchorMax=new Vector2(.94f,1);viewport.offsetMin=Vector2.zero;viewport.offsetMax=new Vector2(0,-150);
            padDetailsText.fontSize=Mathf.RoundToInt(Mathf.Lerp(30,40,narrow));padDetailsText.lineSpacing=1.18f;
            foreach(string name in new[]{"CloseCustomPadDetails","PreviousInspection","NextInspection"}){
                var control=transform.Find(name) as RectTransform;if(control==null)continue;
                control.sizeDelta=new Vector2(control.sizeDelta.x,Mathf.Lerp(72,96,narrow));
                var label=control.GetComponentInChildren<Text>(true);if(label!=null){label.fontSize=Mathf.RoundToInt(Mathf.Lerp(30,36,narrow));label.resizeTextForBestFit=false;var labelRect=label.rectTransform;labelRect.anchorMin=Vector2.zero;labelRect.anchorMax=Vector2.one;labelRect.offsetMin=new Vector2(12,4);labelRect.offsetMax=new Vector2(-12,-4);}
            }

            foreach(string name in new[]{"PreviousInspection","NextInspection"}){var control=transform.Find(name);if(control!=null)control.gameObject.SetActive(allowCycle&&inspectionIndex>0);}
        }
        protected override bool Attempt()=>false;
        protected override void OnResult(Olca.Presentation.Management.DialogResult result,string focus){ClearContent();inputAllowed=null;Closed?.Invoke();}
        private void ClearContent(){ResetReadingPosition();contentVersion++;kind=DetailKind.Card;inspectionIndex=-1;battle=null;card=null;authored="";if(padDetailsText!=null){CardAttackPropertyIcons.Clear(padDetailsText);padDetailsText.text="";}}
        public void Release(){Abort();ClearContent();inputAllowed=null;Closed=null;foreach(var button in GetComponentsInChildren<Button>(true))button.onClick=new Button.ButtonClickedEvent();}
        protected override void OnDestroy(){Canvas.preWillRenderCanvases-=RefreshPresentation;base.OnDestroy();ClearContent();Closed=null;inputAllowed=null;padDetailsText=detailsHeading=null;padDetailsScroll=null;}
    }
}
