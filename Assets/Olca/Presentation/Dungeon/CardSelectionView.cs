using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using Cysharp.Threading.Tasks;
using Olca.Core.Domain;

namespace Olca.Presentation.Dungeon
{
    /// <summary>
    /// バトル勝利後のカード選択画面View
    /// DungeonBattleController から ShowAsync() を呼び、選択完了まで待機する
    /// </summary>
    public class CardSelectionView : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject containerRoot;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private CardSelectionItemView[] cardItems;
        [SerializeField] private Text deckCountText;

        [Header("アニメーション")]
        [SerializeField] private float fadeInDuration = 0.3f;

        private UniTaskCompletionSource<Card> selectionTcs;
        private Font presentationFont;
        private bool naturalJapanese;
        private System.Func<Card,Sprite> illustrationSource;
        private Image rewardHeader;
        public void ConfigurePresentation(Font font,System.Func<Card,Sprite> artwork,bool naturalJapanese=false)
        {this.naturalJapanese=naturalJapanese;presentationFont=naturalJapanese?(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold")??font):font;illustrationSource=artwork;if(presentationFont!=null)foreach(var text in GetComponentsInChildren<Text>(true))text.font=presentationFont;}
        private Button skipButton;
        private Text battleTimeText;
        private Olca.Unity.MenuPadScope rewardMenu;

        /// <summary>
        /// カード選択画面を表示し、選択が完了するまで待機する
        /// </summary>
        /// <param name="choices">選択肢のカードリスト</param>
        /// <param name="currentDeckCount">現在のデッキ枚数</param>
        /// <param name="ct">キャンセルトークン（キャンセル時は null を返す）</param>
        /// <returns>選択されたカード（スキップまたはキャンセル時は null）</returns>
        public async UniTask<Card> ShowAsync(
            IReadOnlyList<Card> choices,
            int currentDeckCount,
            CancellationToken ct = default, long? battleLogicalFrames = null, Olca.Core.Logic.Battle.BattleEvaluationResult evaluation = null)
        {
            selectionTcs = new UniTaskCompletionSource<Card>();
            if(containerRoot!=null)UiLook.Face(containerRoot.GetComponent<Image>());
            UiLook.Label(deckCountText);
            if(deckCountText!=null)deckCountText.color=Color.white; // 暗い背景へ直接重なる枚数表示を読める色にする。
            // Sceneに置かれた見出しも、素材・フォント・配置を保ったままカナで表示する。
            if(!naturalJapanese)foreach(var label in (containerRoot!=null?containerRoot:gameObject).GetComponentsInChildren<Text>(true))
                label.text=Olca.Presentation.CustomScreen.CustomDisplay.Katakana(label.text);
            EnsureSkipButton();
            UpdateBattleTime(battleLogicalFrames,evaluation);

            // デッキ枚数表示
            if (deckCountText != null)
                deckCountText.text = $"デッキ: {currentDeckCount}枚";

            // cardItems未登録のものも含め、全CardSelectionItemViewを一旦非表示にする
            // （cardItemsに含まれていない余分なビューが card=null のままクリックを受けるのを防ぐ）
            var allItems = GetComponentsInChildren<CardSelectionItemView>(true);
            foreach (var item in allItems)
                item.gameObject.SetActive(false);

            // カード選択肢をセット
            for (int i = 0; i < cardItems.Length; i++)
            {
                if (i < choices.Count)
                {
                    cardItems[i].ConfigurePresentation(presentationFont,illustrationSource?.Invoke(choices[i]),naturalJapanese);
                    cardItems[i].Setup(choices[i]);
                    var choiceButton=cardItems[i].GetComponentInChildren<Button>(true);if(choiceButton!=null)choiceButton.name="CardRewardChoice_"+i;
                    cardItems[i].gameObject.SetActive(true);
                }
            }

            // 表示
            if (containerRoot != null)
                containerRoot.SetActive(true);

            UpdateChoiceLayout();

            // フェードイン
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
                await FadeAsync(canvasGroup, 0f, 1f, fadeInDuration, ct);
            }

            if(rewardMenu==null)rewardMenu=new Olca.Unity.MenuPadScope(()=>!Olca.Unity.GameplayPause.InputBlocked&&Olca.Unity.MenuPadScope.IsTopmost(containerRoot!=null?containerRoot.transform:transform));
            rewardMenu.Bind(containerRoot!=null?containerRoot.transform:transform,"SkipCardReward",()=>OnItemClicked(null));
            // キャンセル時は null を返す
            ct.Register(() => selectionTcs.TrySetResult(null));

            return await selectionTcs.Task;
        }

        /// <summary>描画時刻を使わず、停止を除外した60Hz論理フレームを百分の一秒へ切り捨て表示する。</summary>
        public static string FormatBattleTime(long? frames,bool naturalJapanese=false)
        {
            if(!frames.HasValue)return string.Empty;
            if(frames.Value<0)throw new System.ArgumentOutOfRangeException(nameof(frames));
            long value=frames.Value;
            return (naturalJapanese?"撃破タイム: ":"ゲキハタイム: ")+$"{value/3600:D2}:{value/60%60:D2}.{value%60*100/60:D2}";
        }
        public static string FormatBattleSummary(long? frames,Olca.Core.Logic.Battle.BattleEvaluationResult evaluation=null,bool naturalJapanese=false)
        {
            if(evaluation==null)return FormatBattleTime(frames,naturalJapanese);
            string grade=evaluation.Grade==Olca.Core.Logic.Battle.BattleEvaluationGrade.Excellent?"シュウ":
                evaluation.Grade==Olca.Core.Logic.Battle.BattleEvaluationGrade.Great?"ユウ":
                evaluation.Grade==Olca.Core.Logic.Battle.BattleEvaluationGrade.Good?"リョウ":"カ";
            if(naturalJapanese)grade=grade=="シュウ"?"秀":grade=="ユウ"?"優":grade=="リョウ"?"良":"可";
            return (naturalJapanese?"評価: ":"ヒョウカ: ")+grade+" / "+FormatBattleTime(evaluation.LogicalFrames,naturalJapanese);
        }
        private void UpdateBattleTime(long? frames,Olca.Core.Logic.Battle.BattleEvaluationResult evaluation)
        {
            if(evaluation!=null)frames=evaluation.LogicalFrames;
            string text=FormatBattleSummary(frames,evaluation,naturalJapanese);
            if(battleTimeText==null&&frames.HasValue&&deckCountText!=null)
            {
                var go=new GameObject("BattleTimeText",typeof(RectTransform),typeof(Text));
                go.transform.SetParent(deckCountText.transform.parent,false);
                battleTimeText=go.GetComponent<Text>();
                battleTimeText.font=deckCountText.font;battleTimeText.fontSize=deckCountText.fontSize;
                battleTimeText.fontStyle=deckCountText.fontStyle;battleTimeText.alignment=TextAnchor.MiddleCenter;
                battleTimeText.color=Color.white;battleTimeText.raycastTarget=false;
                var rect=battleTimeText.rectTransform;var source=deckCountText.rectTransform;
                rect.anchorMin=source.anchorMin;rect.anchorMax=source.anchorMax;rect.pivot=source.pivot;
                rect.anchoredPosition=source.anchoredPosition+Vector2.down*(source.rect.height+8f);
                rect.sizeDelta=new Vector2(Mathf.Max(600f,source.rect.width),Mathf.Max(30f,source.rect.height));
            }
            if(battleTimeText!=null){battleTimeText.text=text;battleTimeText.gameObject.SetActive(frames.HasValue);}
        }

        private void LateUpdate()
        {
            if (containerRoot != null && containerRoot.activeInHierarchy) UpdateChoiceLayout();
            rewardMenu?.Tick();
        }

        private void UpdateChoiceLayout()
        {
            RefreshRewardHeader();
            if (cardItems == null) return;
            var visible = new List<RectTransform>();
            float width = 0f, height = 0f;
            foreach (var item in cardItems)
            {
                if (item == null || !item.gameObject.activeSelf) continue;
                var rect = item.transform as RectTransform;
                if (rect == null) continue;
                visible.Add(rect);
                width = Mathf.Max(width, rect.rect.width);
                height = Mathf.Max(height, rect.rect.height);
            }
            if (visible.Count == 0 || width <= 0f || height <= 0f) return;
            var parent = visible[0].parent as RectTransform;
            if (parent == null) return;
            float gap = presentationFont!=null?24f:16f;
            // 上下はHUD用の余白を残し、カードと文字を同じ比率で縮小する。
            float availableWidth = Mathf.Max(1f, parent.rect.width - 32f - gap * (visible.Count - 1));
            float availableHeight = Mathf.Max(1f, parent.rect.height - (presentationFont!=null?320f:220f));
            float scale = Mathf.Min(1f, availableWidth / (width * visible.Count), availableHeight / height);
            for (int i = 0; i < visible.Count; i++)
            {
                var rect = visible[i];
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.localScale = new Vector3(scale, scale, 1f);
                rect.anchoredPosition = new Vector2((i - (visible.Count - 1) * 0.5f) * (width * scale + gap), presentationFont!=null?Mathf.Clamp(-5f,-parent.rect.height*.5f+112f+height*scale*.5f,parent.rect.height*.5f-208f-height*scale*.5f):45f);
            }
        }

        private void RefreshRewardHeader()
        {
            if(presentationFont==null||containerRoot==null)return;
            var root=containerRoot.transform as RectTransform;if(root==null)return;
            bool created=rewardHeader==null;
            if(created){var obj=new GameObject("RewardHeader",typeof(RectTransform),typeof(Image));obj.transform.SetParent(root,false);rewardHeader=obj.GetComponent<Image>();rewardHeader.sprite=Resources.Load<Sprite>("OlcaUI/description");rewardHeader.type=Image.Type.Sliced;rewardHeader.color=Color.white;rewardHeader.raycastTarget=false;}
            float width=Mathf.Max(360,Mathf.Min(1180,root.rect.width-600));var rect=rewardHeader.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,1);rect.pivot=new Vector2(.5f,1);rect.anchoredPosition=new Vector2(0,-24);rect.sizeDelta=new Vector2(width,160);
            void Label(Text text,float x,float y,float w,int size){if(text==null)return;text.font=presentationFont;text.fontSize=size;text.color=Color.white;text.alignment=TextAnchor.MiddleCenter;var r=text.rectTransform;r.anchorMin=r.anchorMax=new Vector2(.5f,1);r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,48);if(created)text.transform.SetAsLastSibling();}
            Label(root.Find("TitleText")?.GetComponent<Text>(),0,-62,width-48,36);
            Label(deckCountText,-width*.32f,-128,width*.27f,24);
            Label(battleTimeText,width*.15f,-128,width*.64f,24);
        }

        /// <summary>
        /// カード選択画面を非表示にしてリセット
        /// </summary>
        public void Hide()
        {
            rewardMenu?.Suspend();
            selectionTcs?.TrySetResult(null);
            if (containerRoot != null)
                containerRoot.SetActive(false);
        }

        /// <summary>
        /// カードアイテムがクリックされたときに CardSelectionItemView から呼ばれる
        /// </summary>
        internal void OnItemClicked(Card card)
        {
            if (Olca.Unity.GameplayPause.InputBlocked) return;
            // 受取とスキップの競合も最初の確定だけを既存Controllerへ渡す。
            if (selectionTcs == null || !selectionTcs.TrySetResult(card)) return;
            rewardMenu?.Suspend();
            if (containerRoot != null) containerRoot.SetActive(false);
        }

        private void EnsureSkipButton()
        {
            if (skipButton != null){skipButton.GetComponentInChildren<Text>().text=naturalJapanese?"受け取らずに進む":Olca.Presentation.CustomScreen.CustomDisplay.Katakana("受け取らずに進む");return;}
            var buttonObject = new GameObject("SkipCardReward", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(containerRoot != null ? containerRoot.transform : transform, false);
            var rect = (RectTransform)buttonObject.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 65f); rect.sizeDelta = new Vector2(500f, 70f);
            buttonObject.GetComponent<Image>().color = new Color(.08f, .2f, .27f, .9f);
            skipButton = buttonObject.GetComponent<Button>();
            skipButton.onClick.AddListener(() => OnItemClicked(null));
            var labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(buttonObject.transform, false);
            var labelRect = (RectTransform)labelObject.transform;
            labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero; labelRect.offsetMax = Vector2.zero;
            var label = labelObject.GetComponent<Text>();
            label.font = deckCountText != null ? deckCountText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 28; label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(.9f, .97f, 1f); label.raycastTarget = false;
            label.text = naturalJapanese?"受け取らずに進む":Olca.Presentation.CustomScreen.CustomDisplay.Katakana("受け取らずに進む"); UiLook.Button(skipButton);
        }

        private async UniTask FadeAsync(
            CanvasGroup group,
            float from, float to, float duration, CancellationToken ct)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Olca.Unity.GameplayPause.DeltaTime;
                group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
                await Olca.Unity.GameplayPause.NextFrame(ct);
            }
            group.alpha = to;
        }

        private void OnDisable(){rewardMenu?.Suspend();}
        private void OnDestroy()
        {
            rewardMenu?.Dispose();
            selectionTcs?.TrySetCanceled();
        }
    }

}

namespace Olca.Presentation.Dungeon
{
    using System;
    using System.Linq;
    // 通常クリアの選択・経験値反映・帰還確認。保存判断はController/Coreへ委譲する。
    public sealed class ClearReturnView : MonoBehaviour
    {
        private bool explorationDeckLibrary;private UnityEngine.UI.Text explorationEditingState,explorationOperationGuide;private bool explorationGuidePending;private Text outsideDepartureGuide,outsideCostGuide;private Olca.Presentation.Management.ConfirmationDialog outsideCostDialog;
        public void ConfigureExplorationDeckLibrary(){explorationDeckLibrary=true;}
        private Action ensureManagedVisible,hideManaged;
        private Olca.Presentation.Management.ReturnDialog activeDialog;
        private GameObject confirmationPanel=>activeDialog!=null&&!(activeDialog is Olca.Presentation.Management.ReadOnlyDetailsDialog)&&activeDialog.IsOpen?activeDialog.gameObject:null;
        private Olca.Presentation.Management.DialogManager dialogs;
        public Olca.Presentation.Management.ManagedScreenContext ManagementContext {get;private set;}
        public void ConfigureManagement(Action show,Action hide,Olca.Presentation.Management.DialogManager dialogs){ensureManagedVisible=show;hideManaged=hide;this.dialogs=dialogs;}
        public void ShowManaged(Olca.Presentation.Management.ManagedScreenContext context){ManagementContext=context;gameObject.SetActive(true);}
        public void HideManaged(){StopMenu();ManagementContext=null;gameObject.SetActive(false);}
        public void Hide(){if(hideManaged!=null)hideManaged();else gameObject.SetActive(false);}
        private void BeginRender(){outsideDepartureGuide=null;explorationOperationGuide=null;explorationGuidePending=false;explorationEditingState=null;shopGuide=null;if(ensureManagedVisible!=null&&ManagementContext?.IsCurrent!=true){ensureManagedVisible();if(ManagementContext?.IsCurrent!=true)throw new InvalidOperationException("帰還画面の管理contextがありません");}StopMenu();}
        private bool CanOperateView=>this!=null&&gameObject.activeInHierarchy&&(ensureManagedVisible==null||ManagementContext?.IsCurrent==true&&!ManagementContext.DialogBlocksInput);
        private Font font;
        // 明示した管理画面だけ原文で表示する。Custom・戦闘の共通書体には波及しない。
        private bool NaturalDepartureMenu => content!=null&&content.name=="DungeonSelectionContents";
        private bool NaturalManagementText => content!=null&&content.name is "DungeonSelectionContents" or "ReturnContents" or "TokenExchangeContents" or "StyleSelectionContents" or "CardCollectionContents" or "RecipeResultDetails" or "DungeonVisitContents" or "VisitRemovalContents" or "DepartureContents" or "DepartureDiscardContents" or "SavedDeckContents";
        private string ManagementShortName(string value,int maximum)
        {
            if(!NaturalManagementText)return CustomizationMenuElements.ShortName(value,maximum);
            string display=value??"";var elements=System.Globalization.StringInfo.ParseCombiningCharacters(display);return elements.Length>maximum?display.Substring(0,elements[maximum])+"…":display;
        }
        private Font DepartureMenuFont => Resources.Load<Font>("OlcaUI/LINESeedJP-Bold")??font;
        private Action<int> toggle;
        private Action confirm, finish, retry, depart, closeCollection, editOwnedDeparture, savedDeckMenu, selectDungeon, selectStyle, openExchange;
        private int savedDeckPage;
        private int departurePage;
        private GameObject content;
        private RectTransform referenceContent;
        private int page;
        private string lastRun;
        private ClearReturnStage? lastStage;
        private const int PageSize = 8;
        public void Initialize(Font font, Action<int> toggle, Action confirm, Action finish, Action retry, Action depart = null, Action closeCollection = null, Action editOwnedDeparture = null, Action savedDeckMenu = null, Action selectDungeon = null, Action selectStyle = null, Action openExchange = null)
        {
            this.font = font; this.toggle = toggle; this.confirm = confirm; this.finish = finish; this.retry = retry; this.depart = depart; this.closeCollection = closeCollection; this.editOwnedDeparture = editOwnedDeparture;this.savedDeckMenu=savedDeckMenu;this.selectDungeon=selectDungeon;this.selectStyle=selectStyle;this.openExchange=openExchange;
            var rect = (RectTransform)transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            gameObject.AddComponent<Image>().color = UiLook.Surface;
            var frame = gameObject.AddComponent<Outline>(); frame.effectColor = new Color(.48f,.9f,.94f,.45f); frame.effectDistance = new Vector2(1,-1); gameObject.SetActive(false);
        }
        private int collectionPage;
        private bool recipesTab;
        private Action collectionBackAction;
        private Olca.Unity.MenuPadScope menu;private Transform menuRoot;private Action menuBack,menuBackSource;
        private readonly System.Collections.Generic.Dictionary<string,string> menuFocus=new System.Collections.Generic.Dictionary<string,string>();
        private Func<System.Collections.Generic.IEnumerable<Button>> menuExtras;private Func<OwnedCardCount,Card> resolveOwned;private Func<Card,Sprite> resolveReturnIcon;
        private GameObject readonlyDetails=>activeDialog is Olca.Presentation.Management.ReadOnlyDetailsDialog reading&&reading.IsOpen?reading.gameObject:null;
        private ScrollRect readonlyScroll=>activeDialog is Olca.Presentation.Management.ReadOnlyDetailsDialog reading?reading.Scroll:null;
        public bool HasMenuModal=>activeDialog!=null&&activeDialog.IsOpen;
        public void ConfigureMenuNavigation(Func<System.Collections.Generic.IEnumerable<Button>> extras,Func<OwnedCardCount,Card> resolveOwned=null,Func<Card,Sprite> resolveReturnIcon=null){menuExtras=extras;this.resolveOwned=resolveOwned;this.resolveReturnIcon=resolveReturnIcon;}
        private bool IsMenuTop()
        {
            if(!CanOperateView||menuRoot==null||!menuRoot.gameObject.activeInHierarchy)return false;
            var es=UnityEngine.EventSystems.EventSystem.current;if(es==null)return true;
            var hits=new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es){position=new Vector2(Screen.width/2f,Screen.height/2f)},hits);
            return hits.Count==0||hits[0].gameObject.transform==transform||hits[0].gameObject.transform.IsChildOf(transform);
        }
        private void SaveMenuFocus(){if(menuRoot==null)return;var selected=UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;var name=selected!=null&&selected.GetComponent<Button>()!=null?selected.name:menu?.FocusName;if(name!=null)menuFocus[menuRoot.name]=name;}
        private void StopMenu(){if(activeDialog!=null){activeDialog.Abort();activeDialog=null;}if(ManagementContext?.IsCurrent==true)dialogs?.CancelActiveOwner(ManagementContext);var surface=GetComponent<Image>();if(surface!=null)surface.color=UiLook.Surface;SaveMenuFocus();menu?.Suspend();menuRoot=null;menuBack=null;menuBackSource=null;}

        // 現在の画面か、その画面を覆う読取専用モーダルだけが入力を所有する。
        private bool OwnsContent(GameObject owner)=>CanOperateView&&owner!=null&&owner.activeInHierarchy&&(readonlyDetails!=null?readonlyDetails==owner:content==owner);
        private UnityEngine.UI.Text shopGuide;private bool shopGuideSelected,shopGuideBlocked;
        private void RefreshShopGuide()
        {
            if(shopGuide==null||!shopGuide.gameObject.activeInHierarchy)return;
            bool pad=Olca.Unity.InputGuideActivity.Current==Olca.Unity.InputGuideDevice.Gamepad;
            string Key(string action,string keyboard)=>pad?Olca.Unity.UnityInputProvider.GamepadBindingLabel(Olca.Unity.UnityInputProvider.ActiveGamepadProfile.Bindings.TryGetValue(("gamepad","menu",action),out var value)?value:null):keyboard;
            shopGuide.text=(shopGuideBlocked?"保存待ち: 操作を停止しています":Key("Decide","Enter")+": 商品選択 / 購入する    "+Key("Cancel","Esc")+": "+(shopGuideSelected?"選択取消":"退出して保存"));
        }
        private void SetMenu(Transform root,Action back,string preferred,bool force=false,ScrollRect scroll=null,bool directionScroll=true,bool resetMissing=false)
        {
            var owner=root.gameObject;Action guardedBack=back==null?null:(Action)(()=>{if(OwnsContent(owner))back();});
            SaveMenuFocus();menuRoot=root;menuBackSource=back;menuBack=guardedBack;bool cached=menuFocus.TryGetValue(root.name,out var old);
            if(!force&&cached){
                // 消えた全文入口からは画面の既定へ戻し、無関係な外部操作へ飛ばさない。
                if((resetMissing||old.EndsWith("Details",StringComparison.Ordinal))&&!root.GetComponentsInChildren<Button>().Concat(menuExtras?.Invoke()??System.Array.Empty<Button>()).Any(b=>b!=null&&b.gameObject.activeInHierarchy&&b.name==old&&b.IsInteractable()))cached=false;
                else preferred=old;
            }
            if(menu==null)menu=new Olca.Unity.MenuPadScope(IsMenuTop,()=>menuRoot==content?.transform&&!HasMenuModal?(menuExtras?.Invoke()??System.Array.Empty<Button>()):System.Array.Empty<Button>());
            Canvas.ForceUpdateCanvases();menu.Bind(root,preferred,guardedBack,scroll,cached,directionScroll);
        }
        // 固定配置の画面は基準の行間を保ち、幅または高さが足りないときだけ等比で収める。
        private void UseReferenceLayout()
        {
            referenceContent=(RectTransform)content.transform;
            referenceContent.anchorMin=referenceContent.anchorMax=new Vector2(.5f,.5f);
            referenceContent.anchoredPosition=Vector2.zero;referenceContent.sizeDelta=new Vector2(1920,1080);
            FitReferenceLayout();
        }
        private void FitReferenceLayout()
        {
            if(referenceContent==null||content==null||referenceContent.gameObject!=content)return;
            var viewport=((RectTransform)transform).rect.size;
            if(viewport.x<=0||viewport.y<=0)return;
            float scale=Mathf.Min(1,viewport.x/1920f,viewport.y/1080f);
            var desired=new Vector3(scale,scale,1);
            if(referenceContent.localScale!=desired)referenceContent.localScale=desired;
        }
        private void RefreshReadonlyLayout(){if(activeDialog is Olca.Presentation.Management.ReadOnlyDetailsDialog reading)reading.RefreshLayout();}
        private void FitRecipeReading()
        {
            if(content==null||content.name!="RecipeResultDetails")return;
            var body=content.transform.Find("RecipePerformance")?.GetComponent<Text>();var reading=content.transform.Find("RecipeDetailsReading") as RectTransform;var notice=content.transform.Find("RecipeKnowledgeNotice") as RectTransform;
            if(body==null||reading==null||notice==null)return;
            float height=Mathf.Clamp(body.preferredHeight+20,120,500);
            body.rectTransform.sizeDelta=new Vector2(body.rectTransform.sizeDelta.x,height);body.rectTransform.anchoredPosition=new Vector2(body.rectTransform.anchoredPosition.x,350-height/2);
            reading.sizeDelta=new Vector2(1760,height+90);reading.anchoredPosition=new Vector2(0,365-(height+90)/2);
            notice.anchoredPosition=new Vector2(0,220-height);
        }
        // 上端の既存補助ボタンの間へ文字領域だけを収め、FHDの中央位置は保つ。
        private void FitToolbarTitle()
        {
            if(content==null)return;bool departure=content.name=="DepartureContents"||content.name=="DepartureDiscardContents";
            if((!departure&&content.name!="SavedDeckContents")||content.transform.Find("ConfirmDeleteDeck")!=null)return;
            var title=content.transform.Find(departure?"DepartureTitle":"SavedDeckTitle")?.GetComponent<UnityEngine.UI.Text>();if(title==null)return;
            var root=(RectTransform)content.transform;var rect=title.rectTransform;
            float left=root.rect.xMin+110,right=root.rect.xMax-110,top=root.rect.yMax-50,bottom=root.rect.yMax-120;
            foreach(var button in menuExtras?.Invoke()??System.Array.Empty<Button>()){
                if(button==null||!button.gameObject.activeInHierarchy)continue;
                var corners=new Vector3[4];((RectTransform)button.transform).GetWorldCorners(corners);
                var points=corners.Select(root.InverseTransformPoint).ToArray();
                float minX=points.Min(v=>v.x),maxX=points.Max(v=>v.x);
                if(points.Min(v=>v.y)>=top||points.Max(v=>v.y)<=bottom)continue;
                if((minX+maxX)/2<0)left=Mathf.Max(left,maxX+16);else right=Mathf.Min(right,minX-16);
            }
            if(right<=left)return;
            float width=departure?right-left:Mathf.Min(title.preferredWidth+32,right-left);
            if(departure){title.resizeTextForBestFit=true;title.resizeTextMinSize=20;title.resizeTextMaxSize=36;}
            var size=new Vector2(departure?width:width-root.rect.width,departure?60:70);var position=new Vector2(Mathf.Clamp(0,left+width/2,right-width/2),departure?455:-85);
            if(rect.sizeDelta!=size)rect.sizeDelta=size;if(rect.anchoredPosition!=position)rect.anchoredPosition=position;
        }
        // 帰還の補助操作は既存位置に残し、実座標が重なる面だけを避ける。
        private void FitReturnPanels()
        {
            if(content==null||content.name!="ReturnContents")return;
            var stats=content.transform.Find("HomeStats")?.GetComponent<Text>();
            var root=(RectTransform)content.transform;
            void Fit(string name,float y,float height,Text label,float inset)
            {
                var face=content.transform.Find(name) as RectTransform;if(face==null)return;
                float left=-880,right=880;
                foreach(var button in menuExtras?.Invoke()??System.Array.Empty<Button>()){
                    if(button==null||!button.gameObject.activeInHierarchy)continue;
                    var corners=new Vector3[4];((RectTransform)button.transform).GetWorldCorners(corners);var points=corners.Select(root.InverseTransformPoint).ToArray();
                    if(points.Min(v=>v.y)>=y+height/2||points.Max(v=>v.y)<=y-height/2)continue;
                    float min=points.Min(v=>v.x),max=points.Max(v=>v.x);if((min+max)/2<0)left=Mathf.Max(left,max+16);else right=Mathf.Min(right,min-16);
                }
                if(right-left<=inset)return;
                face.anchoredPosition=new Vector2((left+right)/2,y);face.sizeDelta=new Vector2(right-left,height);
                label.rectTransform.anchoredPosition=new Vector2((left+right)/2,label.rectTransform.anchoredPosition.y);label.rectTransform.sizeDelta=new Vector2(right-left-inset,label.rectTransform.sizeDelta.y);
            }
            Fit("ReturnHeader",450,120,content.transform.Find("Title").GetComponent<Text>(),80);
            if(stats==null){var title=content.transform.Find("Title").GetComponent<Text>();title.resizeTextForBestFit=true;title.resizeTextMinSize=22;title.resizeTextMaxSize=36;return;}
            // 書体による行高の差を吸収し、保存済み案内の3行目も一覧の上端までに収める。
            float summaryHeight=Mathf.Clamp(Mathf.Ceil(stats.preferredHeight)+24,110,140);
            float summaryY=325-summaryHeight/2;
            stats.resizeTextForBestFit=true;stats.resizeTextMinSize=22;stats.resizeTextMaxSize=26;
            stats.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,summaryHeight-20);
            stats.rectTransform.anchoredPosition=new Vector2(stats.rectTransform.anchoredPosition.x,summaryY);
            Fit("ReturnSummary",summaryY,summaryHeight,stats,140);
        }
        private void LateUpdate(){FitReferenceLayout();FitExplorationSavedRows();FitSavedDeckReadingSurface();FitToolbarTitle();FitReturnPanels();FitRecipeReading();RefreshReadonlyLayout();if(CanOperateView)menu?.Tick();RefreshShopGuide();RefreshExplorationDeckGuide();RefreshOutsideDepartureGuide();}
        private void OnDisable(){dungeonSelectionIndex=int.MinValue;if(activeDialog!=null){activeDialog.Abort();activeDialog=null;}if(ensureManagedVisible!=null){ManagementContext?.NotifyHidden();ManagementContext=null;StopMenu();}else{SaveMenuFocus();menu?.Suspend();}}
        private void OnDestroy(){ManagementContext?.NotifyHidden();ManagementContext=null;if(activeDialog!=null){activeDialog.Abort();activeDialog=null;}menu?.Dispose();ensureManagedVisible=hideManaged=null;dialogs=null;menuExtras=null;resolveOwned=null;resolveReturnIcon=null;}
        public void FocusMenuControl(string name){if(CanOperateView)FocusCurrentContent(name);}
        private void FocusCurrentContent(string name)
        {
            if(this==null||content==null||ensureManagedVisible!=null&&ManagementContext?.IsCurrent!=true)return;
            var target=content.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name==name&&b.IsInteractable());
            if(target!=null)UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(target.gameObject);
        }
        private bool SameDialogParent(GameObject parent,Olca.Presentation.Management.ManagedScreenContext context)=>this!=null&&gameObject.activeInHierarchy&&content==parent&&parent!=null&&(context==null?ensureManagedVisible==null:ReferenceEquals(ManagementContext,context)&&context.IsCurrent);
        private bool StartDialog(Olca.Presentation.Management.ReturnDialog dialog,GameObject parent,bool cover)
        {
            if(HasMenuModal||!CanOperateView){if(dialog!=null){if(Application.isPlaying)Destroy(dialog.gameObject);else DestroyImmediate(dialog.gameObject);}return false;}
            var captured=ManagementContext;activeDialog=dialog;dialog.Terminated+=()=>{if(ReferenceEquals(activeDialog,dialog))activeDialog=null;};SaveMenuFocus();menu?.Suspend();
            if(dialog.Open(parent,dialogs,captured,()=>SameDialogParent(parent,captured),cover)){Canvas.ForceUpdateCanvases();if(dialog is Olca.Presentation.Management.ReadOnlyDetailsDialog reading)reading.RefreshLayout();return true;}
            activeDialog=null;return false;
        }
        public static string FormatDepartureDeckDisplay(string name,int count,string error=null)
        {return "攻略用デッキ（探索用30枚とは別）\n"+name+" / "+count+"枚"+(error==null?"":" / 使用不可: "+error);}
        private void RefreshOutsideDepartureGuide()
        {
            if(outsideDepartureGuide==null&&outsideCostGuide==null)return;
            string guide=Olca.Presentation.Management.GameplayPauseView.InputGuideText(Olca.Unity.UnityInputProvider.ActiveGamepadProfile,Olca.Unity.InputGuideActivity.Current==Olca.Unity.InputGuideDevice.Gamepad);
            if(outsideDepartureGuide!=null){outsideDepartureGuide.gameObject.SetActive(CanOperateView&&!HasMenuModal);outsideDepartureGuide.text=guide;}
            if(outsideCostGuide!=null&&outsideCostDialog!=null)outsideCostGuide.text=guide;
        }
        public static string FormatDepartureCost(DepartureCostData cost)
        {cost.Validate();return "クリア時の費用: 通貨 "+cost.Currency+(cost.Items.Length==0?" / アイテムなし":" / "+string.Join(" / ",cost.Items.Select(v=>v.Name+" × "+v.Count)));}
        public bool ConfirmDepartureCost(DepartureTermsData terms,string dungeonName,Func<OutsideInventoryData> inventory,Action<DepartureTermsData> accept,Action cancel,Action ended,string departureDeck=null)
        {
            if(HasMenuModal||!CanOperateView)return false;var frozen=terms.Copy();frozen.Validate();var parent=content;var captured=ManagementContext;bool enough=frozen.Cost.CanAfford(inventory(),out var shortage);
            var dialog=Olca.Presentation.Management.ConfirmationDialog.Create(transform,font,new Olca.Presentation.Management.ConfirmationContent{RootName="DepartureCostDialog",NaturalJapanese=true,Title="出撃費用の確認",Subject=dungeonName+(departureDeck==null?"":"\n"+departureDeck),StatusName="DepartureCostStatus",Status=shortage??"出撃時には消費しません",Message=FormatDepartureCost(frozen.Cost)+"\n\nクリア時に報酬とまとめて保存します。\n敗北・撤退では消費しません。",ConfirmName="ConfirmDepartureCost",ConfirmLabel="この費用で出撃",CancelName="CancelDepartureCost",CancelLabel="戻る",ConfirmEnabled=enough});
            if(departureDeck!=null){
                var body=dialog.transform.Find("ConfirmationContents");var message=body.Find("ConfirmationMessage").GetComponent<Text>();message.fontSize=24;message.rectTransform.sizeDelta=new Vector2(1700,170);
                outsideCostDialog=dialog;outsideCostGuide=new Olca.Presentation.Management.ReturnDialogWidgets(body,DepartureMenuFont,true).Text("OutsideDepartureCostGuide","",0,-210,1700,40,20);outsideCostGuide.color=new Color(.88f,.97f,1f);RefreshOutsideDepartureGuide();
            }
            dialog.CanConfirm=()=>{if(!SameDialogParent(parent,captured))return false;bool ok=frozen.Cost.CanAfford(inventory(),out var error);var label=dialog.GetComponentsInChildren<Text>(true).FirstOrDefault(v=>v.name=="DepartureCostStatus");if(label!=null)label.text=error??"出撃時には消費しません";return ok;};
            dialog.Terminated+=()=>ended?.Invoke();dialog.Completed+=accepted=>{if(!SameDialogParent(parent,captured))return;if(accepted)accept?.Invoke(frozen.Copy());else{cancel?.Invoke();FocusCurrentContent("ConfirmDungeonSelection");}};
            return StartDialog(dialog,parent,true);
        }
        private void OpenDiscard(Action<bool> close,Action resume)
        {
            if(HasMenuModal||!CanOperateView)return;var parent=content;var captured=ManagementContext;var dialog=Olca.Presentation.Management.ConfirmationDialog.Create(transform,font,new Olca.Presentation.Management.ConfirmationContent{RootName="DepartureDiscardContentsDialog",NaturalJapanese=true,BodyName="DepartureDiscardContents",TitleName="DepartureTitle",Title=explorationDeckLibrary?"探索デッキを編成":"所持から出撃デッキを編成",MessageName="DiscardDepartureHelp",Message=explorationDeckLibrary?"未確定の編成を破棄して探索デッキ一覧へ戻りますか？":"未確定の編成を破棄して帰還画面へ戻りますか？",ConfirmName="DiscardDepartureDraft",ConfirmLabel="変更を破棄",CancelName="KeepEditingDeparture",CancelLabel="編集に戻る"});
            dialog.Completed+=discard=>{if(!SameDialogParent(parent,captured))return;if(discard)close?.Invoke(true);else{resume?.Invoke();FocusCurrentContent("CloseOwnedDeparture");}};StartDialog(dialog,parent,true);
        }
        private void OpenDelete(ClearReturnProfile profile,string error,bool pending,string deleting,Action confirmDelete,Action cancelDelete)
        {
            if(HasMenuModal||!CanOperateView)return;var parent=content;var captured=ManagementContext;var target=(profile.SavedDecks??new SavedDepartureDeck[0]).SingleOrDefault(d=>d.Id==deleting);
            var dialog=Olca.Presentation.Management.ConfirmationDialog.Create(transform,font,new Olca.Presentation.Management.ConfirmationContent{RootName="SavedDeckConfirmationContentsDialog",NaturalJapanese=true,BodyName="SavedDeckConfirmationContents",TitleName="SavedDeckTitle",Title=explorationDeckLibrary?"探索用の保存デッキ":"保存デッキ・装備",StatusName="SavedDeckError",Status=error,SubjectName="DeleteDeckName",Subject=target?.Name??"",MessageName="DeleteDeckWarning",Message="このデッキを削除しますか？\n所持カードは減りません。",ConfirmName="ConfirmDeleteDeck",ConfirmLabel="削除する",CancelName="CancelDeleteDeck",CancelLabel="取消し",ConfirmEnabled=!pending});
            dialog.Completed+=accepted=>{if(!SameDialogParent(parent,captured))return;if(accepted)confirmDelete?.Invoke();else{cancelDelete?.Invoke();FocusCurrentContent("DeleteDeck_"+deleting);}};StartDialog(dialog,parent,true);
        }
        private void OpenCardDetails(Card card,string returnFocus)
        {
            if(card==null)return;OpenReadonlyText("カードの詳細",CollectionDisplay.PerformanceText(card),returnFocus,card);
        }
        private void OpenReadonlyText(string titleText,string value,string returnFocus,Card card=null)
        {
            if(content==null||HasMenuModal||!CanOperateView)return;var parent=content;var captured=ManagementContext;var back=menuBackSource;
            var dialog=Olca.Presentation.Management.ReadOnlyDetailsDialog.Create(transform,font,titleText,value,parent.name=="CardCollectionContents"||parent.name=="RecipeResultDetails",card,NaturalManagementText);
            dialog.Closed+=()=>{if(!SameDialogParent(parent,captured))return;SetMenu(parent.transform,back,returnFocus,true);FocusCurrentContent(returnFocus);};StartDialog(dialog,parent,false);
        }
        private void CollectionContent(string name)
        {
            BeginRender();
            if(content!=null){content.SetActive(false);if(Application.isPlaying)Destroy(content);else DestroyImmediate(content);}
            content=new GameObject(name,typeof(RectTransform));content.transform.SetParent(transform,false);
            var rect=(RectTransform)content.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;gameObject.SetActive(true);UseReferenceLayout();
        }
        private void CollectionFocus(string name,bool force=true)=>SetMenu(content.transform,collectionBackAction,name,force,resetMissing:true);
        private void CollectionIcon(string name,Card card,float x,float y,float size,Func<Card,Sprite> icon)
        {
            var sprite=icon?.Invoke(card);if(sprite==null)return;
            var obj=new GameObject(name,typeof(RectTransform),typeof(Image));obj.transform.SetParent(content.transform,false);
            var image=obj.GetComponent<Image>();image.sprite=sprite;image.preserveAspect=true;image.raycastTarget=false;
            var rect=(RectTransform)obj.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.anchoredPosition=new Vector2(x,y);rect.sizeDelta=new Vector2(size,size);
        }
        public void RenderCollection(string[] cards,CollectionRecipeRow[] recipes,bool pending,string error,Action close,Action retrySave,Func<Card,Sprite> icon=null,string focus=null,IReadOnlyList<Card> cardDetails=null)
        {
            bool updating=isActiveAndEnabled&&content!=null&&content.activeInHierarchy&&content.name=="CardCollectionContents";
            BeginRender();
            CollectionContent("CardCollectionContents");collectionBackAction=pending?null:close;
            CommerceFace("CollectionHeader",0,405,1760,170);
            Text("CollectionTitle","カード図鑑",0,455,1500,70,36);
            var status=Text("CollectionStatus",error??"永続入手で登録。融合の公開履歴はカード入手と別に保存します。",0,360,1700,80,24);
            AddTrailingTextDetails(status,"CollectionStatusDetails","図鑑のメッセージ");
            Button("CardCollectionTab","カード",-420,265,750,60,()=>{recipesTab=false;collectionPage=0;RenderCollection(cards,recipes,pending,error,close,retrySave,icon,"CardCollectionTab",cardDetails);});
            Button("RecipeCollectionTab","融合レシピ",420,265,750,60,()=>{recipesTab=true;collectionPage=0;RenderCollection(cards,recipes,pending,error,close,retrySave,icon,"RecipeCollectionTab",cardDetails);});
            int count=recipesTab?recipes.Length:cards.Length;const int perPage=4;int pages=Math.Max(1,(count+perPage-1)/perPage);collectionPage=Math.Min(collectionPage,pages-1);
            // 選択カテゴリは移動中のフォーカスと分離し、ページ内の行は同じ左端で読む。
            var tabMark=new GameObject("CollectionActiveTab",typeof(RectTransform),typeof(Image));tabMark.transform.SetParent(content.transform,false);var mark=tabMark.GetComponent<Image>();mark.color=UiLook.Edge;mark.raycastTarget=false;var mr=(RectTransform)tabMark.transform;mr.anchorMin=mr.anchorMax=new Vector2(.5f,.5f);mr.anchoredPosition=new Vector2(recipesTab?420:-420,228);mr.sizeDelta=new Vector2(730,4);
            int shown=Math.Min(perPage,Math.Max(0,count-collectionPage*perPage));float top=shown==0?165:215,bottom=shown==0?-65:155-(shown-1)*110-60;CommerceFace("CollectionReading",0,(top+bottom)/2,1760,top-bottom);
            if(count==0)Text("CollectionEmpty",recipesTab?"レシピはありません。":"カードはありません。",0,45,1500,160,30);
            void RowText(string value,int row,int index,float y){
                var label=Text("CollectionRow_"+row,value,-100,y,1300,100,25);
                label.alignment=TextAnchor.MiddleLeft;
                AddTrailingTextDetails(label,"CollectionRow_"+index+"Details","図鑑の情報");
            }
            for(int n=0;n<perPage&&collectionPage*perPage+n<count;n++){
                int index=collectionPage*perPage+n;float y=155-n*110;
                if(!recipesTab){RowText(cards[index],n,index,y);if(cardDetails!=null&&index<cardDetails.Count&&cardDetails[index]!=null){var known=cardDetails[index];CollectionIcon("CollectionCardIcon_"+index,known,-805,y,70,icon);Button("CollectionCardDetails_"+index,"詳細",740,y,260,70,()=>OpenCardDetails(known,"CollectionCardDetails_"+index));}continue;}
                var row=recipes[index];var result=row.Result;
                RowText(row.Text,n,index,y);
                if(result!=null){
                    CollectionIcon("RecipeResultIcon_"+index,result,-805,y,70,icon);
                    Button("RecipeDetails_"+index,"結果の性能",740,y,260,70,()=>{
                        CollectionContent("RecipeResultDetails");
                        CommerceFace("RecipeDetailsHeader",0,435,1760,130);CommerceFace("RecipeDetailsReading",0,70,1760,590);
                        Text("RecipeDetailsTitle","融合結果の性能",0,430,1500,80,36);
                        CollectionIcon("RecipeDetailIcon",result,-785,435,80,icon);
                        var performance=Text("RecipePerformance",row.Performance,0,100,1600,500,30);
                        performance.alignment=TextAnchor.UpperLeft;
                        AddTrailingTextDetails(performance,"RecipePerformanceDetails","レシピの性能");
                        Text("RecipeKnowledgeNotice","レシピの公開情報です。カード本体の入手済み登録とは別です。",0,-250,1650,80,24);FitRecipeReading();
                        Action back=()=>RenderCollection(cards,recipes,pending,error,close,retrySave,icon,"RecipeDetails_"+index,cardDetails);
                        collectionBackAction=back;Button("CloseRecipeDetails","レシピへ戻る（Esc）",0,-430,850,75,back);CollectionFocus("CloseRecipeDetails");
                    });
                }
            }
            void ChangeCollectionPage(int direction){
                int next=Math.Max(0,Math.Min(pages-1,collectionPage+direction));if(next==collectionPage)return;
                collectionPage=next;string preferred=direction>0?(next+1<pages?"NextCollectionPage":"PreviousCollectionPage"):(next>0?"PreviousCollectionPage":"NextCollectionPage");
                RenderCollection(cards,recipes,pending,error,close,retrySave,icon,preferred,cardDetails);
            }
            Button("PreviousCollectionPage","前へ",-430,-330,500,60,()=>ChangeCollectionPage(-1)).interactable=collectionPage>0;
            Button("NextCollectionPage","次へ",430,-330,500,60,()=>ChangeCollectionPage(1)).interactable=collectionPage+1<pages;
            Text("CollectionPage",$"{collectionPage+1}/{pages}",0,-330,220,60,24);
            Button("CloseCardCollection","戻る",0,-440,850,75,close).interactable=!pending;
            if(pending||error!=null)Button("RetryCardCollection","図鑑の保存を再試行",0,-510,850,50,retrySave);
            CollectionFocus(focus??(recipesTab?"RecipeCollectionTab":"CardCollectionTab"),force:focus!=null||!updating);
        }
        // 商品/帰還の一画面だけに適用し、他画面はStopMenuで既存面へ戻す。
        private void CommerceSurface(){var image=GetComponent<Image>();if(image!=null)image.color=new Color(.025f,.075f,.10f,.985f);}
        private Image CommerceFace(string name,float x,float y,float width,float height,bool dark=false)
        {
            var obj=new GameObject(name,typeof(RectTransform),typeof(Image));obj.transform.SetParent(content.transform,false);var image=obj.GetComponent<Image>();image.sprite=Resources.Load<Sprite>(dark?"OlcaUI/description":"OlcaUI/window");image.type=Image.Type.Sliced;image.color=Color.white;image.raycastTarget=false;var rect=(RectTransform)obj.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.anchoredPosition=new Vector2(x,y);rect.sizeDelta=new Vector2(width,height);return image;
        }
        private Card ResolveReturnCard(ReturnCardData candidate) => resolveOwned?.Invoke(new OwnedCardCount{Id=candidate.Id,Name=candidate.Name,Rarity=candidate.Rarity,Level=candidate.Level,DefinitionHash=candidate.ValueHash,Count=1});
        private static string ReturnCardDisplayName(ReturnCardData candidate,Card resolved)
        {
            // 旧hash欠損は推定せず、保存済みメタデータと実体がすべて一致した場合だけ表示名を借用する。
            if(candidate.ValueHash==null||resolved==null||candidate.Id!=resolved.Id||candidate.Name!=resolved.Name||candidate.Level!=resolved.ExceedLevel||candidate.Rarity!=resolved.Rarity||candidate.ValueHash!=CollectionDisplay.DefinitionHash(resolved))return candidate.Name;
            return Olca.Presentation.CustomScreen.CustomDisplay.CardDisplayName(resolved);
        }

        public void Render(ClearReturnProfile profile, ClearReturnData flow, bool blocked, string error, bool collectionOnly = false, string dungeonName = null)
        {
            BeginRender();
            collectionBackAction=null;
            if (lastRun != flow?.RunId || lastStage != flow?.Stage) page = 0;
            lastRun = flow?.RunId; lastStage = flow?.Stage;
            if (content != null) { content.SetActive(false); if (UnityEngine.Application.isPlaying) Destroy(content); else DestroyImmediate(content); }
            content = new GameObject("ReturnContents", typeof(RectTransform)); content.transform.SetParent(transform, false);
            UseReferenceLayout();
            gameObject.SetActive(true); profile = profile ?? new ClearReturnProfile();
            bool settlementPending=blocked&&flow?.Stage==ClearReturnStage.Awarded&&(profile.Flow?.RunId!=flow.RunId||profile.Flow.Stage==ClearReturnStage.Choosing);
            float homeFooterY=-420,homeAuxY=-493,homePageY=-340;
            bool resultReading=!collectionOnly&&(flow?.Stage==ClearReturnStage.Choosing||flow?.Stage==ClearReturnStage.Awarded);
            CommerceSurface();CommerceFace("ReturnHeader",0,450,1760,120,true);CommerceFace("ReturnBody",0,-30,1760,700,resultReading);
            var heading=Text("Title", blocked && flow != null && flow.Outcome != RunReturnOutcome.Cleared ? "敗北・撤退の帰還を保存できません" : collectionOnly ? "所持カード・成長" : flow == null ? "進行データの確認" : flow.Stage == ClearReturnStage.Choosing ? "持ち帰りカードを選択" :
                flow.Stage == ClearReturnStage.Awarded ? (settlementPending?"クリア結果は未確定です":"持ち帰り・経験値を反映しました") :
                flow.Outcome == RunReturnOutcome.Defeated ? "敗北して帰還しました" : flow.Outcome == RunReturnOutcome.Retreated ? "撤退して帰還しました" : "帰還しました", 0, 455, 1680, 80, 36);heading.color=Color.white;
            var status=Text("ReturnStatus",error??"",0,355,1680,60,24);status.color=Color.white;AddTrailingTextDetails(status,"ReturnStatusDetails","保存のメッセージ");
            if (flow == null && !collectionOnly) {
                Text("ReturnHelp", "進行データを確認できるまで、既存の保存を変更せず停止します。", 0, 100, 1700, 120, 28);
            } else if (!collectionOnly && flow.Stage == ClearReturnStage.Choosing) {
                var rules=Text("SelectionRules", $"最大3枚・同じカード1枚まで・★★★不可　選択 {flow.Selected.Length}/3\n選ばなかったカードは失います。経験値予定 +{flow.ExperienceAward}"+(flow.Terms==null?"":"\n"+FormatDepartureCost(flow.Terms.Cost)), 0, 260, 1740, 110, 25);AddOverflowTextDetails(rules,"持ち帰り条件・費用");
                int pages = Math.Max(1, (flow.Candidates.Length + PageSize - 1) / PageSize); page = Math.Min(page, pages - 1);
                for (int row = 0; row < PageSize && page * PageSize + row < flow.Candidates.Length; row++) {
                    int index = page * PageSize + row; var card = flow.Candidates[index];
                    bool selected = flow.Selected.Contains(index);
                    string level = new string('★', (int)card.Level);
                    var b = Button("CarryCard_" + index, (selected ? "［選択中］ " : "［選択］ ") + ReturnCardDisplayName(card,ResolveReturnCard(card)) + level +
                        (card.Level == ExceedLevel.Lv3 ? "（持ち帰り不可）" : ""), 0, 180 - row * 59, 1450, 52, () => toggle(index));
                    b.interactable = !blocked && card.Level != ExceedLevel.Lv3;
                }
                if (flow.Candidates.Length == 0) Text("NoCarryCards", "持ち帰れる獲得カードはありません。0枚で確定できます。", 0, 100, 1700, 90, 28);
                Pages(profile, flow, blocked, error, pages);
                Button("ConfirmCarryHome", $"{flow.Selected.Length}枚で確定・経験値反映", 0, -420, 900, 75, confirm).interactable = !blocked;
            } else if (!collectionOnly && flow.Stage == ClearReturnStage.Awarded) {
                var experience=Text("AwardSummary",$"経験値 +{flow.ExperienceAward}"+(settlementPending?"（未確定）":"（反映済み）")+$"\nLv {profile.Level} / 総経験値 {profile.Experience}",-425,235,760,145,30);experience.lineSpacing=1.25f;
                var tokens=Text("AwardTokens",$"超過変換 +{flow.TokenAward} トークン\n所持トークン {profile.Tokens}"+(flow.Terms==null?"":(settlementPending?"\n費用（未確定）: 通貨 ":"\n費用支払済み: 通貨 ")+flow.Terms.Cost.Currency+" / アイテム "+flow.Terms.Cost.Items.Length+"シュルイ"),425,235,760,145,26);tokens.lineSpacing=1.1f;AddTrailingTextDetails(tokens,"AwardTokensDetails","トークンと費用");
                var carryHeading=Text("AwardCardsHeading",settlementPending?"持ち帰り（未確定）":"持ち帰り確定",0,130,1600,44,24);carryHeading.alignment=TextAnchor.MiddleLeft;
                int rows=Mathf.Max(1,flow.Selected.Length);
                if(flow.Selected.Length==0)Text("AwardCards","0枚",0,60,1600,64,30).alignment=TextAnchor.MiddleLeft;
                for(int row=0;row<flow.Selected.Length;row++){
                    var candidate=flow.Candidates[flow.Selected[row]];float y=60-row*80;
                    var card=ResolveReturnCard(candidate);
                    var label=Text(row==0?"AwardCards":"AwardCard_"+row,ReturnCardDisplayName(candidate,card)+new string('★',(int)candidate.Level),50,y,1500,64,30);label.alignment=TextAnchor.MiddleLeft;label.resizeTextForBestFit=true;label.resizeTextMinSize=22;label.resizeTextMaxSize=30;
                    var sprite=card==null?null:resolveReturnIcon?.Invoke(card);
                    if(sprite!=null)CollectionIcon("ReturnCardIcon_"+row,card,-780,y,64,_=>sprite);else Text("ReturnCardIndex_"+row,(row+1).ToString(),-780,y,64,64,24);
                }
                float statsY=-115-(rows-1)*80;var body=(RectTransform)content.transform.Find("ReturnBody");float bodyHeight=Mathf.Min(700,540+(rows-1)*80);body.sizeDelta=new Vector2(1760,bodyHeight);body.anchoredPosition=new Vector2(0,320-bodyHeight/2);
                var outsideReturn=flow.OutsideRetry?.Build(flow.RunId,flow.NewLevel,flow.Settings)??flow.OutsideEnd?.Build(flow.RunId,flow.NewLevel,flow.Settings);var stats=Text("ReturnStats",$"帰還後：HP {outsideReturn?.Player.Hp??flow.ReturnedMaxHp}/{flow.ReturnedMaxHp} / 攻撃 {flow.ReturnedAttack}\n"+(outsideReturn==null?"帰還を確定すると、攻略中の状態を解除して全回復します。":flow.OutsideRetry!=null?"ニュウジョウマエのHP・ジョウタイへモドシ、セイチョウブンのみカサンします。":"HP・ドクはシュウリョウジからヒキツギ、セイチョウブンのみカサンします。"),0,statsY,1640,120,26);stats.lineSpacing=1.2f;
                Button("ConfirmReturn","帰還を確定",0,Mathf.Max(-420,-280-(rows-1)*80),900,75,finish).interactable=!blocked;
            } else {
                if(profile.Owned.Length<=4){
                    float bottom=profile.Owned.Length==0?10:120-(profile.Owned.Length-1)*56-60;
                    var body=(RectTransform)content.transform.Find("ReturnBody");body.sizeDelta=new Vector2(1760,320-bottom);body.anchoredPosition=new Vector2(0,(320+bottom)/2);
                    homePageY=bottom-55;homeFooterY=homePageY-100;homeAuxY=homeFooterY-85;
                }
                var listBody=(RectTransform)content.transform.Find("ReturnBody");float listBottom=listBody.anchoredPosition.y-listBody.sizeDelta.y/2;listBody.sizeDelta=new Vector2(1760,185-listBottom);listBody.anchoredPosition=new Vector2(0,(185+listBottom)/2);
                CommerceFace("ReturnSummary",0,270,1760,110);
                var homeStats=Text("HomeStats", collectionOnly ? $"Lv {profile.Level}　総経験値 {profile.Experience}　トークン {profile.Tokens}\n所持カードは攻略中に消費・減少しません。" : $"Lv {profile.Level}　総経験値 {profile.Experience}　トークン {profile.Tokens}\nHP {profile.ReturnedHp}/{flow.ReturnedMaxHp}　攻撃 {flow.ReturnedAttack}{(flow.Outcome == RunReturnOutcome.Cleared ? "\nカード・経験値は保存済みです。" : "")}", 0, 270, 1620, 90, 26);homeStats.alignment=TextAnchor.MiddleLeft;
                int pages = Math.Max(1, (profile.Owned.Length + PageSize - 1) / PageSize); page = Math.Min(page, pages - 1);
                Text("OwnedTitle","永続所持カード",-135,155,1150,40,24).alignment=TextAnchor.MiddleLeft;Text("OwnedQuantityHeading","枚数",565,155,170,32,22);
                for (int row = 0; row < PageSize && page * PageSize + row < profile.Owned.Length; row++) {
                    var card = profile.Owned[page * PageSize + row];
                    float y=120-row*56;int index=page*PageSize+row;var detail=resolveOwned?.Invoke(card);
                    var name=Text("OwnedCard_"+row,OwnedDefinition.DisplayName(card),-135,y,1150,50,28);name.alignment=TextAnchor.MiddleLeft;name.resizeTextForBestFit=true;name.resizeTextMinSize=20;name.resizeTextMaxSize=28;
                    Text("OwnedCardCount_"+row,$"{card.Count}/4枚",565,y,170,50,26);
                    var sprite=detail==null?null:resolveReturnIcon?.Invoke(detail);if(sprite!=null)CollectionIcon("OwnedCardIcon_"+row,detail,-800,y,44,_=>sprite);else Text("OwnedCardIndex_"+row,(index+1).ToString(),-800,y,44,50,22);
                    var divider=new GameObject("OwnedRowDivider_"+row,typeof(RectTransform),typeof(Image));divider.transform.SetParent(content.transform,false);var line=(RectTransform)divider.transform;line.anchorMin=line.anchorMax=new Vector2(.5f,.5f);line.anchoredPosition=new Vector2(0,y-28);line.sizeDelta=new Vector2(1640,1);divider.GetComponent<Image>().color=new Color(.17f,.5f,.58f,.2f);divider.GetComponent<Image>().raycastTarget=false;
                    Button("OwnedCardDetails_"+index,"詳細",780,y,180,44,()=>OpenCardDetails(detail,"OwnedCardDetails_"+index)).interactable=detail!=null&&!blocked;
                }
                if (profile.Owned.Length == 0) Text("NoOwnedCards", "永続所持カードはまだありません。", 0, 80, 1500, 80, 28);
                Pages(profile, flow, blocked, error, pages, collectionOnly,dungeonName,homePageY,profile.Owned.Length<=4);
                if (collectionOnly) Button("CloseOwnedCards", "戻る", 0, homeFooterY, 900, 75, closeCollection);
                else {
                    if (editOwnedDeparture != null) Button("EditOwnedDeparture", "所持カードで出撃デッキを編成", -440, homeFooterY, 820, 75, editOwnedDeparture).interactable = !blocked;
                    if (depart != null) Button("NextDeparture", (dungeonName==null?"":dungeonName+"へ\n")+(profile.EquippedDeckId==null?"既存デッキで再出撃":"装備デッキで再出撃"), 440, homeFooterY, 820, 75, depart).interactable = !blocked;
                }
            }
            if(!collectionOnly&&flow?.Stage==ClearReturnStage.Returned&&savedDeckMenu!=null&&!blocked&&error==null)Button("SavedDeckMenu","保存デッキ・装備",-645,homeAuxY,410,58,savedDeckMenu);
            if(!collectionOnly&&flow?.Stage==ClearReturnStage.Returned&&selectDungeon!=null&&!blocked&&error==null)Button("SelectDungeon","ダンジョンを選択",645,homeAuxY,410,58,selectDungeon);
            if(!collectionOnly&&flow?.Stage==ClearReturnStage.Returned&&selectStyle!=null&&!blocked&&error==null)Button("SelectDepartureStyle","出撃スタイル",-215,homeAuxY,410,58,selectStyle);
            if(!collectionOnly&&flow?.Stage==ClearReturnStage.Returned&&openExchange!=null&&!blocked&&error==null)Button("OpenTokenExchange","トークン交換所",215,homeAuxY,410,58,openExchange);
            if (blocked || error != null) Button("RetryClearReturn", "保存・読込を再試行", 0, homeAuxY, 800, 58, retry);
            // 結果の読取り面だけを暗い水鏡と明色文字へ揃える。操作部・カード絵・保存処理は変えない。
            if(resultReading)foreach(var label in content.GetComponentsInChildren<Text>())if(label.GetComponentInParent<Button>()==null)label.color=new Color(.88f,.97f,1f,1f);
            SetMenu(content.transform,collectionOnly?closeCollection:null,collectionOnly?"CloseOwnedCards":"SavedDeckMenu");FitReturnPanels();
        }
        public static string FormatDungeonInformation(DungeonDeparturePreview info)
        {
            if(info==null)throw new ArgumentNullException(nameof(info));
            string Element(ElementType value) => Olca.Presentation.CustomScreen.CustomDisplay.ElementName(value);
            string Terrain(PanelType value) => value==PanelType.Normal?"ノーマル":value==PanelType.Grass?"クサムラ":value==PanelType.Ice?"コオリ":value==PanelType.Magma?"マグマ":value==PanelType.Cracked?"ヒビ":value==PanelType.Hole?"アナ":"？？？";
            return "テキゾクセイ: "+(info.EnemyElements.Count==0?"情報なし":string.Join(" / ",System.Linq.Enumerable.Select(info.EnemyElements,Element)))+
                "　チケイ: "+(info.TerrainTypes.Count==0?"情報なし":string.Join(" / ",System.Linq.Enumerable.Select(info.TerrainTypes,Terrain)));
        }
        private int dungeonPage;
        private int dungeonSelectionIndex=int.MinValue;
        private bool dungeonSelectionValid;
        // 一覧行の文字だけを枠の内側へ収め、ボタン外形と入力領域を変えない。
        private static void InsetChoiceLabel(Button button)
        {
            var label=button.GetComponentInChildren<UnityEngine.UI.Text>();
            label.rectTransform.sizeDelta=((RectTransform)button.transform).sizeDelta-new Vector2(64,12);
        }

        private static bool NeedsTextDetails(UnityEngine.UI.Text label)
        {
            if(label.font==null||string.IsNullOrEmpty(label.text))return false;
            using(var generator=new TextGenerator()){
                generator.Populate(label.text,label.GetGenerationSettings(label.rectTransform.rect.size));
                return generator.characterCountVisible<label.text.TrimEnd('\r','\n').Length;
            }
        }
        private Button TextDetailsButton(string name,string value,string title,float x,float y,float width,float height)
        {
            var owner=content;
            return Button(name,NaturalManagementText?"全文":"ゼンブン",x,y,width,height,()=>{
                if(this==null||owner==null||content!=owner||!owner.activeInHierarchy||readonlyDetails!=null)return;
                OpenReadonlyText(title,value,name);
            });
        }
        // 固定配置の長文だけ、左端を保って右側に既存の全文入口を置く。
        private void AddTrailingTextDetails(UnityEngine.UI.Text label,string name,string title)
        {
            if(!NeedsTextDetails(label))return;
            var rect=label.rectTransform;var center=(Vector2)content.transform.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
            float right=center.x+rect.rect.width/2;
            rect.sizeDelta-=new Vector2(180,0);rect.anchoredPosition-=new Vector2(90,0);
            TextDetailsButton(name,label.text,title,right-70,center.y,140,50);
        }
        // 短文は従来表示のまま、収まらない説明だけ既存の読取専用詳細へつなぐ。
        private void AddOverflowTextDetails(UnityEngine.UI.Text label,string title,bool reserveAuxiliary=false)
        {
            if(string.IsNullOrEmpty(label.text))return;
            var rect=label.rectTransform;var position=(Vector2)content.transform.InverseTransformPoint(rect.TransformPoint(rect.rect.center));float left=position.x-rect.rect.width/2;
            if(!reserveAuxiliary&&!NeedsTextDetails(label)&&label.preferredWidth<=rect.rect.width-800)return;
            // 長文は右上の補助操作を避け、全文入口も左側の空き領域へ置く。
            rect.sizeDelta-=new Vector2(400,0);rect.anchoredPosition-=new Vector2(200,0);
            if(!NeedsTextDetails(label))return;
            var details=TextDetailsButton(label.name+"Details",label.text,title,left+70,position.y,140,60);
            // 上端伸張の見出しでも画面比率に追従し、左側の全文入口を維持する。
            var rootRect=(RectTransform)content.transform;var detailsRect=(RectTransform)details.transform;
            detailsRect.anchorMin=detailsRect.anchorMax=new Vector2(0,1);
            detailsRect.anchoredPosition=new Vector2(left-rootRect.rect.xMin+70,position.y-rootRect.rect.yMax);
            rect.sizeDelta-=new Vector2(180,0);rect.anchoredPosition+=new Vector2(90,0);
        }
        private void AddOverflowConditionDetails(Button row)
        {
            var label=row.GetComponentInChildren<UnityEngine.UI.Text>();if(!NeedsTextDetails(label))return;
            var details=TextDetailsButton(row.name+"Details",label.text,NaturalManagementText?"解放条件":"カイホウジョウケン",0,0,140,50);
            details.transform.SetParent(row.transform,false);((RectTransform)details.transform).anchoredPosition=new Vector2(((RectTransform)row.transform).rect.width/2-102,0);
            label.rectTransform.sizeDelta-=new Vector2(180,0);label.rectTransform.anchoredPosition-=new Vector2(90,0);
        }

        public void RenderDungeonSelection(string[] names, bool[] unlocked, int selected, Action<int> choose,
            Action confirmDeparture, Action cancelSelection, bool blocked, string error, Action retrySave, Action chooseStyle = null, string styleName = null, Action openTokenExchange = null,
            bool[] cleared = null, string[] unlockConditions = null, string[] descriptions = null, bool startImmediately = true, Action outsideExploration = null, Action explorationDecks = null, string departureDeck = null, Action prepareDepartureDeck = null, bool departureDeckEditable = true,bool retrySaveAvailable = true,string presentationNotice = null)
        {
            if(names==null||unlocked==null||names.Length!=unlocked.Length||
                (cleared!=null&&cleared.Length!=names.Length)||(unlockConditions!=null&&unlockConditions.Length!=names.Length)||(descriptions!=null&&descriptions.Length!=names.Length))
                throw new ArgumentException("ダンジョン一覧の表示情報が一致しません");
            // 初めて開く/選択が変わる時だけ選択先へ。手動ページ移動と費用取消では追い戻さない。
            bool valid=selected>=0&&selected<names.Length&&unlocked[selected];
            bool focusSelection=content==null||content.name!="DungeonSelectionContents"||!gameObject.activeInHierarchy||selected!=dungeonSelectionIndex||valid!=dungeonSelectionValid;
            if(focusSelection)dungeonPage=valid?selected/5:0;
            dungeonSelectionIndex=selected;dungeonSelectionValid=valid;
            BeginRender();
            if (content != null) { content.SetActive(false); if (UnityEngine.Application.isPlaying) Destroy(content); else DestroyImmediate(content); }
            content = new GameObject("DungeonSelectionContents", typeof(RectTransform)); content.transform.SetParent(transform, false);
            UseReferenceLayout();
            gameObject.SetActive(true);CommerceSurface();
            var heading=Text("DungeonSelectionTitle","出撃先を選ぶ",-245,390,1250,60,36);heading.color=Color.white;heading.alignment=TextAnchor.MiddleLeft;
            if(outsideExploration!=null&&!blocked&&error==null)QuietDepartureAction(Button("OutsideExplorationEntry","外界探索",150,390,340,60,outsideExploration));
            if(prepareDepartureDeck!=null){var owner=content;var prepare=QuietPreparationButton(prepareDepartureDeck,owner,departureDeckEditable);prepare.interactable=!blocked&&departureDeckEditable;}
            else if(explorationDecks!=null&&!blocked)QuietDepartureAction(Button("ExplorationDeckEntry","探索デッキ",150,305,340,60,explorationDecks));
            const int rows = 5; int pages = Math.Max(1, (names.Length + rows - 1) / rows); dungeonPage = Math.Min(dungeonPage, pages - 1);
            int shown=Math.Min(rows,Math.Max(0,names.Length-dungeonPage*rows));float bottom=shown>0?208-(shown-1)*95-69:120;bool preview=shown<=3;
            float actionY=Mathf.Max(-400,bottom-(preview?(pages>1?285:245):150)),auxiliaryY=actionY-93,pageY=actionY+115;
            float deckY=0,guideY=0;
            if(departureDeck!=null){float summaryTop=bottom-(preview?135:18);deckY=summaryTop-35;guideY=summaryTop-95;actionY=Mathf.Min(actionY,summaryTop-155);auxiliaryY=actionY-93;pageY=deckY;}
            string info = selected>=0&&selected<names.Length&&unlocked[selected]&&descriptions!=null ? descriptions[selected]?.Replace("テキゾクセイ:","敵属性:").Replace("チケイ:","地形:") : null;
            var help=Text("DungeonSelectionHelp",error??presentationNotice??("スタイル: "+styleName+(!preview&&!string.IsNullOrEmpty(info)?"\n"+info:"")),-245,305,1250,80,25);help.color=Color.white;help.alignment=TextAnchor.MiddleLeft;AddOverflowTextDetails(help,error==null?"出撃の説明":"保存エラー",explorationDecks!=null||prepareDepartureDeck!=null);
            for (int row = 0; row < rows && dungeonPage * rows + row < names.Length; row++) {
                int index = dungeonPage * rows + row;
                string label = unlocked[index]
                    ? (selected==index ? "選択中  " : "")+names[index]+(cleared==null?"":cleared[index]?"　クリア済み":"　未クリア")
                    : "［未解放］ ？？？" + (unlockConditions==null||string.IsNullOrEmpty(unlockConditions[index])?"":"\n解放: "+unlockConditions[index]);
                var button = Button("DungeonChoice_" + index, label, 0, 208 - row * 95, 1450, 78, () => choose(index));
                InsetChoiceLabel(button);var rowLabel=button.GetComponentInChildren<UnityEngine.UI.Text>();rowLabel.supportRichText=false;rowLabel.alignment=TextAnchor.MiddleLeft;
                if(!unlocked[index])AddOverflowConditionDetails(button);
                button.interactable = !blocked && unlocked[index];
                if (selected == index){button.GetComponent<Image>().color = UiLook.Chosen;CustomizationMenuElements.SelectionMarker(button.transform,-710,58);}
            }
            if(names.Length==0)Text("NoDepartureDungeons","登録された行き先はありません。",0,180,1600,100,30);
            // 行き先名は選択行だけに置き、必要な地形/敵情報を静かな説明へまとめる。
            if(preview){var detail=Text("DungeonPreviewInformation",valid?(info??"登録された追加情報はありません。"):"未解放の行き先は条件を確認してください。",0,bottom-72,1450,100,24);detail.color=new Color(.78f,.9f,.95f,1);detail.alignment=TextAnchor.MiddleLeft;detail.supportRichText=false;AddOverflowTextDetails(detail,"行き先の情報");}
            if(pages>1){
            Button("PreviousDungeonPage", "前へ", departureDeck==null?-380:-780, pageY, departureDeck==null?260:240, 60, () => { dungeonPage--; RenderDungeonSelection(names, unlocked, selected, choose, confirmDeparture, cancelSelection, blocked, error, retrySave, chooseStyle, styleName, openTokenExchange, cleared, unlockConditions, descriptions, startImmediately, outsideExploration, explorationDecks, departureDeck, prepareDepartureDeck, departureDeckEditable,retrySaveAvailable,presentationNotice); }).interactable = !blocked && dungeonPage > 0;
            Button("NextDungeonPage", "次へ", departureDeck==null?380:780, pageY, departureDeck==null?260:240, 60, () => { dungeonPage++; RenderDungeonSelection(names, unlocked, selected, choose, confirmDeparture, cancelSelection, blocked, error, retrySave, chooseStyle, styleName, openTokenExchange, cleared, unlockConditions, descriptions, startImmediately, outsideExploration, explorationDecks, departureDeck, prepareDepartureDeck, departureDeckEditable,retrySaveAvailable,presentationNotice); }).interactable = !blocked && dungeonPage + 1 < pages;
            Text("DungeonPage", $"{dungeonPage+1}/{pages}", departureDeck==null?0:780, departureDeck==null?pageY:guideY, 250, 40, 24).color=Color.white;
            }
            if(departureDeck!=null){var deckLabel=Text("OutsideDepartureDeck",departureDeck,0,deckY,pages>1?1200:1700,70,24);deckLabel.color=new Color(.88f,.97f,1f);deckLabel.supportRichText=false;AddTrailingTextDetails(deckLabel,"OutsideDepartureDeckDetails","攻略用デッキ");outsideDepartureGuide=Text("OutsideDepartureGuide","",0,guideY,pages>1?1250:1700,40,20);outsideDepartureGuide.color=new Color(.88f,.97f,1f);}
            Button("ConfirmDungeonSelection", departureDeck!=null?"費用を確認":startImmediately?"この行き先で出撃":"行き先を確定", -430, actionY, 800, 75, confirmDeparture).interactable = !blocked && selected >= 0 && selected < unlocked.Length && unlocked[selected];
            var cancel=Button("CancelDungeonSelection", "変更せず戻る", 430, actionY, 800, 75, cancelSelection);cancel.interactable=!blocked;QuietDepartureAction(cancel);
            if (chooseStyle != null && !blocked && error == null) QuietDepartureAction(Button("SelectDepartureStyle", "スタイルを変更", -430, auxiliaryY, 480, 58, chooseStyle));
            if (openTokenExchange != null && !blocked && error == null) QuietDepartureAction(Button("OpenTokenExchange", "トークン交換所", 430, auxiliaryY, 480, 58, openTokenExchange));
            if (retrySaveAvailable && (error != null || blocked)) Button("RetryDungeonDeparture", "保存・出撃を再試行", 0, auxiliaryY, 850, 58, retrySave);
                    SetMenu(content.transform,blocked?null:cancelSelection,blocked?"RetryDungeonDeparture":"DungeonChoice_"+selected,blocked);RefreshOutsideDepartureGuide();
        }
        private Button QuietPreparationButton(Action open,GameObject owner,bool editable)
        {
            var button=Button("PrepareDungeonDeck",editable?"攻略デッキ20枚":"攻略デッキ（帰還後）",150,305,340,60,()=>{if(editable&&CanOperateView&&content==owner&&owner!=null&&owner.activeInHierarchy)open();});QuietDepartureAction(button);return button;
        }
        private static void QuietDepartureAction(Button button)
        {
            button.GetComponent<Image>().color=new Color(.35f,.55f,.65f,.75f);
            button.GetComponentInChildren<UnityEngine.UI.Text>().color=new Color(.82f,.93f,.98f,1f);
        }
        public void RenderDungeonVisit(string title,string[] names,bool[] enabled,int selected,bool blocked,bool canConfirm,
            Action<int> choose,Action confirmVisit,Action cancelVisit,Action exitVisit,Action pauseVisit,bool canExit=true,
            IReadOnlyList<DungeonVisitOption> details=null,IReadOnlyList<bool> purchased=null,long? balance=null,Func<Card,Sprite> icon=null,bool shop=false)
        {
            BeginRender();
            if(content!=null){content.SetActive(false);if(UnityEngine.Application.isPlaying)Destroy(content);else DestroyImmediate(content);}
            content=new GameObject("DungeonVisitContents",typeof(RectTransform));content.transform.SetParent(transform,false);UseReferenceLayout();gameObject.SetActive(true);CommerceSurface();
            CommerceFace("VisitHeader",-140,430,1480,150,true);
            var titleLabel=Text("VisitTitle",title,-140,balance.HasValue?455:430,1400,66,36);titleLabel.color=Color.white;
            if(balance.HasValue){var value=Text("VisitBalance",$"所持 {balance.Value} 通貨",-140,397,1360,44,26);value.color=Color.white;}
            Button("PauseVisit","ポーズ",780,480,260,60,pauseVisit);
            int visibleRows=Math.Min(shop?3:5,names.Length);float rowHeight=Mathf.Min(176,580f/Mathf.Max(1,visibleRows));float bodyHeight=visibleRows*rowHeight+48,bodyBottom=310-bodyHeight;
            CommerceFace("VisitBody",0,310-bodyHeight/2,1760,bodyHeight);
            float listHeight=shop?visibleRows*rowHeight:580;var listScroll=names.Length>(shop?3:5)?CreateRowScroll("VisitOptionsScroll",1700,listHeight,names.Length*rowHeight,shop?286-listHeight/2:-4):null;
            for(int i=0;i<names.Length;i++){
                int firstChild=content.transform.childCount;int slot=i;float y=286-rowHeight/2-i*rowHeight;var option=details!=null&&i<details.Count?details[i]:null;
                var button=Button("VisitOption_"+i,option==null?(selected==i?"［選択中］ ":"")+names[i]:"",0,y,1660,rowHeight-16,()=>choose(slot));button.interactable=!blocked&&enabled[i];
                if(option!=null){
                    var card=option.Card;bool descriptionVisible=card!=null;float nameHeight=descriptionVisible?Mathf.Min(64,Mathf.Max(44,rowHeight*.38f)):Mathf.Max(40,rowHeight-32);float descriptionHeight=Mathf.Min(52,Mathf.Max(32,rowHeight-40-nameHeight-6));float labelY=descriptionVisible?rowHeight/2-20-nameHeight/2:0;float descriptionY=-rowHeight/2+20+descriptionHeight/2;
                    var label=button.GetComponentInChildren<UnityEngine.UI.Text>();label.text=option.Label;label.alignment=TextAnchor.MiddleLeft;label.fontSize=30;label.resizeTextMaxSize=30;label.rectTransform.sizeDelta=new Vector2(980,nameHeight);label.rectTransform.anchoredPosition=new Vector2(-150,labelY);
                    var price=Text("VisitPrice_"+i,$"{option.Price} 通貨",590,y+labelY,400,nameHeight,30);price.alignment=TextAnchor.MiddleRight;price.resizeTextForBestFit=true;price.resizeTextMinSize=20;price.resizeTextMaxSize=30;
                    string state=purchased!=null&&i<purchased.Count&&purchased[i]?"購入済み":selected==i?"選択中":"";var stateLabel=Text("VisitState_"+i,state,590,y+descriptionY,400,32,22);stateLabel.alignment=TextAnchor.MiddleRight;
                    if(card!=null){if(descriptionVisible){var description=Text("VisitDescription_"+i,card.Description,-150,y+descriptionY,980,descriptionHeight,22);description.alignment=TextAnchor.MiddleLeft;description.resizeTextForBestFit=true;description.resizeTextMinSize=20;description.resizeTextMaxSize=22;}var sprite=icon?.Invoke(card);if(sprite!=null)CollectionIcon("VisitCardIcon_"+i,card,-740,y,Mathf.Min(90,rowHeight-32),_=>sprite);}
                }
                if(listScroll!=null)foreach(var child in content.transform.Cast<Transform>().Skip(firstChild).ToArray()){var rect=(RectTransform)child;var position=rect.anchoredPosition;child.SetParent(listScroll.content,false);rect.anchorMin=rect.anchorMax=new Vector2(.5f,1);rect.anchoredPosition=position-new Vector2(0,286);}
            }
            float footer=Mathf.Max(-440,bodyBottom-210);
            if(shop){
                var option=details!=null&&selected>=0&&selected<details.Count?details[selected]:null;
                string selection=option==null?"商品を選択してください":"選択: "+option.Label;
                var summary=Text("VisitPurchaseSummary",selection,-340,bodyBottom-30,1000,50,24);summary.color=Color.white;summary.resizeTextForBestFit=true;summary.resizeTextMinSize=20;summary.resizeTextMaxSize=24;
                string money=option==null?"":!balance.HasValue?$"価格 {option.Price} 通貨":balance.Value<option.Price?$"通貨が {option.Price-balance.Value} 不足（価格 {option.Price}）":$"価格 {option.Price} / 購入後 {balance.Value-option.Price} 通貨";
                if(option!=null&&balance.HasValue&&balance.Value>=option.Price&&!canConfirm)money+=" / 今は購入不可";
                var purchaseBalance=Text("VisitPurchaseBalance",money,515,bodyBottom-30,630,50,24);purchaseBalance.color=Color.white;purchaseBalance.resizeTextForBestFit=true;purchaseBalance.resizeTextMinSize=20;purchaseBalance.resizeTextMaxSize=24;
                var help=Text("VisitHelp",blocked?"退出保存が未完了です。同じ内容の保存を再試行してください。":"購入確定で支払い・効果を反映。選択取消は購入前のみ。退出時に保存します。",0,bodyBottom-79,1700,34,22);help.color=Color.white;
                shopGuide=Text("VisitOperationGuide","",0,bodyBottom-117,1700,40,20);shopGuide.color=Color.white;shopGuideSelected=selected>=0;shopGuideBlocked=blocked;RefreshShopGuide();
            }else{var help=Text("VisitHelp",blocked?"退出保存を完了するまで操作できません。保存状態の再試行を使ってください。":"選択/取消では効果なし。確定した取引と結果は退出時に保存します。",0,bodyBottom-50,1700,60,24);help.color=Color.white;}
            Button("ConfirmVisit",shop?"購入する":"選択を確定",-560,footer,520,72,confirmVisit).interactable=!blocked&&canConfirm;
            Button("CancelVisit","選択取消",0,footer,520,72,cancelVisit).interactable=!blocked&&selected>=0;
            Button("ExitVisit","退出して保存",560,footer,520,72,exitVisit).interactable=!blocked&&canExit;
            SetMenu(content.transform,blocked?null:selected>=0?cancelVisit:canExit?exitVisit:null,selected>=0?"VisitOption_"+selected:"VisitOption_0",scroll:listScroll,directionScroll:false);
        }

        private ScrollRect CreateRowScroll(string name,float width,float height,float contentHeight,float y)
        {
            var obj=new GameObject(name,typeof(RectTransform),typeof(Image),typeof(RectMask2D),typeof(ScrollRect));obj.transform.SetParent(content.transform,false);var area=(RectTransform)obj.transform;area.anchorMin=area.anchorMax=new Vector2(.5f,.5f);area.anchoredPosition=new Vector2(0,y);area.sizeDelta=new Vector2(width,height);obj.GetComponent<Image>().color=Color.clear;
            var body=new GameObject("Rows",typeof(RectTransform));body.transform.SetParent(area,false);var rows=(RectTransform)body.transform;rows.anchorMin=new Vector2(0,1);rows.anchorMax=Vector2.one;rows.pivot=new Vector2(.5f,1);rows.anchoredPosition=Vector2.zero;rows.sizeDelta=new Vector2(0,contentHeight);
            var scroll=obj.GetComponent<ScrollRect>();scroll.viewport=area;scroll.content=rows;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=40;
            var barObject=new GameObject("Scrollbar",typeof(RectTransform),typeof(Image),typeof(Scrollbar));barObject.transform.SetParent(area,false);var barRect=(RectTransform)barObject.transform;barRect.anchorMin=barRect.anchorMax=new Vector2(1,.5f);barRect.pivot=new Vector2(1,.5f);barRect.sizeDelta=new Vector2(8,height);barRect.anchoredPosition=Vector2.zero;barObject.GetComponent<Image>().color=new Color(.05f,.2f,.25f,.15f);
            var handleObject=new GameObject("Handle",typeof(RectTransform),typeof(Image));handleObject.transform.SetParent(barRect,false);var handle=(RectTransform)handleObject.transform;handle.anchorMin=Vector2.zero;handle.anchorMax=Vector2.one;handle.offsetMin=handle.offsetMax=Vector2.zero;handleObject.GetComponent<Image>().color=new Color(.05f,.25f,.3f,.65f);var bar=barObject.GetComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;bar.handleRect=handle;bar.targetGraphic=handleObject.GetComponent<Image>();bar.navigation=new Navigation{mode=Navigation.Mode.None};scroll.verticalScrollbar=bar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;return scroll;
        }

        // 16:9での余白を保ち、狭い横幅や横長画面でも操作部を画面端から離す。
        private static Button AnchorVisitButton(Button button,Vector2 anchor,Vector2 position)
        {
            var rect=(RectTransform)button.transform;rect.anchorMin=rect.anchorMax=anchor;rect.anchoredPosition=position;return button;
        }
        private static void InsetVisitRow(RectTransform rect,float margin)
        {
            rect.anchorMin=new Vector2(0,rect.anchorMin.y);rect.anchorMax=new Vector2(1,rect.anchorMax.y);
            rect.sizeDelta=new Vector2(-2*margin,rect.sizeDelta.y);rect.anchoredPosition=new Vector2(0,rect.anchoredPosition.y);
        }

        private int removalPage;
        public void RenderVisitRemoval(string title,string[] names,bool[] selected,int needed,long price,bool blocked,bool canConfirm,
            Action<int> choose,Action confirm,Action cancel,Action pause,IReadOnlyList<Card> cards=null,IReadOnlyList<bool> obtained=null,Func<Card,Sprite> icon=null)
        {
            BeginRender();if(content!=null){content.SetActive(false);if(UnityEngine.Application.isPlaying)Destroy(content);else DestroyImmediate(content);}
            content=new GameObject("VisitRemovalContents",typeof(RectTransform));content.transform.SetParent(transform,false);UseReferenceLayout();gameObject.SetActive(true);CommerceSurface();CommerceFace("RemovalHeader",-140,450,1480,120,true);var body=CommerceFace("RemovalBody",0,-4,1760,628);
            Text("RemovalTitle",title,-140,450,1400,80,32).color=Color.white;Button("PauseVisit","ポーズ",780,480,260,60,pause);
            var summary=Text("RemovalSummary",$"削除対象 {System.Array.FindAll(selected,x=>x).Length}/{needed}枚 / 支払 {price} 通貨",0,350,1720,56,26);summary.color=Color.white;
            const int rows=6;int pages=System.Math.Max(1,(names.Length+rows-1)/rows);removalPage=System.Math.Min(removalPage,pages-1);
            // ページ操作は固定し、少数行では明るい面だけを最終行へ合わせる。
            int visibleRows=Mathf.Min(rows,names.Length-removalPage*rows);if(visibleRows<rows){float height=Mathf.Max(1,visibleRows)*96+36;body.rectTransform.sizeDelta=new Vector2(1760,height);body.rectTransform.anchoredPosition=new Vector2(0,310-height/2);}
            for(int row=0;row<rows&&removalPage*rows+row<names.Length;row++){
                int index=removalPage*rows+row;float y=254-row*96;var card=cards!=null&&index<cards.Count?cards[index]:null;
                var button=Button("RemovalCard_"+index,card==null?(selected[index]?"［削除対象］ ":"")+names[index]:"",0,y,1660,88,()=>choose(index));button.interactable=!blocked;
                if(card!=null){var label=button.GetComponentInChildren<UnityEngine.UI.Text>();label.text=card.Name+new string('★',(int)card.ExceedLevel);label.alignment=TextAnchor.MiddleLeft;label.fontSize=28;label.resizeTextMaxSize=28;label.rectTransform.anchoredPosition=new Vector2(-120,14);label.rectTransform.sizeDelta=new Vector2(980,40);
                    var provenance=Text("RemovalOrigin_"+index,obtained!=null&&index<obtained.Count&&obtained[index]?"攻略中取得・持帰り履歴は保持":"持込・永続所持は保持",-120,y-22,980,32,20);provenance.alignment=TextAnchor.MiddleLeft;
                    Text("RemovalCost_"+index,$"コスト {card.GetFinalCost()}",620,y+14,330,36,22).alignment=TextAnchor.MiddleRight;Text("RemovalPower_"+index,$"威力 {CollectionDisplay.PowerText(card)}",620,y-14,330,36,22).alignment=TextAnchor.MiddleRight;
                    var sprite=icon?.Invoke(card);if(sprite!=null)CollectionIcon("RemovalCardIcon_"+index,card,-790,y,56,_=>sprite);
                    var state=Text("RemovalState_"+index,selected[index]?"削除対象":"",-690,y,132,40,21);state.color=new Color(.50f,.19f,.10f,1);
                }
                if(selected[index]){var mark=new GameObject("RemovalSelected_"+index,typeof(RectTransform),typeof(Image));mark.transform.SetParent(button.transform,false);var rect=(RectTransform)mark.transform;rect.anchorMin=rect.anchorMax=new Vector2(0,.5f);rect.anchoredPosition=new Vector2(6,0);rect.sizeDelta=new Vector2(5,68);mark.GetComponent<Image>().color=new Color(.66f,.28f,.14f,1);mark.GetComponent<Image>().raycastTarget=false;}
            }
            Button("RemovalPrevious","前",-430,-345,450,48,()=>{removalPage--;RenderVisitRemoval(title,names,selected,needed,price,blocked,canConfirm,choose,confirm,cancel,pause,cards,obtained,icon);}).interactable=!blocked&&removalPage>0;
            Button("RemovalNext","次",430,-345,450,48,()=>{removalPage++;RenderVisitRemoval(title,names,selected,needed,price,blocked,canConfirm,choose,confirm,cancel,pause,cards,obtained,icon);}).interactable=!blocked&&removalPage<pages-1;Text("RemovalPage",$"{removalPage+1}/{pages}",0,-345,240,48,24).color=Color.white;
            Text("RemovalHelp","確定前は支払・削除なし。獲得済みカードの持帰り履歴は残ります。",0,-395,1740,44,22).color=Color.white;
            var commit=Button("ConfirmVisitRemoval",price+"通貨で削除を確定",-430,-470,800,72,confirm);commit.interactable=!blocked&&canConfirm;commit.GetComponentInChildren<UnityEngine.UI.Text>().color=commit.interactable?new Color(.50f,.19f,.10f,1):new Color(.29f,.36f,.38f,.85f);
            Button("CancelVisitRemoval","確定せず戻る",430,-470,800,72,cancel).interactable=!blocked;
            SetMenu(content.transform,blocked?null:cancel,"CancelVisitRemoval");
        }

        private int exchangePage;
        public void RenderTokenExchange(ClearReturnProfile profile, string selected, bool blocked, string error,
            Action<string> choose, Action buy, Action cancel, Action close, Action retrySave)
        {
            BeginRender();
            if(content!=null){content.SetActive(false);if(UnityEngine.Application.isPlaying)Destroy(content);else DestroyImmediate(content);}
            content=new GameObject("TokenExchangeContents",typeof(RectTransform));content.transform.SetParent(transform,false);
            UseReferenceLayout();
            gameObject.SetActive(true);CommerceSurface();CommerceFace("ExchangeHeader",-140,435,1480,145,true);CommerceFace("ExchangeFooter",0,-425,1760,245,true);
            Text("ExchangeTitle","トークン交換所",-220,465,1300,60,36).color=Color.white;
            Text("ExchangeTokens",$"所持 {profile.Tokens} トークン",-220,405,1300,50,32).color=Color.white;
            var explanation=Text("ExchangeBalance",error??"永続所持へ交換 / ランダム商品は帰還時に更新。任意の再抽選はできません。",0,345,1750,65,24);explanation.color=Color.white;AddOverflowTextDetails(explanation,error==null?"交換の説明":"保存エラー");
            var offers=profile.ExchangeStock?.Offers??Array.Empty<ExchangeOfferData>();const int rows=5;int pages=Math.Max(1,(offers.Length+rows-1)/rows);exchangePage=Math.Min(exchangePage,pages-1);
            int shown=Math.Min(rows,Math.Max(0,offers.Length-exchangePage*rows));float bottom=shown>0?205-(shown-1)*90-70:50;CommerceFace("ExchangeBody",0,(310+bottom)/2,1760,310-bottom);
            Text("ExchangeCardColumn","カード",-290,280,850,36,22).alignment=TextAnchor.MiddleLeft;Text("ExchangePriceColumn","価格",330,280,260,36,22).alignment=TextAnchor.MiddleRight;Text("ExchangeStateColumn","所持 / 制限",650,280,350,36,22).alignment=TextAnchor.MiddleRight;
            for(int row=0;row<rows&&exchangePage*rows+row<offers.Length;row++){
                var item=offers[exchangePage*rows+row];var ownedMatches=profile.Owned.Where(c=>c.Id==item.CardId&&c.Level==item.Level&&c.Name==item.Name&&c.Rarity==item.Rarity&&(item.CardDefinitionHash==null||c.DefinitionHash==item.CardDefinitionHash)).ToArray();int owned=ownedMatches.Length==1?ownedMatches[0].Count:0;
                long total=(profile.ExchangeTotals??Array.Empty<ExchangePurchaseTotal>()).SingleOrDefault(t=>t.ProductId==item.Id)?.Count??0;
                bool sold=item.Limit!=ExchangeLimit.Unlimited&&(item.Limit==ExchangeLimit.PerRefresh?item.Purchased:total)>=item.Maximum;
                string limit=item.Limit==ExchangeLimit.Unlimited?"無制限":item.Limit==ExchangeLimit.PerRefresh?$"更新まで {item.Purchased}/{item.Maximum}":$"通算 {total}/{item.Maximum}";
                float y=205-row*90;string state=selected==item.Id?"［選択中］ ":sold?"［売切れ］ ":"";
                var b=Button("ExchangeOffer_"+item.Id,state+ManagementShortName(item.Name,36)+new string('★',(int)item.Level),0,y,1730,76,()=>choose(item.Id));
                var name=b.GetComponentInChildren<UnityEngine.UI.Text>();name.supportRichText=false;name.alignment=TextAnchor.MiddleLeft;name.rectTransform.anchoredPosition=new Vector2(-290,0);name.rectTransform.sizeDelta=new Vector2(850,64);name.fontSize=28;name.resizeTextMaxSize=28;
                string digits=item.Price.ToString();bool widePrice=digits.Length>12;var price=Text("ExchangeOfferPrice_"+item.Id,widePrice?digits+"\nトークン":digits+" トークン",widePrice?310:330,y,widePrice?300:260,52,30);price.alignment=TextAnchor.MiddleRight;price.resizeTextForBestFit=true;price.resizeTextMinSize=20;price.resizeTextMaxSize=30;
                Text("ExchangeOfferOwned_"+item.Id,(item.Random?"ランダム":"固定")+" / 所持 "+owned+"/4",650,y+14,350,34,22).alignment=TextAnchor.MiddleRight;
                Text("ExchangeOfferLimit_"+item.Id,limit,650,y-14,350,34,22).alignment=TextAnchor.MiddleRight;
                // 保存済みの識別子/定義hashを既存の定義解決へ渡す。別の同名カードへ代替しない。
                var card=resolveOwned?.Invoke(new OwnedCardCount{Id=item.CardId,Name=item.Name,Rarity=item.Rarity,Level=item.Level,DefinitionHash=item.CardDefinitionHash,Count=1});var sprite=card==null?null:resolveReturnIcon?.Invoke(card);if(sprite!=null)CollectionIcon("ExchangeCardIcon_"+item.Id,card,-790,y,60,_=>sprite);
                b.interactable=!blocked&&!sold;if(selected==item.Id){b.GetComponent<Image>().color=UiLook.Chosen;CustomizationMenuElements.SelectionMarker(b.transform,-850,56);}

            }
            Button("PreviousExchangePage","前へ",-380,-270,260,60,()=>{exchangePage--;RenderTokenExchange(profile,selected,blocked,error,choose,buy,cancel,close,retrySave);}).interactable=!blocked&&exchangePage>0;
            Button("NextExchangePage","次へ",380,-270,260,60,()=>{exchangePage++;RenderTokenExchange(profile,selected,blocked,error,choose,buy,cancel,close,retrySave);}).interactable=!blocked&&exchangePage+1<pages;
            Text("ExchangePage",$"{exchangePage+1}/{pages}",0,-270,250,60,24).color=Color.white;
            if(offers.Length==0)Text("ExchangeEmpty","交換商品はありません。",0,120,1500,130,30);
            var choice=offers.SingleOrDefault(o=>o.Id==selected);
            string help=choice==null?(offers.Length==0?"交換商品はありません。拠点へ戻ってください。":"商品を選んで確認してください。"):$"{choice.Price} トークンを支払い1枚獲得。"+(profile.Owned.Any(c=>c.Id==choice.CardId&&c.Level==choice.Level&&c.Count==4)?$"所持上限のため{choice.OverflowTokens}トークンへ変換。":!ClearReturnSession.CanExchange(profile,choice)?"トークン不足または売切れ。":"");
            var confirmation=Text("ExchangeConfirmation",choice==null?help:choice.Name+"\n"+help,0,-355,1750,75,24);confirmation.color=Color.white;confirmation.supportRichText=false;AddOverflowTextDetails(confirmation,"交換内容");
            Button("ConfirmTokenExchange","交換を確定",-560,-440,520,72,buy).interactable=!blocked&&ClearReturnSession.CanExchange(profile,choice);
            Button("CancelTokenExchange","選択取消",0,-440,520,72,cancel).interactable=!blocked&&selected!=null;
            Button("CloseTokenExchange","拠点へ戻る",560,-440,520,72,close).interactable=!blocked;
            if(error!=null||blocked)Button("RetryTokenExchange","保存を再試行",0,-510,800,50,retrySave);
            SetMenu(content.transform,blocked?null:selected!=null?cancel:close,blocked?"RetryTokenExchange":selected==null?"CloseTokenExchange":"ExchangeOffer_"+selected,blocked);
        }

        // 表示だけを更新し、旧保存/定義hashに含まれるbasicの名称やIDは変えない。
        public static string FormatDepartureStyleName(DepartureStyleDefinition value)
        {
            if(value==null)throw new ArgumentNullException(nameof(value));
            return value.Id==DepartureStyleDefinition.BasicId?"通常状態 / 無属性（カムイなし）":value.Name;
        }
        public static string FormatDepartureStyleChoice(DepartureStyleDefinition value)
        {
            if(value==null)throw new ArgumentNullException(nameof(value));var element=value.Attack?.Element??ElementType.None;
            string attribute=Olca.Presentation.CustomScreen.CustomDisplay.ElementName(element);
            return FormatDepartureStyleName(value)+(value.Id==DepartureStyleDefinition.BasicId?"":" / ゾクセイ "+attribute)+(value.RequiredClear==null?"":" / カイホウ: "+value.RequiredClear+"クリア");
        }
        private int stylePage;
        public void RenderStyleSelection(string[] names, bool[] unlocked, int selected, Action<int> choose,
            Action confirmDeparture, Action cancelSelection, bool blocked, string error, Action retrySave, int current = -1)
        {
            if(names==null||unlocked==null||names.Length!=unlocked.Length)throw new ArgumentException("スタイル一覧の表示情報が一致しません");
            BeginRender();
            if(content!=null){content.SetActive(false);if(UnityEngine.Application.isPlaying)Destroy(content);else DestroyImmediate(content);}
            content=new GameObject("StyleSelectionContents",typeof(RectTransform));content.transform.SetParent(transform,false);UseReferenceLayout();gameObject.SetActive(true);CommerceSurface();CommerceFace("StyleHeader",-140,440,1480,145,true);CommerceFace("StyleFooter",0,-420,1760,230,true);
            Text("StyleSelectionTitle","出撃スタイル",-220,465,1300,60,36).color=Color.white;
            var help=Text("StyleSelectionHelp",error??"攻略中は固定。保存しても出撃は開始しません。",-220,397,1300,44,24);help.color=Color.white;if(error!=null||NeedsTextDetails(help))AddOverflowTextDetails(help,error==null?"スタイルの説明":"保存エラー");
            bool hasCurrent=current>=0&&current<names.Length,hasCandidate=selected>=0&&selected<names.Length;
            string currentName=hasCurrent?(names[current]??"未登録"):"未登録",candidateName=hasCandidate?(names[selected]??"未登録"):"候補なし";
            const int rows=5;int pages=Math.Max(1,(names.Length+rows-1)/rows);stylePage=Math.Min(stylePage,pages-1);int shown=Math.Min(rows,Math.Max(0,names.Length-stylePage*rows));float bottom=shown>0?240-(shown-1)*95-69:120;float comparisonHeight=Mathf.Min(190,bottom+189);bool hasComparison=comparisonHeight>=75,same=hasCurrent&&hasCandidate&&current==selected;int shortLimit=comparisonHeight<130?26:36;
            bool shortened=ManagementShortName(currentName,shortLimit)!=currentName||ManagementShortName(candidateName,shortLimit)!=candidateName;
            if(!hasComparison||shortened){CommerceFace("StyleSummaryHeader",0,330,1760,60,true);var summary=Text("StyleSelectionSummary",same?"現在と候補は同じ: "+currentName:"現在: "+currentName+" / コウホ: "+candidateName,0,330,1700,44,23);summary.color=Color.white;summary.supportRichText=false;AddOverflowTextDetails(summary,"ゲンザイと候補");}
            CommerceFace("StyleBody",0,(295+bottom)/2,1760,295-bottom);
            for(int row=0;row<rows&&stylePage*rows+row<names.Length;row++){
                int index=stylePage*rows+row;string state=!unlocked[index]?"［未解放］ ":current==index&&selected==index?"［現在・候補］ ":current==index?"［現在］ ":selected==index?"［候補］ ":"［選択］ ";
                var button=Button("StyleChoice_"+index,state+names[index],0,240-row*95,1450,78,()=>choose(index));InsetChoiceLabel(button);button.GetComponentInChildren<UnityEngine.UI.Text>().supportRichText=false;
                if(!unlocked[index])AddOverflowConditionDetails(button);button.interactable=!blocked&&unlocked[index];if(selected==index){button.GetComponent<Image>().color=UiLook.Chosen;CustomizationMenuElements.SelectionMarker(button.transform,-710,58);}
            }
            if(names.Length==0)Text("NoDepartureStyles","登録されたスタイルはありません。",0,205,1600,100,30);
            // 少数コウホの余白は保存済み/変更コウホの比較に使う。密なページでは上部の同じ情報を保持する。
            if(hasComparison){
                float y=(bottom-26-215)/2,top=y+comparisonHeight/2,low=y-comparisonHeight/2;
                for(int role=0;role<2;role++){
                    float x=role==0?-440:440;bool candidate=role==1;CommerceFace(candidate?"StyleCandidatePanel":"StyleCurrentPanel",x,y,800,comparisonHeight,candidate);
                    var label=Text(candidate?"StyleCandidateRole":"StyleCurrentRole",candidate?"候補 / "+(!hasCandidate?"なし":!unlocked[selected]?"未解放":same?"現在と同じ":"未保存"):"現在 / "+(hasCurrent?"保存済み":"未登録"),x,top-(comparisonHeight>=130?26:22),740,44,comparisonHeight>=130?26:22);if(candidate)label.color=Color.white;
                    string valueText=candidate&&same?"変更なし":ManagementShortName(candidate?candidateName:currentName,shortLimit);var value=Text(candidate?"StyleCandidateValue":"StyleCurrentValue",valueText,x,comparisonHeight>=130?y:low+24,740,comparisonHeight>=130?70:38,comparisonHeight>=130?28:23);value.supportRichText=false;if(candidate)value.color=Color.white;
                    if(comparisonHeight>=160){var note=Text(candidate?"StyleCandidateNote":"StyleCurrentNote",candidate?(!hasCandidate?"変更せず戻れます":!unlocked[selected]?"解放条件を確認してください":"確定するまで変更しません"):(hasCurrent?"保存された出撃スタイル":"登録情報を確認してください"),x,low+26,740,36,22);if(candidate)note.color=Color.white;}
                }
            }
            Button("PreviousStylePage","前へ",-380,-285,260,60,()=>{stylePage--;RenderStyleSelection(names,unlocked,selected,choose,confirmDeparture,cancelSelection,blocked,error,retrySave,current);}).interactable=!blocked&&stylePage>0;
            Button("NextStylePage","次へ",380,-285,260,60,()=>{stylePage++;RenderStyleSelection(names,unlocked,selected,choose,confirmDeparture,cancelSelection,blocked,error,retrySave,current);}).interactable=!blocked&&stylePage+1<pages;
            Text("StylePage",$"{stylePage+1}/{pages}",0,-285,250,60,24).color=Color.white;
            if(!blocked&&error==null)Text("StyleEffectHelp","属性と固有・タメ攻撃が変わります。",0,-477,1700,40,22).color=Color.white;
            Button("ConfirmStyleSelection","スタイルを保存",-430,-400,800,75,confirmDeparture).interactable=!blocked&&hasCandidate&&unlocked[selected];Button("CancelStyleSelection","変更せず戻る",430,-400,800,75,cancelSelection).interactable=!blocked;
            if(error!=null||blocked)Button("RetryStyleDeparture","スタイル保存を再試行",0,-493,850,58,retrySave);
            SetMenu(content.transform,blocked?null:cancelSelection,blocked?"RetryStyleDeparture":"StyleChoice_"+selected,blocked);
        }

        // 通常・探索デッキ編成と保存一覧だけの水鏡表示。他画面や入力領域は維持する。
        private void ApplyDeckReadingLook(bool valid)
        {
            if(!explorationDeckLibrary&&content.name!="SavedDeckContents"&&content.name!="DepartureContents")return;
            var surface=GetComponent<Image>();if(surface!=null)surface.color=Color.clear;
            Olca.Presentation.Management.LiquidGlassMenu.InsetPanel(content.transform,12f);
            var primary=new Color(.88f,.97f,1f,1f);
            var secondary=new Color(.65f,.82f,.88f,1f);
            foreach(var label in content.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                if(label.GetComponentInParent<Button>()==null)
                {
                    Olca.Presentation.Management.LiquidGlassMenu.ProtectText(label);
                    label.color=primary;
                }
            foreach(var button in content.GetComponentsInChildren<Button>(true))
                Olca.Presentation.Management.LiquidGlassMenu.Button(button);
            void Tone(string name,Color color){var label=content.transform.Find(name)?.GetComponent<UnityEngine.UI.Text>();if(label!=null)label.color=color;}
            foreach(var name in new[]{"DepartureRules","DepartureCandidateHeading","DepartureCountHeading","DepartureOwnedHeading","SavedDeckHelp","SavedDeckNameLimit","SavedDeckPage","DeparturePage","SavedDeckNameHeading","SavedDeckCountHeading"})Tone(name,secondary);
            foreach(var label in content.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                if(label.name.StartsWith("DeparturePerformance_",StringComparison.Ordinal)||label.name.StartsWith("SavedDeckQuantity_",StringComparison.Ordinal))label.color=secondary;
            Tone("DepartureDraftCount",new Color(.58f,.94f,1f,1f));
            Tone("DepartureValidation",valid?new Color(.69f,.94f,.86f,1f):new Color(1f,.84f,.58f,1f));
            Tone("SavedDeckError",new Color(1f,.84f,.58f,1f));
            // 密集する数値や説明には薄い読取面を置く。
            foreach(var name in new[]{"DepartureSummary","DepartureCandidates","SavedDeckName"}){
                var image=content.transform.Find(name)?.GetComponent<Image>();if(image==null)continue;
                Olca.Presentation.Management.LiquidGlassMenu.ReadingSurface(image);
            }
            if(content.name=="SavedDeckContents"){
                // 見出しと一覧を既存ガラス面で受ける。裏のHUDを見せず、装飾に入力を奪わせない。
                void Glass(string name,float anchorY,float y,float height,float margins){
                    var obj=new GameObject(name,typeof(RectTransform),typeof(Image));obj.transform.SetParent(content.transform,false);obj.transform.SetAsFirstSibling();
                    var rect=(RectTransform)obj.transform;rect.anchorMin=new Vector2(0,anchorY);rect.anchorMax=new Vector2(1,anchorY);rect.sizeDelta=new Vector2(-margins,height);rect.anchoredPosition=new Vector2(0,y);
                    var image=obj.GetComponent<Image>();Olca.Presentation.Management.LiquidGlassMenu.ReadingSurface(image);image.raycastTarget=false;
                }
                Glass("DeckLibraryHeaderGlass",1,-137,230,160);
                if(content.transform.Find("SavedDeckEmpty")!=null)Glass("DeckLibraryEmptyGlass",.5f,80,190,300);
                else Glass("DeckLibraryListGlass",.5f,20,510,160);
            }
            var input=content.GetComponentInChildren<InputField>();
            if(input!=null){input.customCaretColor=true;input.caretColor=primary;input.selectionColor=new Color(.18f,.60f,.74f,.65f);}
        }

        public static string ExplorationDeckGuideText(Olca.Core.Domain.InputBindingProfile profile,bool gamepad,bool typing=false,bool pending=false)
        {
            if(pending)return "保存の再試行待ち\n「保存を再試行」で続けます";
            if(typing)return "名前を編集中\n変更は保存ボタンで確定";
            return Olca.Presentation.Management.GameplayPauseView.InputGuideText(profile,gamepad)+"\n＋／−を選んで決定：1枚ずつ";
        }
        private void RefreshExplorationDeckGuide()
        {
            if(explorationOperationGuide==null)return;
            bool visible=explorationDeckLibrary&&CanOperateView&&!HasMenuModal&&content!=null&&content.name=="DepartureContents";explorationOperationGuide.gameObject.SetActive(visible);if(!visible)return;
            bool typing=content.GetComponentsInChildren<InputField>().Any(input=>input.isFocused);
            explorationOperationGuide.text=ExplorationDeckGuideText(Olca.Unity.UnityInputProvider.ActiveGamepadProfile,Olca.Unity.InputGuideActivity.Current==Olca.Unity.InputGuideDevice.Gamepad,typing,explorationGuidePending);
        }
        // 表示する理由だけを既存のButton判定から求める。追加/削除の可否や制約は変更しない。
        private static string ExplorationChangeReason(bool pending,bool defined,int count,int owned,int total,bool adding)
        {
            if(pending)return "保存の再試行待ち";
            if(!adding)return count<=0?"編成0枚":null;
            if(!defined)return "定義未解決";
            if(count>=owned)return "所持"+owned+"枚まで";
            return total>=ExplorationDeckRules.RequiredCards?"デッキ30枚まで":null;
        }

        // 編集状態の案内だけ。dirty/使用中の判断と保存は呼出側Sessionに残す。
        public void SetExplorationDeckEditingState(bool isNew,bool isSelected,bool dirty,bool pending)
        {
            if(!explorationDeckLibrary||explorationEditingState==null)return;
            string kind=isNew?"新規編成":isSelected?"使用中を編集":"保存デッキを編集";
            explorationEditingState.text=kind+" / "+(pending?"保存の再試行":dirty||isNew?"未保存":"保存済み");
            explorationEditingState.color=dirty||isNew||pending?new Color(1f,.79f,.40f):new Color(.7f,.95f,.96f);
        }

        public void RenderOwnedDeparture(ClearReturnProfile profile, Card[] options, IReadOnlyList<Card> draft,
            string error, bool valid, Action<int, int> change, Action confirm, Action<bool> close, Action resume, bool confirmDiscard, Action save = null, string deckName = null, Action<string> rename = null, bool pending = false, Action retrySave = null, IReadOnlyList<string> draftKeys=null, string persistedDeckName=null)
        {
            if(confirmDiscard){
                if(content==null||content.name!="DepartureContents"||ensureManagedVisible!=null&&ManagementContext?.IsCurrent!=true)RenderOwnedDeparture(profile,options,draft,error,valid,change,confirm,close,resume,false,save,deckName,rename,pending,retrySave,draftKeys,persistedDeckName);
                OpenDiscard(close,resume);return;
            }
            BeginRender();
            if (content != null) { content.SetActive(false); if (UnityEngine.Application.isPlaying) Destroy(content); else DestroyImmediate(content); }
            content = new GameObject(confirmDiscard?"DepartureDiscardContents":"DepartureContents", typeof(RectTransform)); content.transform.SetParent(transform, false);
            UseReferenceLayout();
            gameObject.SetActive(true);
            var owner=content;
            Action Live(Action action,bool allowPending=false)=>()=>{if(CanOperateView&&owner!=null&&content==owner&&owner.activeInHierarchy&&(allowPending||!pending)&&readonlyDetails==null)action?.Invoke();};
            Text("DepartureTitle", explorationDeckLibrary?"探索デッキを編成":"所持から出撃デッキを編成", 0, 455, 1750, 60, 36);
            if(explorationDeckLibrary){explorationEditingState=Text("ExplorationDeckEditingState","編集中",610,455,480,60,23);explorationOperationGuide=Text("ExplorationDeckOperationGuide","",-610,455,600,60,20);explorationGuidePending=pending;}
            Button nameSaveButton=null;Func<bool> nameCanSave=()=>true;Action refreshNameState=null;
            if(save!=null){var inputObj=new GameObject("SavedDeckName",typeof(RectTransform),typeof(Image),typeof(RectMask2D),typeof(SavedDeckNameInputField));inputObj.transform.SetParent(content.transform,false);
                var ir=(RectTransform)inputObj.transform;ir.anchorMin=ir.anchorMax=new Vector2(.5f,.5f);ir.anchoredPosition=new Vector2(-150,400);ir.sizeDelta=new Vector2(1000,48);inputObj.GetComponent<Image>().color=UiLook.ButtonFace;
                var label=Text("SavedDeckNameText",deckName??"",0,0,980,46,25);label.transform.SetParent(inputObj.transform,false);label.rectTransform.anchoredPosition=Vector2.zero;label.supportRichText=false;
                var input=inputObj.GetComponent<InputField>();input.textComponent=label;input.lineType=InputField.LineType.SingleLine;input.text=deckName??"";input.interactable=!pending;
                var hint=Text("SavedDeckNameLimit","16文字まで",635,400,430,48,22);var nameOwner=content;string accepted=input.text,initialName=deckName??"",draftName=initialName,focusName=initialName;
                ((SavedDeckNameInputField)input).FocusStarted=()=>focusName=draftName;
                nameCanSave=()=>CanUseDeckName(draftName)||(persistedDeckName!=null&&string.Equals(draftName,persistedDeckName,StringComparison.Ordinal));
                refreshNameState=()=>{if(nameSaveButton!=null)nameSaveButton.interactable=!pending&&nameCanSave()&&(!explorationDeckLibrary||valid);hint.text=persistedDeckName!=null&&string.Equals(draftName,persistedDeckName,StringComparison.Ordinal)&&!CanUseDeckName(draftName)?"以前の名前を維持":nameCanSave()?"16文字まで":"16文字以内に変更";};
                bool applyingName=false;
                void ApplyName(string value,bool ending){
                    if(applyingName||this==null||nameOwner==null||content!=nameOwner||!nameOwner.activeInHierarchy||pending||HasMenuModal)return;
                    applyingName=true;try{
                    if(ending&&input.wasCanceled){accepted=value;draftName=focusName;input.SetTextWithoutNotify(value);rename?.Invoke(focusName);refreshNameState();return;}
                    bool restoringLegacy=persistedDeckName!=null&&string.Equals(value,persistedDeckName,StringComparison.Ordinal);
                    bool reducingLegacy=persistedDeckName!=null&&!CanUseDeckName(accepted)&&SavedDeckNameRules.IsSingleLine(value)&&SavedDeckNameRules.Count(value)<SavedDeckNameRules.Count(accepted);
                    if(value!=accepted&&!string.IsNullOrEmpty(value)&&!CanUseDeckName(value)&&!reducingLegacy&&!restoringLegacy){input.SetTextWithoutNotify(accepted);hint.text="16文字まで";return;}
                    if(value!=accepted){input.SetTextWithoutNotify(value);accepted=input.text;draftName=restoringLegacy?persistedDeckName:value;rename?.Invoke(draftName);}if(ending)focusName=draftName;refreshNameState();
                    }finally{applyingName=false;}
                }
                input.onValueChanged.AddListener(value=>ApplyName(value,false));input.onEndEdit.AddListener(value=>ApplyName(value,true));
            }
            // 編集中の枚数と候補一覧を分け、数量は操作の隣で読めるようにする。
            CommerceFace("DepartureSummary",0,325,1760,96);
            Text("DepartureDraftCount",$"編成 {draft.Count} / {(explorationDeckLibrary?ExplorationDeckRules.RequiredCards:20)}枚",-650,325,410,74,34);
            Text("DepartureRules", "所持枚数は消費しません。\nスタンダード同名4・リミテッド同名1/計5・アルティメット同名1/計1"+(explorationDeckLibrary?"\n保存は編成の確定。使うデッキは一覧の「使用」で選びます。":""), 220, 325, 1270, explorationDeckLibrary?96:84, explorationDeckLibrary?21:23);
            CommerceFace("DepartureCandidates",0,-35,1760,500);
            Text("DepartureCandidateHeading","所持カード",-650,190,410,36,22);
            Text("DepartureCountHeading","編成",515,190,140,36,22);
            Text("DepartureOwnedHeading","所持",775,190,140,36,22);
            // 共通の構築判定は保ち、探索画面の案内だけ用途へ揃える。
            string conditionText=explorationDeckLibrary?error?.Replace("出撃デッキ","探索デッキ"):error;
            AddOverflowTextDetails(Text("DepartureValidation", conditionText ?? (explorationDeckLibrary?"この30枚を保存できます。使用中の編集は編成地点を出ると反映します。":"この20枚で出撃できます。"), 0, 235, 1750, 60, 25),"編成の確認");
            const int rows = 6; int pages = Math.Max(1, (profile.Owned.Length + rows - 1) / rows); departurePage = Math.Min(departurePage, pages - 1);
            for (int row = 0; row < rows && departurePage * rows + row < profile.Owned.Length; row++) {
                int index = departurePage * rows + row; var owned = profile.Owned[index]; var option = options[index];
                int count = draftKeys!=null?draftKeys.Count(k=>k==OwnedDefinition.Key(owned)):draft.Count(c=>OwnedDefinition.CardMatches(owned,c)); float y = 145 - row * 75;
                var fullRow=OwnedDefinition.DisplayName(owned) + (option==null?"":$"　威力 {CollectionDisplay.PowerText(option)}") + $"　編成 {count} / 所持 {owned.Count}" + (option == null ? "（定義未解決）" : "");
                var sprite=option==null?null:resolveReturnIcon?.Invoke(option);
                if(sprite!=null)CollectionIcon("DepartureCardIcon_"+index,option,-815,y,54,_=>sprite);
                var rowText=Text("DepartureCard_" + index,OwnedDefinition.DisplayName(owned),-320,y+13,880,44,27);
                rowText.alignment=TextAnchor.MiddleLeft;
                if(NeedsTextDetails(rowText)){
                    rowText.rectTransform.sizeDelta-=new Vector2(180,0);rowText.rectTransform.anchoredPosition-=new Vector2(90,0);
                    TextDetailsButton("DepartureRow_"+index+"Details",fullRow,"編成情報",35,y,140,50);
                }
                var metrics=Text("DeparturePerformance_"+index,option==null?"定義未解決":$"威力 {CollectionDisplay.PowerText(option)}",-410,y-22,700,36,22);metrics.alignment=TextAnchor.MiddleLeft;
                var quantity=Text("DepartureDraftQuantity_"+index,count.ToString(),515,y,64,50,28);quantity.resizeTextForBestFit=true;quantity.resizeTextMinSize=18;quantity.resizeTextMaxSize=28;
                Text("DepartureOwnedQuantity_"+index,owned.Count.ToString(),775,y,140,50,27);
                Button("DepartureDetails_"+index,"詳細",230,y,170,60,Live(()=>OpenCardDetails(option,"DepartureDetails_"+index))).interactable=option!=null&&!pending;
                var remove=Button("RemoveDepartureCard_" + index, "−", 420, y, 120, 60, Live(() => change(index, -1)));remove.interactable = !pending && count > 0;
                var add=Button("AddDepartureCard_" + index, "＋", 610, y, 120, 60, Live(() => change(index, 1)));add.interactable = !pending && option != null && (save!=null&&!explorationDeckLibrary||(count < owned.Count && draft.Count < (explorationDeckLibrary?ExplorationDeckRules.RequiredCards:20)));
                if(explorationDeckLibrary){
                    string plus=add.IsInteractable()?null:ExplorationChangeReason(pending,option!=null,count,owned.Count,draft.Count,true),minus=remove.IsInteractable()?null:ExplorationChangeReason(pending,option!=null,count,owned.Count,draft.Count,false);
                    string reason=plus!=null&&plus==minus?"＋／−: "+plus:string.Join(" / ",new[]{plus==null?null:"＋: "+plus,minus==null?null:"−: "+minus}.Where(value=>value!=null));
                    if(reason.Length>0){metrics.text=(option==null?"定義未解決":metrics.text)+"  /  "+reason;metrics.fontSize=20;metrics.resizeTextForBestFit=true;metrics.resizeTextMinSize=17;metrics.resizeTextMaxSize=20;metrics.rectTransform.sizeDelta=new Vector2(850,36);metrics.rectTransform.anchoredPosition=new Vector2(-335,y-22);}
                }
            }
            if (profile.Owned.Length == 0) Text("NoDepartureOwned", "所持カードがありません。スターターは自動付与しません。", 0, 80, 1750, 100, 28);
            Text("DeparturePage", $"{departurePage+1}/{pages}", 0, -340, 250, 50, 24);
            void ChangeDeparturePage(int direction){
                int next=Math.Max(0,Math.Min(pages-1,departurePage+direction));if(next==departurePage)return;
                departurePage=next;resume();
                if(this==null||pending||content==null||content==owner||content.name!="DepartureContents"||HasMenuModal)return;
                string preferred=direction>0?"NextDeparturePage":"PreviousDeparturePage";
                var button=content.transform.Find(preferred)?.GetComponent<Button>();
                if(button==null||!button.IsInteractable()){preferred=direction>0?"PreviousDeparturePage":"NextDeparturePage";button=content.transform.Find(preferred)?.GetComponent<Button>();}
                if(button!=null&&button.IsInteractable())SetMenu(content.transform,menuBackSource,preferred,true);
            }
            Button("PreviousDeparturePage", "前へ", -380, -340, 240, 55, Live(()=>ChangeDeparturePage(-1),true)).interactable = departurePage > 0;
            Button("NextDeparturePage", "次へ", 380, -340, 240, 55, Live(()=>ChangeDeparturePage(1),true)).interactable = departurePage+1 < pages;
            if(save==null)Button("ConfirmOwnedDeparture", "この20枚で出撃", 0, -420, 900, 75, Live(confirm,true)).interactable = valid;
            else {nameSaveButton=Button("SaveNamedDeck", explorationDeckLibrary?"探索デッキを保存":"デッキを保存（装備中は20枚条件必須）",0,-420,1500,75,Live(()=>{if(nameCanSave())save?.Invoke();}));refreshNameState?.Invoke();}
            if(pending)Button("RetrySavedDeckSave","保存を再試行",0,-493,800,58,Live(retrySave,true));
            else Button("CloseOwnedDeparture", save==null?"帰還画面へ戻る":"保存デッキ一覧へ戻る", 0, -493, 800, 58, Live(() => close(false)));
            // 無効になった詳細や再試行の焦点は、変更操作でなく有効な読取／既定操作へ戻す。
            string preferred=pending?"RetrySavedDeckSave":save!=null?"SaveNamedDeck":
                content.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name.StartsWith("DepartureDetails_",StringComparison.Ordinal)&&b.IsInteractable())?.name??
                content.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name.StartsWith("DepartureRow_",StringComparison.Ordinal)&&b.name.EndsWith("Details",StringComparison.Ordinal)&&b.IsInteractable())?.name??"CloseOwnedDeparture";
            ApplyDeckReadingLook(valid&&error==null);
            SetMenu(content.transform,pending?null:Live(()=>close(false)),preferred,force:pending,resetMissing:true);FitToolbarTitle();RefreshExplorationDeckGuide();
        }

        // 一覧の最も狭い700幅へ、装備注記と枚数を含めて収める。raw入力は書き換えない。
        public bool CanUseDeckName(string value)
        {
            if(!SavedDeckNameRules.IsValid(value)||font==null)return false;
            var settings=new TextGenerationSettings{font=font,fontSize=25,fontStyle=FontStyle.Normal,scaleFactor=1,lineSpacing=1,
                richText=false,horizontalOverflow=HorizontalWrapMode.Overflow,verticalOverflow=VerticalWrapMode.Overflow};
            var generator=new TextGenerator();
            float Width(string text)=>generator.GetPreferredWidth(Olca.Presentation.CustomScreen.CustomDisplay.Katakana(text),settings);
            return Width("［装備中］ "+value+"　20枚")<=680&&Width(value+"　"+int.MaxValue+"枚")<=680;
        }

        private void FitExplorationSavedRows()
        {
            if(!explorationDeckLibrary||content==null||content.name!="SavedDeckContents")return;
            float width=Mathf.Min(700,((RectTransform)content.transform).rect.width*.5f-250);
            foreach(var label in content.GetComponentsInChildren<Text>()){
                if(label.name!="SavedDeckNameHeading"&&!label.name.StartsWith("SavedDeckRow_",StringComparison.Ordinal))continue;
                bool details=label.name.StartsWith("SavedDeckRow_",StringComparison.Ordinal)&&content.transform.Find("SavedDeckName_"+label.name.Substring("SavedDeckRow_".Length)+"Details")!=null;
                var rect=label.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(0,.5f);rect.pivot=new Vector2(0,.5f);
                rect.anchoredPosition=new Vector2(140,rect.anchoredPosition.y);rect.sizeDelta=new Vector2(Mathf.Max(1,width-(details?180:0)),rect.sizeDelta.y);
            }
        }

        private void FitSavedDeckReadingSurface()
        {
            if(explorationDeckLibrary||content==null||content.name!="SavedDeckContents")return;
            var reading=content.transform.Find("DeckLibraryListGlass") as RectTransform;
            var page=content.transform.Find("SavedDeckPage") as RectTransform;
            var area=(RectTransform)content.transform;
            if(reading==null||page==null||area.rect.height<=0)return;
            const float top=275;
            float pageTop=area.rect.yMin+page.anchoredPosition.y+page.rect.yMax;
            float bottom=Mathf.Max(-235,pageTop+8);
            if(bottom>=top)return;
            reading.anchoredPosition=new Vector2(0,(top+bottom)/2);
            reading.sizeDelta=new Vector2(reading.sizeDelta.x,top-bottom);
        }

        public void RenderSavedDeckMenu(ClearReturnProfile profile,string error,bool pending,Action create,Action<string> edit,Action<string> clone,Action<string> equip,Action<string> delete,Action close,Action retry,string deleting=null,Action confirmDelete=null,Action reload=null,string closeLabel=null)
        {
            if(deleting!=null){
                if(content==null||content.name!="SavedDeckContents"||ensureManagedVisible!=null&&ManagementContext?.IsCurrent!=true)RenderSavedDeckMenu(profile,error,pending,create,edit,clone,equip,delete,close,retry,reload:reload,closeLabel:closeLabel);
                OpenDelete(profile,error,pending,deleting,confirmDelete,()=>RenderSavedDeckMenu(profile,error,pending,create,edit,clone,equip,delete,close,retry,reload:reload,closeLabel:closeLabel));return;
            }
            BeginRender();
            if(content!=null){content.SetActive(false);if(UnityEngine.Application.isPlaying)Destroy(content);else DestroyImmediate(content);}
            content=new GameObject("SavedDeckContents",typeof(RectTransform));content.transform.SetParent(transform,false);
            var rect=(RectTransform)content.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;gameObject.SetActive(true);
            var closeOwner=content;Action closeCurrent=closeLabel==null?close:(Action)(()=>{if(CanOperateView&&!pending&&!HasMenuModal&&content==closeOwner&&closeOwner!=null&&closeOwner.activeInHierarchy)close();});
            var title=Text("SavedDeckTitle",explorationDeckLibrary?"探索用の保存デッキ":"保存デッキ・装備",0,455,1700,70,36);
            title.rectTransform.anchorMin=new Vector2(0,1);title.rectTransform.anchorMax=Vector2.one;title.rectTransform.sizeDelta=new Vector2(-220,70);title.rectTransform.anchoredPosition=new Vector2(0,-85);
            var errorLabel=Text("SavedDeckError",error??"",0,365,1750,100,25);
            errorLabel.rectTransform.anchorMin=new Vector2(0,1);errorLabel.rectTransform.anchorMax=Vector2.one;errorLabel.rectTransform.sizeDelta=new Vector2(-170,100);errorLabel.rectTransform.anchoredPosition=new Vector2(0,-175);
            var decks=profile.SavedDecks??new SavedDepartureDeck[0];
            AddOverflowTextDetails(errorLabel,"保存エラー");
            if(decks.Length==0)Text("SavedDeckEmpty",pending?"保存デッキはまだありません。\n保存を再試行してください。":"保存デッキはまだありません。\n新しいデッキからつくれます。",0,80,1450,150,30);
            var help=Text("SavedDeckHelp",string.IsNullOrEmpty(error)?explorationDeckLibrary?"30枚を編成します。所持数は減らず、ダンジョン用とは別に保存します。\n「保存」で編成を確定し、「使用」で使うデッキを切り替えます。\n編成地点を出ると反映されます。以前のデッキは自動変更されません。":"非装備は不完全でも保存可。装備・出撃は20枚/所持/共通制限を確認。\n装備中の削除は未対応です。先に別のデッキを装備してください。":"",0,365,1750,100,25);
            help.rectTransform.anchorMin=new Vector2(0,1);help.rectTransform.anchorMax=Vector2.one;help.rectTransform.sizeDelta=new Vector2(-170,100);help.rectTransform.anchoredPosition=new Vector2(0,-175);
            // 探索一覧には上端の補助操作がない。短い固定案内に不要な右上予備幅を取らない。
            if(!explorationDeckLibrary)AddOverflowTextDetails(help,"保存デッキの説明",true);
            else if(NeedsTextDetails(help))AddOverflowTextDetails(help,"保存デッキの説明");
            const int rows=5;int pages=Math.Max(1,(decks.Length+rows-1)/rows);savedDeckPage=Math.Min(savedDeckPage,pages-1);
            if(explorationDeckLibrary&&decks.Length>0){
                Text("SavedDeckNameHeading","デッキ名",-470,235,700,36,22).alignment=TextAnchor.MiddleLeft;
                Text("SavedDeckCountHeading","枚数",-20,235,140,36,22);
            }
            for(int n=0;n<rows&&savedDeckPage*rows+n<decks.Length;n++){var d=decks[savedDeckPage*rows+n];float y=190-n*85;bool active=d.Id==profile.EquippedDeckId;
                var row=Text("SavedDeckRow_"+d.Id,explorationDeckLibrary?(active?"［使用中］ ":"")+d.Name:(active?"［装備中］ ":"")+d.Name+"　"+d.Cards.Length+"枚",-470,y,700,70,25);row.supportRichText=false;
                if(explorationDeckLibrary){
                    row.alignment=TextAnchor.MiddleLeft;
                    Text("SavedDeckQuantity_"+d.Id,d.Cards.Length+"枚",-20,y,140,70,25);
                    // 文字列の長さに左右されず、名前・枚数・操作を同じ行で追う。
                    var rule=new GameObject("SavedDeckRowRule_"+d.Id,typeof(RectTransform),typeof(Image));rule.transform.SetParent(content.transform,false);
                    var line=rule.GetComponent<Image>();line.color=new Color(.35f,.77f,.85f,.18f);line.raycastTarget=false;
                    var lr=(RectTransform)rule.transform;lr.anchorMin=new Vector2(0,.5f);lr.anchorMax=new Vector2(1,.5f);lr.anchoredPosition=new Vector2(0,y-42);lr.sizeDelta=new Vector2(-280,1);
                }
                if(explorationDeckLibrary)row.rectTransform.sizeDelta=new Vector2(Mathf.Max(1,Mathf.Min(700,((RectTransform)content.transform).rect.width*.5f-250)),row.rectTransform.sizeDelta.y);
                if(NeedsTextDetails(row)||explorationDeckLibrary&&!CanUseDeckName(d.Name)){
                    row.rectTransform.sizeDelta-=new Vector2(180,0);row.rectTransform.anchoredPosition-=new Vector2(90,0);
                    TextDetailsButton("SavedDeckName_"+d.Id+"Details",row.text,"デッキ名",-210,y,140,50);
                }
                if(!explorationDeckLibrary)Button("EquipDeck_"+d.Id,"装備",30,y,160,60,()=>equip(d.Id)).interactable=!pending&&!active;
                else if(equip!=null)Button("EquipDeck_"+d.Id,active?"使用中":"使用",450,y,160,60,()=>equip(d.Id)).interactable=!pending&&!active&&d.Cards.Length==ExplorationDeckRules.RequiredCards;
                Button("EditDeck_"+d.Id,"編集",240,y,160,60,()=>edit(d.Id)).interactable=!pending;
                if(!explorationDeckLibrary)Button("CloneDeck_"+d.Id,"複製",450,y,160,60,()=>clone(d.Id)).interactable=!pending;
                Button("DeleteDeck_"+d.Id,"削除",660,y,160,60,()=>delete(d.Id)).interactable=!pending&&!active;}
            Text("SavedDeckPage",$"{savedDeckPage+1}/{pages}",0,-300,300,55,24);
            var pageOwner=content;
            void ChangeSavedDeckPage(int direction){
                if(this==null||pageOwner==null||content!=pageOwner||!pageOwner.activeInHierarchy||pending||HasMenuModal)return;
                int next=Math.Max(0,Math.Min(pages-1,savedDeckPage+direction));if(next==savedDeckPage)return;
                savedDeckPage=next;RenderSavedDeckMenu(profile,error,pending,create,edit,clone,equip,delete,close,retry,reload:reload,closeLabel:closeLabel);
                // 端で無効になったページ操作からは反対側へ戻し、別の業務操作へ飛ばさない。
                string focus=direction>0&&next+1<pages||direction<0&&next==0?"NextSavedDeckPage":"PreviousSavedDeckPage";
                SetMenu(content.transform,close,focus,true);
            }
            Button("PreviousSavedDeckPage","前へ",-380,-300,240,55,()=>ChangeSavedDeckPage(-1)).interactable=!pending&&savedDeckPage>0;
            Button("NextSavedDeckPage","次へ",380,-300,240,55,()=>ChangeSavedDeckPage(1)).interactable=!pending&&savedDeckPage+1<pages;
            Button("NewSavedDeck","新しいデッキ",-450,-420,750,75,create).interactable=!pending;
            Button("CloseSavedDeckMenu",closeLabel??(explorationDeckLibrary?"拠点へ戻る":"帰還画面へ戻る"),450,-420,750,75,closeCurrent).interactable=!pending;
            if(pending)Button("RetrySavedDeckSave","保存を再試行",0,-493,800,58,retry);
            else if(reload!=null)Button("ReloadSavedDecks","保存から再読込",0,-493,800,58,reload);
            // 基準画面の配置を保ち、横長でも下部のページ/保存操作を欠けさせない。
            foreach(var name in new[]{"SavedDeckPage","PreviousSavedDeckPage","NextSavedDeckPage","NewSavedDeck","CloseSavedDeckMenu","RetrySavedDeckSave","ReloadSavedDecks"}){
                var child=content.transform.Find(name);if(child==null)continue;var control=(RectTransform)child;
                control.anchorMin=control.anchorMax=new Vector2(.5f,0);control.anchoredPosition+=new Vector2(0,540);
            }
            ApplyDeckReadingLook(error==null);FitExplorationSavedRows();FitSavedDeckReadingSurface();
            SetMenu(content.transform,pending?null:closeCurrent,pending?"RetrySavedDeckSave":decks.Length==0?"NewSavedDeck":"EditDeck_"+(explorationDeckLibrary?decks[0].Id:profile.EquippedDeckId),force:pending,resetMissing:decks.Length==0);FitToolbarTitle();
        }

        private void Pages(ClearReturnProfile p, ClearReturnData f, bool blocked, string error, int pages, bool collectionOnly = false,string dungeonName=null,float y=-340,bool darkBackdrop=false)
        {
            Text("ReturnPage", $"{page + 1}/{pages}", 0, y, 300, 55, 24).color=darkBackdrop?Color.white:UiLook.Ink;
            Button("ReturnPreviousPage", "前へ", -380, y, 240, 55, () => { page = Math.Max(0, page - 1); Render(p, f, blocked, error, collectionOnly,dungeonName); }).interactable = page > 0;
            Button("ReturnNextPage", "次へ", 380, y, 240, 55, () => { page = Math.Min(pages - 1, page + 1); Render(p, f, blocked, error, collectionOnly,dungeonName); }).interactable = page + 1 < pages;
        }
        private UnityEngine.UI.Text Text(string name, string value, float x, float y, float width, float height, int size)
        {
            var o = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Text)); o.transform.SetParent(content.transform, false);
            var t = o.GetComponent<UnityEngine.UI.Text>(); t.text = NaturalManagementText||content.name is "DepartureContents" or "DepartureDiscardContents" or "SavedDeckContents" ? value : Olca.Presentation.CustomScreen.CustomDisplay.Katakana(value); t.font = NaturalManagementText?DepartureMenuFont:font; t.fontSize = size; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
            UiLook.Label(t);if(NaturalDepartureMenu&&name=="DungeonSelectionHelp")t.lineSpacing=.8f;
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(.5f, .5f); t.rectTransform.anchoredPosition = new Vector2(x, y); t.rectTransform.sizeDelta = new Vector2(width, height); return t;
        }
        private Button Button(string name, string label, float x, float y, float width, float height, Action action)
        {
            var o = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)); o.transform.SetParent(content.transform, false);
            var r = (RectTransform)o.transform; r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(width, height);
            o.GetComponent<Image>().color = UiLook.ButtonFace;
            var edge = o.AddComponent<Outline>(); edge.effectColor = new Color(.5f,.9f,.93f,.6f); edge.effectDistance = new Vector2(1,-1); var b = o.GetComponent<Button>(); b.navigation = new Navigation { mode = Navigation.Mode.None }; var owner=content;b.onClick.AddListener(()=>{if(b!=null&&b.gameObject.activeInHierarchy&&b.IsInteractable()&&OwnsContent(owner))Olca.Presentation.Management.LiquidGlassMenu.RunMenuAction(b,transform,()=>action?.Invoke());});
            var text = Text(name + "Label", label, x, y, width, height, 25); text.transform.SetParent(o.transform, false); text.rectTransform.anchoredPosition = Vector2.zero;
            bool auxiliary=name.Contains("Details")||name.StartsWith("Previous",StringComparison.Ordinal)||name.StartsWith("Next",StringComparison.Ordinal)&&name!="NextDeparture"||
                name=="EditOwnedDeparture"||name=="SavedDeckMenu"||name=="SelectDepartureStyle"||name=="OpenTokenExchange"||name=="SelectDungeon";
            // 値段・説明など別Textが重なる行は明面を保ち、暗い文字のコントラストを維持する。
            bool readingRow=name.StartsWith("VisitOption_",StringComparison.Ordinal)||name.StartsWith("RemovalCard_",StringComparison.Ordinal)||name.StartsWith("ExchangeOffer_",StringComparison.Ordinal);
            UiLook.MenuButton(b,auxiliary||readingRow||name=="ConfirmVisitRemoval"); return b;
        }
    }
}

namespace Olca.Presentation.Dungeon
{
    // 既存FHD Canvas上の小さな操作面。面は透過し、操作ボタン以外は入力を遮らない。
    public sealed class BasicAttackHud : UnityEngine.MonoBehaviour
    {
        private UnityEngine.UI.Text title, state, attackLabel, cardLabel;
        private UnityEngine.UI.Image surface, battleSurface;
        private UnityEngine.Color surfaceColor;
        private UnityEngine.UI.Button button, jumpButton, dashButton, cardButton;
        private UnityEngine.GameObject exploration;
        private BasicAttackTapButton attackPointer;
        public void Initialize(UnityEngine.Font font, System.Action tap, System.Action<bool> hold, System.Action cancel)
        {
            var rect = (UnityEngine.RectTransform)transform; rect.anchorMin = rect.anchorMax = new UnityEngine.Vector2(1,0);
            rect.pivot = new UnityEngine.Vector2(.5f,.5f); rect.sizeDelta = new UnityEngine.Vector2(500,210); rect.anchoredPosition = new UnityEngine.Vector2(-280,135);
            var face = gameObject.AddComponent<UnityEngine.UI.Image>(); UiLook.Face(face); face.raycastTarget = false;
            surface=face;surfaceColor=face.color;
            // 本体の足先と競合した上側の空白を除き、入力領域は元の位置に保つ。
            var panel=new UnityEngine.GameObject("BattleControlSurface",typeof(UnityEngine.RectTransform),typeof(UnityEngine.UI.Image));panel.transform.SetParent(transform,false);
            battleSurface=panel.GetComponent<UnityEngine.UI.Image>();UiLook.Face(battleSurface);battleSurface.raycastTarget=false;
            var panelRect=(UnityEngine.RectTransform)panel.transform;panelRect.anchorMin=panelRect.anchorMax=new UnityEngine.Vector2(.5f,.5f);panelRect.sizeDelta=new UnityEngine.Vector2(500,170);panelRect.anchoredPosition=new UnityEngine.Vector2(0,-20);panel.SetActive(false);
            var edge = gameObject.GetComponent<UnityEngine.UI.Outline>() ?? gameObject.AddComponent<UnityEngine.UI.Outline>(); edge.effectColor = new UnityEngine.Color(.5f,.9f,.93f,.6f); edge.effectDistance = new UnityEngine.Vector2(1,-1);
            UnityEngine.UI.Text Label(string name, float x, float y, float w, float h, int size)
            {
                var o = new UnityEngine.GameObject(name, typeof(UnityEngine.RectTransform), typeof(UnityEngine.UI.Text)); o.transform.SetParent(transform,false);
                var text = o.GetComponent<UnityEngine.UI.Text>(); text.font = font; text.fontSize = size; text.color = UiLook.Ink;
                text.alignment = UnityEngine.TextAnchor.MiddleCenter; text.raycastTarget = false;
                var r = text.rectTransform; r.anchorMin = r.anchorMax = new UnityEngine.Vector2(.5f,.5f); r.anchoredPosition = new UnityEngine.Vector2(x,y); r.sizeDelta = new UnityEngine.Vector2(w,h); UiLook.Label(text); return text;
            }
            title = Label("BasicAttackKey",-80,50,300,44,26);
            Label("BasicAttackHelp",-80,0,310,60,22).text = "前方一マス・敵一体\n短く押して離す";
            state = Label("BasicAttackState",0,-72,470,46,20);
            var o = new UnityEngine.GameObject("BasicAttackButton",typeof(UnityEngine.RectTransform),typeof(UnityEngine.UI.Image),typeof(UnityEngine.UI.Button)); o.transform.SetParent(transform,false);
            var r = (UnityEngine.RectTransform)o.transform; r.anchorMin = r.anchorMax = new UnityEngine.Vector2(.5f,.5f); r.anchoredPosition = new UnityEngine.Vector2(155,-5); r.sizeDelta = new UnityEngine.Vector2(155,74);
            o.GetComponent<UnityEngine.UI.Image>().color = new UnityEngine.Color(.2f,.46f,.53f,.86f); button = o.GetComponent<UnityEngine.UI.Button>(); UiLook.Button(button);
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            attackPointer = o.AddComponent<BasicAttackTapButton>(); attackPointer.InitializeHold(hold, cancel, tap);
            var label = attackLabel = Label("BasicAttackLabel",0,0,155,74,20); label.text = "攻撃"; label.transform.SetParent(o.transform,false); label.rectTransform.anchoredPosition = UnityEngine.Vector2.zero;
        }
        public void CancelAttackPointer() => attackPointer?.ClearPointer();
        public void InitializeExploration(UnityEngine.Font font, System.Action jump, System.Action dash, System.Action card)
        {
            exploration=new UnityEngine.GameObject("ExplorationTouchControls",typeof(UnityEngine.RectTransform));
            exploration.transform.SetParent(transform,false);
            UnityEngine.UI.Button Make(string name,string label,float x,System.Action action) {
                var o=new UnityEngine.GameObject(name,typeof(UnityEngine.RectTransform),typeof(UnityEngine.UI.Image),typeof(UnityEngine.UI.Button));o.transform.SetParent(exploration.transform,false);
                var r=(UnityEngine.RectTransform)o.transform;r.sizeDelta=new UnityEngine.Vector2(190,80);r.anchoredPosition=new UnityEngine.Vector2(x,0);
                o.GetComponent<UnityEngine.UI.Image>().color=new UnityEngine.Color(.2f,.46f,.53f,.86f);
                var b=o.GetComponent<UnityEngine.UI.Button>();UiLook.Button(b);b.navigation=new UnityEngine.UI.Navigation{mode=UnityEngine.UI.Navigation.Mode.None};b.onClick.AddListener(()=>action());
                var t=new UnityEngine.GameObject(name+"Label",typeof(UnityEngine.RectTransform),typeof(UnityEngine.UI.Text));t.transform.SetParent(o.transform,false);
                var text=t.GetComponent<UnityEngine.UI.Text>();text.font=font;text.fontSize=26;text.text=label;UiLook.Label(text);text.color=UiLook.Ink;text.alignment=UnityEngine.TextAnchor.MiddleCenter;text.raycastTarget=false;
                var tr=text.rectTransform;tr.anchorMin=UnityEngine.Vector2.zero;tr.anchorMax=UnityEngine.Vector2.one;tr.offsetMin=tr.offsetMax=UnityEngine.Vector2.zero;return b;
            }
            jumpButton=Make("ExplorationJumpButton","ジャンプ\nPad South",-110,jump);dashButton=Make("ExplorationDashButton","ダッシュ\nPad L押込",110,dash);
            cardButton=Make("TouchCardUseButton","カード",0,card);
            cardLabel=cardButton.GetComponentInChildren<UnityEngine.UI.Text>();cardLabel.fontSize=24;cardLabel.lineSpacing=.9f;
            cardButton.transform.SetParent(transform,false);((UnityEngine.RectTransform)cardButton.transform).anchoredPosition=new UnityEngine.Vector2(-80,-5);
            ((UnityEngine.RectTransform)cardButton.transform).sizeDelta=new UnityEngine.Vector2(190,60);
            // 説明・操作・状態を別の段に置き、2行の割当表示とボタンを重ねない。
            title.rectTransform.anchoredPosition=new UnityEngine.Vector2(0,46);title.rectTransform.sizeDelta=new UnityEngine.Vector2(470,24);title.fontSize=18;
            exploration.SetActive(false);
        }
        private void SetSurfaceSize(float width, float height)
        {
            var rect = (UnityEngine.RectTransform)transform; var size = new UnityEngine.Vector2(width, height);
            if (rect.sizeDelta != size) rect.sizeDelta = size;
        }
        public void RenderExploration(bool available,InputBindingProfile keyboardProfile=null)
        {
            var visibility=GetComponent<UnityEngine.CanvasGroup>();if(visibility!=null)visibility.alpha=1;
            // 操作ボタンの位置と当たり領域を維持し、探索では使わない説明領域だけを縮める。
            SetSurfaceSize(460, 132);if(surface!=null){surface.enabled=true;surface.color=surfaceColor;}if(battleSurface!=null)battleSurface.gameObject.SetActive(false);
            title.gameObject.SetActive(false);state.gameObject.SetActive(false);button.gameObject.SetActive(false);
            transform.Find("BasicAttackHelp").gameObject.SetActive(false);cardButton.gameObject.SetActive(false);exploration.SetActive(true);
            string Pad(string action)=>Olca.Unity.UnityInputProvider.GamepadBindingLabel(Olca.Unity.UnityInputProvider.ActiveGamepadProfile.Bindings[("gamepad","exploration",action)]);
            var profile=keyboardProfile??Olca.Unity.UnityInputProvider.CreateDefaultKeyboardProfile();
            string Hint(string action)=>Olca.Unity.InputGuideActivity.Current==Olca.Unity.InputGuideDevice.Touch?"":Olca.Unity.InputGuideActivity.Current==Olca.Unity.InputGuideDevice.Gamepad?"\n"+Pad(action):"\n"+(profile.Bindings[("keyboard","exploration",action)]??"ミワリアテ");
            jumpButton.GetComponentInChildren<UnityEngine.UI.Text>().text="ジャンプ"+Hint("JumpPrimary");dashButton.GetComponentInChildren<UnityEngine.UI.Text>().text="ダッシュ"+Hint("DashPrimary");
            jumpButton.interactable=dashButton.interactable=available;
        }
        public void Render(string key, string value, bool available, bool canUseCard=false,InputBindingProfile keyboardProfile=null,bool chargeReady=false,bool selectingCards=false)
        {
            var visibility=GetComponent<UnityEngine.CanvasGroup>();if(visibility==null)visibility=gameObject.AddComponent<UnityEngine.CanvasGroup>();visibility.alpha=selectingCards?0:1;
            // 戦闘の操作領域は固定したまま、背後の敵や床が読める薄い水鏡にする。
            SetSurfaceSize(500, 210);if(surface!=null)surface.enabled=false;if(battleSurface!=null){var color=surfaceColor;color.a*=.68f;battleSurface.color=color;battleSurface.gameObject.SetActive(true);}
            title.gameObject.SetActive(true);state.gameObject.SetActive(true);button.gameObject.SetActive(true);
            transform.Find("BasicAttackHelp").gameObject.SetActive(false);if(exploration!=null)exploration.SetActive(false);
            if(cardButton!=null){cardButton.gameObject.SetActive(true);cardButton.interactable=canUseCard;}
            string Pad(string action)=>Olca.Unity.UnityInputProvider.GamepadBindingLabel(Olca.Unity.UnityInputProvider.ActiveGamepadProfile.Bindings[("gamepad","battle",action)]);
            var profile=keyboardProfile??Olca.Unity.UnityInputProvider.CreateDefaultKeyboardProfile();
            string Key(string action)=>profile.Bindings[("keyboard","battle",action)]??"ミワリアテ";
            var device=Olca.Unity.InputGuideActivity.Current;
            bool touch=device==Olca.Unity.InputGuideDevice.Touch;
            string attackKey=device==Olca.Unity.InputGuideDevice.Gamepad?Pad("AttackPrimary"):key??"ミワリアテ";
            string cardKey=device==Olca.Unity.InputGuideDevice.Gamepad?Pad("CardPrimary"):Key("CardPrimary");
            // 主操作の割当は各ボタンへ集約。上段には実在する補助操作だけを置く。
            attackLabel.text="固有攻撃"+(touch?"":"\n<size=16>["+attackKey+"]</size>");
            if(cardLabel!=null)cardLabel.text="カード"+(touch?"":"\n<size=16>["+cardKey+"]</size>");
            title.text=touch?"右上: ポーズ":device==Olca.Unity.InputGuideDevice.Gamepad?
                Pad("CustomPrimary")+": カスタム / "+Pad("Pause")+": ポーズ":
                Key("CustomPrimary")+": カスタム / Escape: ポーズ";
            state.text = value; button.interactable = available;
            state.fontSize=chargeReady?22:20;
            state.color = chargeReady?new UnityEngine.Color(.035f,.32f,.38f,1f):UiLook.Ink;
        }
    }
}

namespace Olca.Presentation.Dungeon
{
    public sealed class BasicAttackTapButton : UnityEngine.MonoBehaviour,
        UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IPointerUpHandler,
        UnityEngine.EventSystems.IPointerClickHandler, UnityEngine.EventSystems.ISubmitHandler, UnityEngine.EventSystems.ICancelHandler
    {
        private System.Action fire, cancel;
        private System.Action<bool> hold;
        private System.Func<long> timestamp; private System.Func<int> limit; private long frequency;
        private bool pointer, accepted, released;
        private int pointerId; private long start;
        // 旧タップ専用呼出しとの互換。通常HUDはInitializeHoldを使う。
        public void Initialize(System.Action fire, System.Func<long> timestamp, System.Func<int> limit, long frequency = 60)
        { this.fire=fire;this.timestamp=timestamp;this.limit=limit;this.frequency=frequency; }
        public void InitializeHold(System.Action<bool> hold, System.Action cancel, System.Action submit)
        { this.hold=hold;this.cancel=cancel;fire=submit; }
        public void ClearPointer() { pointer = accepted = released = false; }
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData data)
        {
            if (pointer) return;
            if (hold != null) {
                var button = GetComponent<UnityEngine.UI.Button>();
                if ((button != null && !button.IsInteractable()) || (data != null && !data.eligibleForClick)) return;
                pointer = true; released = false; pointerId = data?.pointerId ?? -1; hold(true);
            } else { pointer=true;accepted=false;start=timestamp(); }
        }
        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData data)
        {
            if (hold == null) { accepted=(timestamp()-start)/(double)frequency < limit()/60.0; return; }
            if (!pointer || (data != null && data.pointerId != pointerId)) return;
            if (data != null && !data.eligibleForClick) { CancelPointer(); return; }
            // クリック成立まで解放を確定しない。領域外解放/OS取消は攻撃にしない。
            released = true;
        }
        public void OnPointerClick(UnityEngine.EventSystems.PointerEventData data)
        {
            if (hold == null) return;
            if (!pointer || !released || (data != null && (data.pointerId != pointerId || !data.eligibleForClick))) return;
            ClearPointer(); hold(false);
        }
        public void Click() { if (hold != null) return; bool use=!pointer||accepted;ClearPointer();if(use)fire(); }
        public void OnSubmit(UnityEngine.EventSystems.BaseEventData data) { if (!pointer) fire?.Invoke(); }
        public void OnCancel(UnityEngine.EventSystems.BaseEventData data) => CancelPointer();
        private void CancelPointer() { bool active=pointer;ClearPointer();if(active)cancel?.Invoke(); }
        private void LateUpdate() { if (hold != null && released) CancelPointer(); }
        private void OnDisable() => CancelPointer();
    }
}

namespace Olca.Presentation.Dungeon
{
    /// <summary>仮UIの共通色。入力/寸法/ゲームの値には触れず、既存のGraphicだけを整える。</summary>
    public static class UiLook
    {
        public static readonly Color Surface = new Color(.84f,.94f,.97f,.94f);
        public static readonly Color ButtonFace = new Color(.69f,.87f,.92f,.96f);
        public static readonly Color Chosen = new Color(.34f,.75f,.81f,1f);
        public static readonly Color Ink = new Color(.055f,.17f,.22f,1f);
        public static readonly Color Edge = new Color(.17f,.63f,.71f,.75f);
        // メニューの本文だけを読取り向け書体へ切り替える。カード本体や戦闘表示の指定は保持する。
        public static Font MenuFont(Font fallback) => Resources.Load<Font>("OlcaUI/MenuText") ?? fallback;
        /// <summary>既存の操作領域を保ち、密集する装飾枠を控えたメニュー専用ボタン。</summary>
        public static void MenuButton(Button button, bool quiet = false)
        {
            Button(button);
            if(button==null)return;
            var image=button.targetGraphic as Image;
            if(image!=null){image.sprite=null;image.type=Image.Type.Simple;image.color=Color.white;}
            button.transition=Selectable.Transition.ColorTint;
            var colors=button.colors;
            colors.normalColor=quiet?new Color(.84f,.94f,.96f,1f):new Color(.045f,.25f,.31f,1f);
            colors.highlightedColor=quiet?new Color(.68f,.88f,.92f,1f):new Color(.06f,.34f,.41f,1f);
            colors.selectedColor=quiet?new Color(.62f,.84f,.90f,1f):new Color(.065f,.37f,.43f,1f);
            colors.pressedColor=quiet?new Color(.60f,.82f,.88f,1f):new Color(.025f,.15f,.20f,1f);
            colors.disabledColor=quiet?new Color(.72f,.83f,.87f,1f):new Color(.20f,.29f,.32f,1f);
            button.colors=colors;
            var edge=image!=null?image.GetComponent<Outline>():null;
            if(edge!=null){edge.enabled=!quiet;edge.effectColor=new Color(.31f,.73f,.80f,.55f);edge.effectDistance=new Vector2(1,-1);}
            foreach(var label in button.GetComponentsInChildren<Text>(true)){label.color=quiet?Ink:new Color(.94f,.99f,1f,1f);}
        }
        public static void Label(UnityEngine.UI.Text label)
        {
            if(label==null)return;
            if(label.GetComponent<UiKanaLabel>()==null)label.gameObject.AddComponent<UiKanaLabel>();
            // 共通の色や枠の適用で、Scene/Prefab/呼出元の指定フォントを置き換えない。
            if(label.font==null)label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            // 新書体の複数行の間隔を整える。単行の高さは各表示領域で確保する。
            if(label.font==Resources.Load<Font>("OlcaUI/MenuText"))label.lineSpacing=.8f;
            label.color=Ink; label.raycastTarget=false;
            label.horizontalOverflow=HorizontalWrapMode.Wrap;
        }
        public static void Face(Image image)
        {
            if(image==null)return;
            var sprite=Resources.Load<Sprite>("OlcaUI/window");
            image.sprite=sprite;image.type=Image.Type.Sliced;image.color=sprite!=null?Color.white:Surface;
            var edge=image.GetComponent<Outline>()??image.gameObject.AddComponent<Outline>();
            edge.enabled=sprite==null;edge.effectColor=Edge;edge.effectDistance=new Vector2(1,-1);edge.useGraphicAlpha=true;
        }
        public static void Button(Button button)
        {
            if(button==null)return;
            var image=button.targetGraphic as Image;
            // 絵そのものがtargetGraphicのカードでは、素材を差し替えない。
            bool artwork=image!=null&&image.sprite!=null&&image.sprite.name!="UISprite"&&image.sprite.name!="window"&&!image.sprite.name.StartsWith("button-");
            if(image!=null&&!artwork){Face(image);image.color=Color.white;}
            var normal=Resources.Load<Sprite>("OlcaUI/button-normal");
            if(normal!=null&&image!=null&&!artwork){
                image.sprite=normal;image.type=Image.Type.Sliced;image.color=Color.white;
                button.transition=Selectable.Transition.SpriteSwap;
                button.spriteState=new SpriteState{highlightedSprite=Resources.Load<Sprite>("OlcaUI/button-selected"),selectedSprite=Resources.Load<Sprite>("OlcaUI/button-selected"),pressedSprite=Resources.Load<Sprite>("OlcaUI/button-pressed"),disabledSprite=Resources.Load<Sprite>("OlcaUI/button-disabled")};
            }
            var colors=button.colors;colors.normalColor=ButtonFace;
            colors.highlightedColor=new Color(.83f,.98f,1f,1f);
            colors.selectedColor=Chosen;colors.pressedColor=new Color(.46f,.72f,.79f,1f);
            colors.disabledColor=new Color(.68f,.75f,.78f,.65f);colors.colorMultiplier=1f;colors.fadeDuration=.1f;
            button.colors=colors;
            foreach(var label in button.GetComponentsInChildren<UnityEngine.UI.Text>(true)){
                Label(label);label.fontSize=Mathf.Min(label.fontSize,30);
                label.resizeTextForBestFit=true;label.resizeTextMinSize=20;label.resizeTextMaxSize=label.fontSize;
            }
        }
    }
}

namespace Olca.Presentation.Dungeon
{
    /// <summary>データやフォントを変更せず、描画するUI文字だけを既存用語のカナ表記へそろえる。</summary>
    public sealed class UiKanaLabel : UnityEngine.MonoBehaviour
    {
        private UnityEngine.UI.Text label;
        private string applied;
        private void OnEnable(){label=GetComponent<UnityEngine.UI.Text>();UnityEngine.Canvas.preWillRenderCanvases+=Apply;Apply();}
        private void OnDisable(){UnityEngine.Canvas.preWillRenderCanvases-=Apply;}
        private void Apply(){if(label==null||label.text==applied)return;
            // メニュー用フォントは漢字を含む原文で描画する。
            if(label.font!=null&&(label.font.name=="MenuText"||label.font.name=="LINESeedJP-Bold"))return;
            applied=Olca.Presentation.CustomScreen.CustomDisplay.Katakana(label.text);label.text=applied;}
    }
}

namespace Olca.Presentation.Dungeon
{
    /// <summary>貼付けを文字ごとに通知せず、選択範囲の結合文字を含めて一候補として検証する。</summary>
    public sealed class SavedDeckNameInputField : UnityEngine.UI.InputField
    {
        private char pendingHighSurrogate;
        public System.Action FocusStarted;
        protected override void LateUpdate(){bool focused=isFocused;base.LateUpdate();if(!focused&&isFocused){pendingHighSurrogate='\0';FocusStarted?.Invoke();}}
        private static int Boundary(string value,int position,bool ceiling)
        {
            int prior=0;
            foreach(int start in System.Globalization.StringInfo.ParseCombiningCharacters(value)){
                if(start==position)return start;
                if(start>position)return ceiling?start:prior;
                prior=start;
            }
            return ceiling?value.Length:prior;
        }
        protected override void Append(string input)
        {
            pendingHighSurrogate='\0';
            if(readOnly||!isActiveAndEnabled||!interactable||string.IsNullOrEmpty(input))return;
            int a=UnityEngine.Mathf.Min(selectionAnchorPosition,selectionFocusPosition),b=UnityEngine.Mathf.Max(selectionAnchorPosition,selectionFocusPosition);
            if(a==b)a=b=Boundary(text,a,true);else {a=Boundary(text,a,false);b=Boundary(text,b,true);}
            string proposal=text.Remove(a,b-a).Insert(a,input);
            // EditModeのInputFieldはSetText内で旧キャレットをclampしない。短い全置換でも先に安全化する。
            caretPosition=0;text=proposal;
            if(text==proposal)caretPosition=UnityEngine.Mathf.Min(a+input.Length,text.Length);
            else {selectionAnchorPosition=a;selectionFocusPosition=b;}
        }
        protected override void Append(char input)
        {
            if(char.IsHighSurrogate(input)){pendingHighSurrogate=input;return;}
            if(char.IsLowSurrogate(input)){
                if(pendingHighSurrogate!=0){var pair=new string(new[]{pendingHighSurrogate,input});pendingHighSurrogate='\0';Append(pair);}return;
            }
            pendingHighSurrogate='\0';Append(input.ToString());
        }
        public override void OnDeselect(UnityEngine.EventSystems.BaseEventData eventData){pendingHighSurrogate='\0';base.OnDeselect(eventData);}
        protected override void OnDisable(){pendingHighSurrogate='\0';base.OnDisable();}
    }
}

namespace Olca.Presentation.Management
{
    using System;
    using System.Linq;
    using Olca.Presentation.Dungeon;
    /// <summary>帰還View内Popupの借用面と親の覆いだけを扱う。各内容/操作は個別クラスが所有する。</summary>
    public abstract class ReturnDialog : OwnedPopup
    {
        protected ReturnDialogWidgets widgets;
        protected RectTransform body;
        private GameObject parent;
        private Image surface;
        private Color original;
        private bool covered,referenceLayout,destroying;
        public event Action Terminated;
        protected static T CreateShell<T>(Transform host,Font font,string name,string bodyName,bool reference) where T:ReturnDialog
        {
            var root=new GameObject(name,typeof(RectTransform),typeof(Image));root.transform.SetParent(host,false);var rect=(RectTransform)root.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;root.GetComponent<Image>().color=UiLook.Surface;
            var value=root.AddComponent<T>();value.referenceLayout=reference;
            if(reference){var source=host.GetComponent<Outline>();if(source!=null){var edge=root.AddComponent<Outline>();edge.effectColor=source.effectColor;edge.effectDistance=source.effectDistance;edge.useGraphicAlpha=source.useGraphicAlpha;edge.enabled=source.enabled;}var obj=new GameObject(bodyName,typeof(RectTransform));obj.transform.SetParent(root.transform,false);value.body=(RectTransform)obj.transform;value.body.sizeDelta=new Vector2(1920,1080);}
            else value.body=rect;
            value.widgets=new ReturnDialogWidgets(value.body,font);root.SetActive(false);return value;
        }
        public bool Open(GameObject parent,DialogManager manager,IDialogOwner owner,Func<bool> live,bool cover)
        {
            this.parent=parent;covered=cover;
            if(cover){surface=transform.parent.GetComponent<Image>();if(surface!=null){original=surface.color;surface.color=Color.clear;}parent.SetActive(false);}
            if(Begin(manager,owner,live)){Redraw();return true;}
            Restore();ClearOwnership();if(this!=null){if(UnityEngine.Application.isPlaying)Destroy(gameObject);else DestroyImmediate(gameObject);}return false;
        }
        private void Restore(){if(surface!=null)surface.color=original;surface=null;if(covered&&parent!=null&&transform.parent!=null&&transform.parent.gameObject.activeInHierarchy)parent.SetActive(true);parent=null;covered=false;}
        private void FitReferenceLayout(){if(referenceLayout){var size=((RectTransform)transform).rect.size;if(size.x>0&&size.y>0)body.localScale=new Vector3(Mathf.Min(1,size.x/1920,size.y/1080),Mathf.Min(1,size.x/1920,size.y/1080),1);}}
        protected virtual void LateUpdate(){RefreshLifetime();if(this==null||!IsOpen)return;FitReferenceLayout();RefreshContents();}
        protected virtual void RefreshContents(){}
        protected override void Redraw(){FitReferenceLayout();RefreshContents();Rendered();}
        protected virtual void Closing(DialogResult result){}
        protected sealed override void OnResult(DialogResult result,string focusName){Restore();Closing(result);Terminated?.Invoke();Terminated=null;if(result!=DialogResult.ParentClosed)Deliver(result);if(this!=null&&!destroying){if(UnityEngine.Application.isPlaying)Destroy(gameObject);else DestroyImmediate(gameObject);}}
        private void ClearOwnership(){Terminated=null;parent=null;surface=null;widgets=null;body=null;ReleaseCallbacks();}
        protected override void OnDestroy(){destroying=true;base.OnDestroy();ClearOwnership();}
        protected abstract void ReleaseCallbacks();
        protected abstract void Deliver(DialogResult result);
    }
    /// <summary>同じ表示原語を使用する小さなwidget生成器。画面状態/保存/入力判断は持たない。</summary>
    public sealed class ReturnDialogWidgets
    {
        private readonly Transform root;private readonly Font font;private readonly bool natural;
        public ReturnDialogWidgets(Transform root,Font font,bool natural=false){this.root=root;this.font=font;this.natural=natural;}
        public Text Text(string name,string value,float x,float y,float width,float height,int size){var obj=new GameObject(name,typeof(RectTransform),typeof(Text));obj.transform.SetParent(root,false);var text=obj.GetComponent<Text>();text.text=natural?value:Olca.Presentation.CustomScreen.CustomDisplay.Katakana(value);text.font=font;text.fontSize=size;text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;UiLook.Label(text);if(natural)text.lineSpacing=.8f;var rect=text.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.anchoredPosition=new Vector2(x,y);rect.sizeDelta=new Vector2(width,height);return text;}
        public Button Button(string name,string label,float x,float y,float width,float height,int fontSize=25,bool outlined=true){var obj=new GameObject(name,typeof(RectTransform),typeof(Image),typeof(Button));obj.transform.SetParent(root,false);var rect=(RectTransform)obj.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.anchoredPosition=new Vector2(x,y);rect.sizeDelta=new Vector2(width,height);obj.GetComponent<Image>().color=UiLook.ButtonFace;if(outlined){var edge=obj.AddComponent<Outline>();edge.effectColor=new Color(.5f,.9f,.93f,.6f);edge.effectDistance=new Vector2(1,-1);}var button=obj.GetComponent<Button>();button.navigation=new Navigation{mode=Navigation.Mode.None};var text=Text(name+"Label",label,0,0,width,height,fontSize);text.transform.SetParent(obj.transform,false);text.rectTransform.anchoredPosition=Vector2.zero;UiLook.Button(button);return button;}
        public Image Face(string name){var obj=new GameObject(name,typeof(RectTransform),typeof(Image));obj.transform.SetParent(root,false);var image=obj.GetComponent<Image>();image.sprite=Resources.Load<Sprite>("OlcaUI/window");image.type=Image.Type.Sliced;image.color=Color.white;image.raycastTarget=false;return image;}
        public static bool Overflows(Text label){if(label.font==null||string.IsNullOrEmpty(label.text))return false;using(var generator=new TextGenerator()){generator.Populate(label.text,label.GetGenerationSettings(label.rectTransform.rect.size));return generator.characterCountVisible<label.text.TrimEnd('\r','\n').Length;}}
    }
    /// <summary>単純確認に渡す表示データ。subjectのある確認も同じクラスで扱う。</summary>
    public sealed class ConfirmationContent
    {
        public string RootName="ConfirmationDialog",BodyName="ConfirmationContents",Title,Message,Subject,Status;
        public string TitleName="ConfirmationTitle",MessageName="ConfirmationMessage",SubjectName="ConfirmationSubject",StatusName="ConfirmationStatus";
        public string ConfirmName="Confirm",CancelName="Cancel",ConfirmLabel="はい",CancelLabel="いいえ";
        public bool ConfirmEnabled=true;
        public bool NaturalJapanese;
        public ConfirmationLayout Layout;
        public Action<string> ButtonFeedback;
    }
    /// <summary>用途に依存しない既存表示geometry。業務状態・保存処理は保持しない。</summary>
    public sealed class ConfirmationLayout
    {
        public bool ReferenceLayout;
        public Vector2 MessagePosition,MessageSize,ConfirmPosition,CancelPosition,ButtonSize;
        public int MessageFontSize=30,ButtonFontSize=25,TitleFontSize=32;public bool ButtonOutline;
        public Vector2 TitlePosition,TitleSize;public TextAnchor MessageAlignment=TextAnchor.MiddleCenter;
        public Color? ReadingColor;
        public string ReadingName;public Vector2 ReadingPosition,ReadingSize;public float ReadingSideInset=80;
        public Color Surface=UiLook.Surface;
    }
    /// <summary>文言・はい/いいえ・必要なsubject読取を共通化し、業務処理は呼出側へ返す。</summary>
    public sealed class ConfirmationDialog : ReturnDialog
    {
        private bool confirmEnabled;private ConfirmationLayout layout;private RectTransform reading;
        public Func<bool> CanConfirm;
        public Button ConfirmButton=>confirm;public Button CancelButton=>cancel;
        public event Action<bool> Completed;
        public event Action<DialogResult> Finished;
        public static ConfirmationDialog Create(Transform host,Font font,ConfirmationContent data)
        {
            if(data==null)throw new ArgumentNullException(nameof(data));var value=CreateShell<ConfirmationDialog>(host,font,data.RootName,data.BodyName,data.Layout==null||data.Layout.ReferenceLayout);value.confirmEnabled=data.ConfirmEnabled;
            if(data.NaturalJapanese)value.widgets=new ReturnDialogWidgets(value.body,Resources.Load<Font>("OlcaUI/LINESeedJP-Bold")??font,true);
            if(data.Layout!=null){
                var layout=value.layout=data.Layout;value.GetComponent<Image>().color=layout.Surface;
                if(data.Title!=null)value.widgets.Text(data.TitleName,data.Title,layout.TitlePosition.x,layout.TitlePosition.y,layout.TitleSize.x,layout.TitleSize.y,layout.TitleFontSize);
                if(layout.ReadingName!=null){var face=value.widgets.Face(layout.ReadingName);if(layout.ReadingColor.HasValue){face.sprite=null;face.color=layout.ReadingColor.Value;}face.rectTransform.anchoredPosition=layout.ReadingPosition;face.rectTransform.sizeDelta=layout.ReadingSize;value.reading=face.rectTransform;}
                value.widgets.Text(data.MessageName,data.Message,layout.MessagePosition.x,layout.MessagePosition.y,layout.MessageSize.x,layout.MessageSize.y,layout.MessageFontSize).alignment=layout.MessageAlignment;
                value.confirm=value.widgets.Button(data.ConfirmName,data.ConfirmLabel,layout.ConfirmPosition.x,layout.ConfirmPosition.y,layout.ButtonSize.x,layout.ButtonSize.y,layout.ButtonFontSize,layout.ButtonOutline);
                value.cancel=value.widgets.Button(data.CancelName,data.CancelLabel,layout.CancelPosition.x,layout.CancelPosition.y,layout.ButtonSize.x,layout.ButtonSize.y,layout.ButtonFontSize,layout.ButtonOutline);
                value.confirm.interactable=value.confirmEnabled;value.confirm.onClick.AddListener(()=>data.ButtonFeedback?.Invoke(data.ConfirmName));value.cancel.onClick.AddListener(()=>data.ButtonFeedback?.Invoke(data.CancelName));value.directionScroll=false;value.CaptureFeedback();return value;
            }
            bool subject=data.Subject!=null;
            var title=value.widgets.Text(data.TitleName,data.Title,0,455,1700,subject?70:60,36);
            if(subject){
                title.rectTransform.anchorMin=new Vector2(0,1);title.rectTransform.anchorMax=Vector2.one;title.rectTransform.sizeDelta=new Vector2(-220,70);title.rectTransform.anchoredPosition=new Vector2(0,-85);
                var status=value.widgets.Text(data.StatusName,data.Status??"",0,365,1750,100,25);status.rectTransform.anchorMin=new Vector2(0,1);status.rectTransform.anchorMax=Vector2.one;status.rectTransform.sizeDelta=new Vector2(-170,100);status.rectTransform.anchoredPosition=new Vector2(0,-175);
                var label=value.widgets.Text(data.SubjectName,data.Subject,0,150,1700,180,30);label.supportRichText=false;
                if(ReturnDialogWidgets.Overflows(label)){var area=new GameObject(data.SubjectName+"Scroll",typeof(RectTransform),typeof(Image),typeof(RectMask2D),typeof(ScrollRect));area.transform.SetParent(value.body,false);var rect=(RectTransform)area.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.anchoredPosition=new Vector2(0,150);rect.sizeDelta=new Vector2(1700,180);area.GetComponent<Image>().color=new Color(0,0,0,.02f);label.transform.SetParent(area.transform,false);label.alignment=TextAnchor.UpperCenter;label.rectTransform.anchorMin=new Vector2(0,1);label.rectTransform.anchorMax=Vector2.one;label.rectTransform.pivot=new Vector2(.5f,1);label.rectTransform.anchoredPosition=Vector2.zero;label.rectTransform.sizeDelta=Vector2.zero;label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,label.preferredHeight+20);value.inputScroll=area.GetComponent<ScrollRect>();value.inputScroll.viewport=rect;value.inputScroll.content=label.rectTransform;value.inputScroll.horizontal=false;value.inputScroll.movementType=ScrollRect.MovementType.Clamped;}
            }
            var message=value.widgets.Text(data.MessageName,data.Message,0,subject?-25:100,1700,subject?90:130,30);
            if(data.NaturalJapanese&&subject){message.fontSize=24;message.rectTransform.sizeDelta=new Vector2(1700,170);}
            value.confirm=value.widgets.Button(data.ConfirmName,data.ConfirmLabel,subject?-400:420,-150,subject?700:750,subject?75:80);value.confirm.interactable=value.confirmEnabled;
            value.cancel=value.widgets.Button(data.CancelName,data.CancelLabel,subject?400:-420,-150,subject?700:750,subject?75:80);value.ApplyStandardLook(data,subject);value.directionScroll=false;value.CaptureFeedback();return value;
        }
        // 標準確認だけを既存の水鏡面へまとめる。専用layoutと操作領域は変更しない。
        private void ApplyStandardLook(ConfirmationContent data,bool subject)
        {
            GetComponent<Image>().color=new Color(.025f,.075f,.105f,.995f);
            var face=widgets.Face("ConfirmationReadingFace");var glass=Resources.Load<Sprite>("OlcaUI/description");
            if(glass!=null){face.sprite=glass;face.color=Color.white;}else face.color=new Color(.06f,.20f,.27f,.96f);
            face.rectTransform.anchoredPosition=new Vector2(0,100);face.rectTransform.sizeDelta=new Vector2(1780,680);face.transform.SetAsFirstSibling();
            foreach(var label in body.GetComponentsInChildren<Text>(true))
                if(label.GetComponentInParent<Button>(true)==null)label.color=new Color(.88f,.97f,1f,1f);
            var title=body.Find(data.TitleName)?.GetComponent<Text>();
            if(title!=null){title.rectTransform.anchorMin=title.rectTransform.anchorMax=new Vector2(.5f,.5f);title.rectTransform.sizeDelta=new Vector2(1700,subject?70:60);title.rectTransform.anchoredPosition=new Vector2(0,subject?400:300);title.color=new Color(.58f,.94f,1f,1f);}
            if(subject){var status=body.Find(data.StatusName)?.GetComponent<Text>();if(status!=null){status.rectTransform.anchorMin=status.rectTransform.anchorMax=new Vector2(.5f,.5f);status.rectTransform.anchoredPosition=new Vector2(0,300);status.rectTransform.sizeDelta=new Vector2(1750,100);status.color=new Color(1f,.84f,.58f,1f);}}
        }
        protected override void RefreshContents(){if(reading!=null)reading.sizeDelta=new Vector2(Mathf.Min(layout.ReadingSize.x,Mathf.Max(1,((RectTransform)transform).rect.width-layout.ReadingSideInset)),layout.ReadingSize.y);}
        protected override bool Attempt()=>confirmEnabled&&(CanConfirm?.Invoke()??true);
        protected override void Closing(DialogResult result){var callback=Finished;Finished=null;callback?.Invoke(result);}
        protected override void Deliver(DialogResult result){var callback=Completed;Completed=null;callback?.Invoke(result==DialogResult.Confirmed);}
        protected override void ReleaseCallbacks(){Completed=null;Finished=null;CanConfirm=null;reading=null;layout=null;}
    }
    public sealed class ReadOnlyDetailsDialog : ReturnDialog
    {
        public ScrollRect Scroll=>inputScroll;
        public event Action Closed;
        private Vector2 viewportSize,parentSize;private string bodyValue;private float pixelsPerUnit,scrollPosition=1;
        public static ReadOnlyDetailsDialog Create(Transform host,Font font,string titleText,string value,bool collection,Card card=null,bool natural=false)
        {
            var popup=CreateShell<ReadOnlyDetailsDialog>(host,font,"ReadonlyCardDetails",null,false);var backdrop=UiLook.Surface;backdrop.a=1;popup.GetComponent<Image>().color=backdrop;
            if(natural)popup.widgets=new ReturnDialogWidgets(popup.transform,Resources.Load<Font>("OlcaUI/LINESeedJP-Bold")??font,true);
            if(collection){var header=popup.widgets.Face("CollectionReadonlyHeader");var hr=header.rectTransform;hr.anchorMin=new Vector2(0,1);hr.anchorMax=Vector2.one;hr.sizeDelta=new Vector2(-180,110);hr.anchoredPosition=new Vector2(0,-90);var reading=popup.widgets.Face("CollectionReadonlyReading");var rr=reading.rectTransform;rr.anchorMin=new Vector2(0,1);rr.anchorMax=Vector2.one;rr.pivot=new Vector2(.5f,1);rr.anchoredPosition=new Vector2(0,-160);rr.sizeDelta=new Vector2(-160,1);}
            var title=popup.widgets.Text("ReadonlyCardTitle",titleText,0,450,1700,70,36);title.rectTransform.anchorMin=new Vector2(0,1);title.rectTransform.anchorMax=Vector2.one;title.rectTransform.sizeDelta=new Vector2(-220,70);title.rectTransform.anchoredPosition=new Vector2(0,-90);
            var area=new GameObject("ReadonlyCardScroll",typeof(RectTransform),typeof(Image),typeof(RectMask2D),typeof(ScrollRect));area.transform.SetParent(popup.transform,false);var ar=(RectTransform)area.transform;ar.anchorMin=new Vector2(.08f,.2f);ar.anchorMax=new Vector2(.92f,collection?1:.86f);ar.offsetMin=Vector2.zero;ar.offsetMax=collection?new Vector2(0,-180):Vector2.zero;area.GetComponent<Image>().color=new Color(0,0,0,.02f);
            var text=popup.widgets.Text("ReadonlyCardPerformance",value,0,0,1500,600,30);text.supportRichText=false;if(natural)text.lineSpacing=1f;text.alignment=TextAnchor.UpperLeft;text.transform.SetParent(area.transform,false);text.rectTransform.anchorMin=new Vector2(0,1);text.rectTransform.anchorMax=Vector2.one;text.rectTransform.pivot=new Vector2(.5f,1);text.rectTransform.anchoredPosition=Vector2.zero;text.rectTransform.sizeDelta=Vector2.zero;
            if(card!=null)Olca.Presentation.CustomScreen.CardAttackPropertyIcons.Bind(text,card,natural?value:Olca.Presentation.CustomScreen.CustomDisplay.Katakana(value));
            popup.inputScroll=area.GetComponent<ScrollRect>();popup.inputScroll.viewport=ar;popup.inputScroll.content=text.rectTransform;popup.inputScroll.horizontal=false;popup.inputScroll.movementType=ScrollRect.MovementType.Clamped;
            popup.cancel=popup.widgets.Button("CloseReadonlyCardDetails","戻る / East・Esc",0,-440,850,75);var close=(RectTransform)popup.cancel.transform;close.anchorMin=close.anchorMax=new Vector2(.5f,0);close.anchoredPosition=new Vector2(0,100);if(!collection)popup.ApplyStandardReadingLook();popup.CaptureFeedback();return popup;
        }
        // 標準詳細だけを既存の水鏡へそろえる。図鑑専用layoutと文字/操作領域は保持する。
        private void ApplyStandardReadingLook()
        {
            GetComponent<Image>().color=new Color(.025f,.075f,.105f,1f);
            transform.Find("ReadonlyCardTitle").GetComponent<Text>().color=new Color(.58f,.94f,1f,1f);
            inputScroll.content.GetComponent<Text>().color=new Color(.88f,.97f,1f,1f);
            var face=widgets.Face("ReadonlyReadingFace");face.transform.SetAsFirstSibling();
            var glass=Resources.Load<Sprite>("OlcaUI/description");face.sprite=glass;
            face.color=glass!=null?Color.white:new Color(.06f,.20f,.27f,.96f);
        }
        public void RefreshLayout()=>RefreshContents();
        protected override void RefreshContents()
        {
            if(inputScroll==null||inputScroll.viewport==null||inputScroll.content==null)return;
            var viewport=inputScroll.viewport;
            var text=inputScroll.content.GetComponent<Text>();
            var parent=((RectTransform)transform).rect.size;
            float ppu=text.pixelsPerUnit;
            if(viewport.rect.size==viewportSize&&parent==parentSize&&text.text==bodyValue&&Mathf.Approximately(ppu,pixelsPerUnit)){
                RememberScrollablePosition(viewport);
                return;
            }

            float position=viewportSize==Vector2.zero?1:scrollPosition;
            ResizeReadingContents(viewport,text,parent,ppu);
            RefreshReadingFaces(viewport);
            RestoreReadingPosition(position);
        }
        private void RememberScrollablePosition(RectTransform viewport)
        {
            // 全文が収まる間の0/1は読取位置を表さない。再拡張まで直前の位置を保つ。
            if(inputScroll.content.rect.height>viewport.rect.height+.1f)scrollPosition=inputScroll.verticalNormalizedPosition;
        }
        private void ResizeReadingContents(RectTransform viewport,Text text,Vector2 parent,float ppu)
        {
            float maximum=Mathf.Max(1,parent.y*(viewport.anchorMax.y-viewport.anchorMin.y)+viewport.offsetMax.y);
            float needed=text.cachedTextGeneratorForLayout.GetPreferredHeight(text.text,text.GetGenerationSettings(new Vector2(viewport.rect.width,0)))/ppu+20;
            float height=Mathf.Clamp(needed,Mathf.Min(120,maximum),maximum);
            viewport.offsetMin=new Vector2(viewport.offsetMin.x,maximum-height);
            viewportSize=viewport.rect.size;
            parentSize=parent;
            bodyValue=text.text;
            pixelsPerUnit=ppu;
            text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Max(viewportSize.y,needed));
        }
        private void RefreshReadingFaces(RectTransform viewport)
        {
            if(transform.Find("CollectionReadonlyReading") is RectTransform reading)reading.sizeDelta=new Vector2(-160,viewportSize.y+40);
            if(transform.Find("ReadonlyReadingFace") is RectTransform plainReading){
                plainReading.anchorMin=viewport.anchorMin;
                plainReading.anchorMax=viewport.anchorMax;
                plainReading.offsetMin=viewport.offsetMin-new Vector2(20,20);
                plainReading.offsetMax=viewport.offsetMax+new Vector2(20,32);
            }
        }
        private void RestoreReadingPosition(float position)
        {
            inputScroll.verticalNormalizedPosition=Mathf.Clamp01(position);
            scrollPosition=Mathf.Clamp01(position);
        }
        protected override bool Attempt()=>false;
        protected override void Deliver(DialogResult result){var callback=Closed;Closed=null;callback?.Invoke();}
        protected override void ReleaseCallbacks(){Closed=null;}
    }
}
