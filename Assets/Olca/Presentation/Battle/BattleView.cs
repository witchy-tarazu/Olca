using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using Cysharp.Threading.Tasks;
using Olca.Core.Interfaces;
using Olca.Core.Logic.Battle;
using Olca.Core.Domain;

namespace Olca.Presentation.Battle
{
    /// <summary>
    /// バトル画面全体のView
    /// BattleSystemの状態を表示する
    /// </summary>
    public class BattleView : MonoBehaviour, IBattleView
    {
        // ========== UI要素（カードUI・HP・ゲージのみ。フィールドはGameFieldViewが担当）==========
        [Header("プレイヤー情報")]
        [SerializeField] private Text playerHpText;
        [SerializeField] private RectTransform customGaugeContainer;  // 縦置きゲージコンテナ
        [SerializeField] private GameObject customGaugeLabel;

        [Header("カスタム画面コンテナ")]
        [SerializeField] private RectTransform customScreenContainer;  // HP・ゲージ・カスタム画面を統合したコンテナ

        [Header("アニメーション設定")]
        [SerializeField] private float animationDuration = 0.4f;  // アニメーション時間
        [SerializeField] private float overshootAmount = 50f;     // オーバーラン量

        // ========== 内部状態 ==========
        private BattleSystem battleSystem;
        private bool isCustomScreenOpen = false;
        private Image customScreenBackdrop;
        private bool customInspectionHidden;
        public void SetCustomInspectionHidden(bool hidden)
        {
            customInspectionHidden=hidden;
            RefreshFloorContext();
            if(customScreenBackdrop!=null)customScreenBackdrop.gameObject.SetActive(isCustomScreenOpen&&!hidden);
            if(customGaugeContainer!=null)customGaugeContainer.gameObject.SetActive(!hidden);
        }

        private Text nextCardLabel, rangeGuideCaption;
        private Text dashContactCue;
        // 接敵の初撃だけを説明する。カードの命中・効果量や既存の時計は変更しない。
        private void RefreshDashContactCue()
        {
            var start=battleSystem?.StartEffects;
            bool visible=isActiveAndEnabled&&!customInspectionHidden&&battleSystem!=null&&!battleSystem.IsGameOver&&
                start.Applied&&start.DashContact&&start.Effect==Olca.Core.Logic.Dungeon.ActionSystem.DashContactEffect.InitialDamage&&start.Value>0&&battleSystem.LogicalFrame<36;
            if(!visible){ClearDashContactCue();return;}
            if(dashContactCue==null){
                var panel=new GameObject("DashContactCue448",typeof(RectTransform),typeof(Image));panel.transform.SetParent(transform,false);
                var rect=(RectTransform)panel.transform;rect.anchorMin=rect.anchorMax=new Vector2(.75f,1);rect.pivot=new Vector2(.5f,1);rect.anchoredPosition=new Vector2(0,-220);rect.sizeDelta=new Vector2(360,90);
                panel.GetComponent<Image>().raycastTarget=false;
                dashContactCue=PresentationText("DashContactCueLabel",panel.transform,Vector2.zero,rect.sizeDelta,24);
                dashContactCue.font=Resources.Load<Font>("OlcaUI/MenuText");dashContactCue.raycastTarget=false;dashContactCue.lineSpacing=1.2f;
                var label=dashContactCue.rectTransform;label.anchorMin=Vector2.zero;label.anchorMax=Vector2.one;label.offsetMin=new Vector2(12,6);label.offsetMax=new Vector2(-12,-6);
                dashContactCue.text="ダッシュ ショゲキ\n（カードとはベツ）";
            }
            // 初回カスタム・Pause・ヒットストップ中は同じ論理frameのまま。36frameで終了する。
            float alpha=Mathf.Clamp01((36-battleSystem.LogicalFrame)/18f);
            dashContactCue.transform.parent.gameObject.SetActive(true);
            dashContactCue.transform.parent.GetComponent<Image>().color=new Color(.02f,.07f,.12f,.88f*alpha);
            dashContactCue.color=new Color(1f,.87f,.72f,alpha);
        }
        private void ClearDashContactCue(){if(dashContactCue!=null)dashContactCue.transform.parent.gameObject.SetActive(false);}
        private Button rangeGuideButton;
        private bool rangeGuideRequested;
        private Olca.Presentation.Field.WorldBattleGridView rangeGuideGrid;
        private BattleSystem rangeGuideOwner;
        private void ResetRangeGuide(){rangeGuideRequested=false;if(rangeGuideGrid!=null)rangeGuideGrid.SetCardPreviewRequested(rangeGuideOwner,false);rangeGuideOwner=null;if(rangeGuideButton!=null)rangeGuideButton.gameObject.SetActive(false);}
        private void RefreshRangeGuide(bool visible)
        {
            bool supported=visible&&battleSystem.CardUsage.TryPreviewCurrentCard(out _,out _);
            if(!supported){ResetRangeGuide();if(nextCardLabel!=null)((RectTransform)nextCardLabel.transform.parent).sizeDelta=new Vector2(520,82);return;}
            if(rangeGuideButton==null){
                var obj=new GameObject("CardRangeGuide",typeof(RectTransform),typeof(Image),typeof(Button));obj.transform.SetParent(transform,false);
                var rect=(RectTransform)obj.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,0);rect.anchoredPosition=new Vector2(-380,140);rect.sizeDelta=new Vector2(210,82);
                obj.GetComponent<Image>().color=new Color(.04f,.2f,.25f,.95f);rangeGuideButton=obj.GetComponent<Button>();rangeGuideButton.navigation=new Navigation{mode=Navigation.Mode.None};
                rangeGuideButton.onClick.AddListener(()=>{rangeGuideRequested=!rangeGuideRequested;RefreshNextCard();});
                rangeGuideCaption=PresentationText("RangeGuideCaption",obj.transform,Vector2.zero,new Vector2(200,78),24);rangeGuideCaption.font=Resources.Load<Font>("OlcaUI/MenuText");rangeGuideCaption.raycastTarget=false;rangeGuideCaption.color=Color.white;rangeGuideCaption.resizeTextForBestFit=true;rangeGuideCaption.resizeTextMinSize=18;rangeGuideCaption.resizeTextMaxSize=24;
            }
            rangeGuideButton.gameObject.SetActive(true);
            if(rangeGuideGrid==null||!rangeGuideGrid.IsBoundTo(battleSystem)){
                if(rangeGuideGrid!=null)rangeGuideGrid.SetCardPreviewRequested(rangeGuideOwner,false);rangeGuideGrid=null;
                foreach(var grid in Object.FindObjectsByType<Olca.Presentation.Field.WorldBattleGridView>(FindObjectsSortMode.None))if(grid.IsBoundTo(battleSystem)){rangeGuideGrid=grid;break;}
            }
            if(rangeGuideGrid!=null){rangeGuideOwner=battleSystem;rangeGuideGrid.SetCardPreviewRequested(rangeGuideOwner,rangeGuideRequested);}
            rangeGuideCaption.text=rangeGuideRequested?"シャテイ（カリ）\nトジル":"シャテイ（カリ）\nカクニン";
            if(rangeGuideRequested){battleSystem.CardUsage.TryPreviewCurrentCard(out var guideTiles,out var landing);rangeGuideCaption.text=landing.HasValue?"チャクダン"+(landing.Value.X-battleSystem.Player.GridPosition.X)+"マスサキ\nトジル（カリ）":(guideTiles.Count>0?"シャテイ"+(guideTiles[0].X-battleSystem.Player.GridPosition.X)+"マス":"バンメンガイ")+"\nトジル（カリ）";nextCardLabel.text+="\nミズイロ＝メヤス / タテセン＝チャクダン\nイマのイチ・メイチュウホショウなし";if(landing.HasValue){if(!battleSystem.Field.IsInBounds(landing.Value))nextCardLabel.text+="（チャクダンはバンメンガイ）";else if(battleSystem.Field.IsHole(landing.Value))nextCardLabel.text+="（イマのチャクダンサキはアナ）";}}
            ((RectTransform)nextCardLabel.transform.parent).sizeDelta=new Vector2(520,rangeGuideRequested?115:82);
        }
        // 使用キューは変更せず、次に出るカードだけを毎描画で読み取る。
        private void RefreshNextCard()
        {
            bool visible=isActiveAndEnabled&&!customInspectionHidden&&battleSystem!=null&&!battleSystem.IsGameOver&&!battleSystem.CustomScreen.IsOpen&&!isCustomScreenOpen;
            if(!visible){if(nextCardLabel!=null)nextCardLabel.transform.parent.gameObject.SetActive(false);ResetRangeGuide();return;}
            if(nextCardLabel==null){
                var panel=new GameObject("NextBattleCard",typeof(RectTransform),typeof(Image));panel.transform.SetParent(transform,false);
                var rect=(RectTransform)panel.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,0);rect.anchoredPosition=new Vector2(0,140);rect.sizeDelta=new Vector2(520,82);
                var background=panel.GetComponent<Image>();background.color=new Color(.02f,.07f,.12f,.88f);background.raycastTarget=false;
                var label=new GameObject("NextBattleCardLabel",typeof(RectTransform),typeof(Text));label.transform.SetParent(panel.transform,false);
                nextCardLabel=label.GetComponent<Text>();nextCardLabel.font=Resources.Load<Font>("OlcaUI/MenuText");nextCardLabel.fontSize=26;nextCardLabel.color=Color.white;nextCardLabel.alignment=TextAnchor.MiddleCenter;nextCardLabel.raycastTarget=false;
                nextCardLabel.resizeTextForBestFit=true;nextCardLabel.resizeTextMinSize=18;nextCardLabel.resizeTextMaxSize=26;
                var lr=nextCardLabel.rectTransform;lr.anchorMin=Vector2.zero;lr.anchorMax=Vector2.one;lr.offsetMin=new Vector2(12,4);lr.offsetMax=new Vector2(-12,-4);
            }
            nextCardLabel.transform.parent.gameObject.SetActive(true);
            var usage=battleSystem.CardUsage;var card=usage.CurrentCard;
            if (card != null)
                nextCardLabel.text = "ツギ：" + Olca.Presentation.CustomScreen.CustomDisplay.Katakana(Olca.Presentation.CustomScreen.CustomDisplay.CardDisplayName(card)) + "\nノコリ " + usage.RemainingCount + " マイ";
            else if (!battleSystem.CustomScreen.HasCardsToSelect)
                nextCardLabel.text = "カードを使い切りました\n固有攻撃・移動で戦う";
            else if (battleSystem.CustomGauge.IsFull)
                nextCardLabel.text = "カードなし  /  カスタムでセンタク";
            else
                nextCardLabel.text = "カードなし / 固有攻撃・移動\nゲージ満タンでカード選択";
            RefreshRangeGuide(true);
        }

        private CombatStatusIconStrip statusIcons;

        internal bool ContainsPlayerStatusPoint(Vector2 screenPosition)
        {
            if (playerHpText == null || !playerHpText.isActiveAndEnabled) return false;

            var canvas = playerHpText.canvas?.rootCanvas;
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera : null;
            var hp = playerHpText.rectTransform;
            var frame = hp.parent as RectTransform;
            // HPの文字だけでなく、文字を囲む表示枠もタップ対象にする。
            if (frame != null && frame != customScreenContainer && frame.GetComponent<Image>() != null)
                hp = frame;

            return RectTransformUtility.RectangleContainsScreenPoint(hp, screenPosition, camera) ||
                (statusIcons != null && statusIcons.ContainsIconPoint(screenPosition, camera));
        }
        private void RefreshStatusIcons()
        {
            if(!isActiveAndEnabled||customInspectionHidden||battleSystem==null||battleSystem.IsGameOver||playerHpText==null||!playerHpText.isActiveAndEnabled){statusIcons?.Clear();return;}
            var entries=CombatStatusIcons.ForPlayer(battleSystem.Player);
            if(statusIcons==null){
                if(entries.Count==0)return;
                var obj=new GameObject("PlayerCombatStatusIcons",typeof(RectTransform));obj.transform.SetParent(transform,false);
                var rect=(RectTransform)obj.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.pivot=new Vector2(0,1);
                statusIcons=obj.AddComponent<CombatStatusIconStrip>();statusIcons.Configure(4);
            }
            statusIcons.Show(entries);
            PositionStatusIcons();
        }

        // 文字/カスタムの縮尺を継承せず、HPの実外周に追従する読取専用ドック。
        private void PositionStatusIcons()
        {
            var viewport=transform as RectTransform;
            if(statusIcons==null||statusIcons.VisibleCount==0||playerHpText==null||viewport==null)return;
            var rect=(RectTransform)statusIcons.transform;
            playerHpText.rectTransform.GetWorldCorners(customLayoutCorners);
            float hpRight=float.NegativeInfinity,hpBottom=float.PositiveInfinity,hpTop=float.NegativeInfinity;
            foreach(var point in customLayoutCorners){var local=transform.InverseTransformPoint(point);hpRight=Mathf.Max(hpRight,local.x);hpBottom=Mathf.Min(hpBottom,local.y);hpTop=Mathf.Max(hpTop,local.y);}
            float right=hpRight;
            var bg=customScreenContainer!=null?customScreenContainer.Find("BgCustom") as RectTransform:null;
            if(bg!=null){bg.GetWorldCorners(customLayoutCorners);foreach(var point in customLayoutCorners)right=Mathf.Max(right,transform.InverseTransformPoint(point).x);}
            float progress=Mathf.InverseLerp(CUSTOM_SCREEN_HIDDEN_X,CUSTOM_SCREEN_VISIBLE_X,customSlideX);
            float closedX=hpRight-rect.rect.width;
            if(customGaugeContainer!=null){customGaugeContainer.GetWorldCorners(customLayoutCorners);foreach(var point in customLayoutCorners)closedX=Mathf.Max(closedX,transform.InverseTransformPoint(point).x+12);}
            float x=Mathf.Lerp(closedX,right+12,progress);
            float y=Mathf.Lerp(hpBottom-12,hpTop-12,progress);
            x=Mathf.Clamp(x,viewport.rect.xMin+8,viewport.rect.xMax-rect.rect.width-8);
            y=Mathf.Clamp(y,viewport.rect.yMin+rect.rect.height+8,viewport.rect.yMax-8);
            rect.anchoredPosition=new Vector2(x-viewport.rect.center.x,y-viewport.rect.center.y);
        }

        private CancellationTokenSource animationCts;

        private Slider gaugeSlider;
        private Image gaugeFill;
        private GaugeSpriteSet gaugeSprites;
        private readonly GaugeSpritePlayback gaugePlayback = new GaugeSpritePlayback();
        private bool gaugeResetting;

        private Text transformationStatus, transformationCaption;
        private Olca.Unity.GeneratedSpriteAssets.Lease transformationAssets;
        private Image transformationFrame, transformationSweep, transformationIcon, transformationEffect;
        private Olca.Presentation.CustomScreen.CustomScreenView TransformationVisualSource
            => customScreenContainer==null?null:customScreenContainer.GetComponentInChildren<Olca.Presentation.CustomScreen.CustomScreenView>(true);
        private string TransformationName(string id)=>TransformationVisualSource?.GetTransformationName(id)??Olca.Presentation.CustomScreen.CustomDisplay.Katakana(id);
        private Text PresentationText(string name,Transform parent,Vector2 position,Vector2 size,int fontSize)
        {
            var obj=new GameObject(name,typeof(RectTransform),typeof(Text));obj.transform.SetParent(parent,false);
            var text=obj.GetComponent<Text>();text.font=playerHpText!=null?playerHpText.font:Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize=fontSize;text.alignment=TextAnchor.MiddleCenter;Olca.Presentation.Dungeon.UiLook.Label(text);
            var rect=text.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.anchoredPosition=position;rect.sizeDelta=size;return text;
        }
        private void EnsureTransformationVisual()
        {
            if(transformationStatus!=null)return;
            var hud=new GameObject("TransformationHudPanel",typeof(RectTransform),typeof(Image));hud.transform.SetParent(transform,false);
            var hr=(RectTransform)hud.transform;hr.anchorMin=hr.anchorMax=Vector2.one;hr.anchoredPosition=new Vector2(-550,-185);hr.sizeDelta=new Vector2(500,65);
            hud.GetComponent<Image>().color=Olca.Presentation.Dungeon.UiLook.Surface;hud.GetComponent<Image>().raycastTarget=false;
            transformationStatus=PresentationText("TransformationHud",hud.transform,Vector2.zero,new Vector2(480,60),26);
            var obj=new GameObject("TransformationPresentation",typeof(RectTransform),typeof(Image));obj.transform.SetParent(transform,false);
            var rect=(RectTransform)obj.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.anchoredPosition=new Vector2(250,60);rect.sizeDelta=new Vector2(600,180);
            transformationFrame=obj.GetComponent<Image>();transformationFrame.raycastTarget=false;
            var edge=obj.AddComponent<Outline>();edge.effectColor=new Color(.4f,.9f,1f,.5f);edge.effectDistance=new Vector2(1,1);
            // 文字より背面の共通素材。進行は既存の変身時計だけを参照する。
            var effect=new GameObject("TransformationEffect",typeof(RectTransform),typeof(Image));effect.transform.SetParent(obj.transform,false);
            transformationEffect=effect.GetComponent<Image>();transformationEffect.raycastTarget=false;transformationEffect.preserveAspect=true;
            var er=transformationEffect.rectTransform;er.anchorMin=Vector2.zero;er.anchorMax=Vector2.one;er.offsetMin=er.offsetMax=Vector2.zero;
            transformationCaption=PresentationText("TransformationCaption",obj.transform,Vector2.zero,new Vector2(550,100),30);
            transformationCaption.color=new Color(.75f,.97f,1f,1f);
            var captionEdge=transformationCaption.gameObject.AddComponent<Outline>();captionEdge.effectColor=new Color(.02f,.07f,.12f,.9f);captionEdge.effectDistance=new Vector2(1,-1);
            var line=new GameObject("TransformationSweep",typeof(RectTransform),typeof(Image));line.transform.SetParent(obj.transform,false);
            transformationSweep=line.GetComponent<Image>();transformationSweep.color=new Color(.25f,.85f,1f,.55f);transformationSweep.raycastTarget=false;
            var lr=(RectTransform)line.transform;lr.anchorMin=lr.anchorMax=new Vector2(.5f,.5f);lr.sizeDelta=new Vector2(3,140);
        }
        private void ResetTransformationVisual()
        {
            if(transformationFrame!=null)transformationFrame.gameObject.SetActive(false);
            if(transformationStatus!=null)transformationStatus.transform.parent.gameObject.SetActive(false);
        }
        private void UpdateTransformationVisual()
        {
            if(battleSystem==null||battleSystem.IsGameOver){ResetTransformationVisual();return;}
            EnsureTransformationVisual();var state=battleSystem.Transformations;
            transformationStatus.transform.parent.gameObject.SetActive(state.HasActive||state.ReleaseFramesRemaining>0);
            transformationStatus.text=state.HasActive?TransformationName(state.ActiveId)+" ノコリ "+state.RemainingPhases+" カイ":"変身なし（残り0回）";
            var sprite=state.HasActive?TransformationVisualSource?.GetTransformationIcon(state.ActiveId):null;
            if(transformationIcon==null&&sprite!=null){
                var icon=new GameObject("TransformationHudIcon",typeof(RectTransform),typeof(Image));icon.transform.SetParent(transformationStatus.transform.parent,false);
                transformationIcon=icon.GetComponent<Image>();transformationIcon.preserveAspect=true;transformationIcon.raycastTarget=false;
                var rect=(RectTransform)icon.transform;rect.anchorMin=rect.anchorMax=new Vector2(0,.5f);rect.anchoredPosition=new Vector2(32,0);rect.sizeDelta=new Vector2(48,48);
            }
            if(transformationIcon!=null){transformationIcon.sprite=sprite;transformationIcon.gameObject.SetActive(sprite!=null);}
            transformationStatus.rectTransform.anchoredPosition=new Vector2(sprite!=null?26:0,0);
            transformationStatus.rectTransform.sizeDelta=new Vector2(sprite!=null?428:480,60);
            bool activation=state.IsActivating&&!battleSystem.CustomScreen.IsOpen;
            bool release=state.ReleaseFramesRemaining>0;
            transformationFrame.gameObject.SetActive(activation||release);if(!activation&&!release)return;
            float progress=activation?1f-state.ActivationFramesRemaining/(float)state.ActivationDurationFrames:1f-state.ReleaseFramesRemaining/12f;
            transformationFrame.color=new Color(.6f,.92f,1f,activation ? .08f+.12f*Mathf.Sin(Mathf.PI*progress):.16f*(1f-progress));
            transformationEffect.sprite=Olca.Presentation.Effects.TransformationEffectSprites.Get(activation,transformationAssets??(transformationAssets=Olca.Unity.GeneratedSpriteAssets.Acquire(this)));
            transformationEffect.enabled=transformationEffect.sprite!=null;
            transformationEffect.color=new Color(1,1,1,.75f*(1f-progress));
            transformationCaption.text=activation?"ヘンシン  "+TransformationName(state.ActiveId):"変身解除";
            transformationSweep.rectTransform.anchoredPosition=new Vector2(-270f+540f*progress,0);
            transformationSweep.color=new Color(.25f,.85f,1f,.5f*(1f-progress));
        }

        // ========== 定数 ==========
        private const float CUSTOM_SCREEN_HIDDEN_X = -900f;  // 左端接続を保ち、縦ゲージ枠を画面内に残す閉じ位置
        private const float CUSTOM_SCREEN_VISIBLE_X = 0f;    // カスタム画面表示時のX座標（画面内）

        private float customSlideX = CUSTOM_SCREEN_HIDDEN_X;
        private readonly Vector3[] customLayoutCorners = new Vector3[4];

        // パネルと張り出すHP/ゲージを一体で収める。閉状態のHUD寸法は変更しない。
        private void SetCustomSlide(float x)
        {
            customSlideX = x;
            RefreshCustomLayout();
        }

        private Text floorContext;
        private int contextFloor, contextFloorCount;
        /// <summary>複数階の既存ルートだけ、探索HUDと同じ上中央で戦闘中も現在階を示す。保存や進行は参照しない。</summary>
        public void ConfigureFloorContext(int floorNumber, int floorCount)
        {
            contextFloor = floorNumber; contextFloorCount = floorCount;
            RefreshFloorContext();
        }
        private void RefreshFloorContext()
        {
            bool visible = isActiveAndEnabled && !customInspectionHidden && battleSystem != null && !battleSystem.IsGameOver &&
                contextFloorCount > 1 && contextFloor > 0 && contextFloor <= contextFloorCount;
            if (!visible) { if (floorContext != null) floorContext.gameObject.SetActive(false); return; }
            if (floorContext == null)
            {
                floorContext = PresentationText("BattleFloorContext472", transform, Vector2.zero, new Vector2(400,48), 28);
                floorContext.raycastTarget = false;
                floorContext.color = Color.white;
                var rect = floorContext.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f,1);
                rect.pivot = new Vector2(.5f,1);
                rect.anchoredPosition = new Vector2(0,-24);
                var outline = floorContext.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0,0,0,.85f);
                outline.effectDistance = new Vector2(1,-1);
            }
            floorContext.text = contextFloor + "カイ / " + contextFloorCount;
            floorContext.gameObject.SetActive(true);
        }
        private void LateUpdate(){RefreshCustomLayout();RefreshStatusIcons();RefreshNextCard();RefreshDashContactCue();RefreshFloorContext();}

        private void RefreshCustomLayout()
        {
            if (customScreenContainer == null) return;
            float fit = 1f;
            var viewport = customScreenContainer.parent as RectTransform;
            if (viewport != null && viewport.rect.width > 0f)
            {
                float right = customScreenContainer.rect.xMax;
                // 元背景の外周には、右側のHP枠とゲージも含まれる。
                var background = customScreenContainer.Find("BgCustom") as RectTransform;
                if (background != null)
                {
                    background.GetWorldCorners(customLayoutCorners);
                    foreach (var corner in customLayoutCorners)
                        right = Mathf.Max(right, customScreenContainer.InverseTransformPoint(corner).x);
                }
                if (right > 0f) fit = Mathf.Min(1f, viewport.rect.width * .5f / right);
            }
            float progress = Mathf.InverseLerp(CUSTOM_SCREEN_HIDDEN_X, CUSTOM_SCREEN_VISIBLE_X, customSlideX);
            float scale = Mathf.Lerp(1f, fit, progress);
            customScreenContainer.localScale = new Vector3(scale, scale, 1f);
            var position = customScreenContainer.anchoredPosition;
            position.x = customSlideX * scale;
            customScreenContainer.anchoredPosition = position;
            float aspect = viewport != null && viewport.rect.height > 0f ? viewport.rect.width / viewport.rect.height : 16f/9f;
            float narrow = Mathf.Clamp01((16f/9f-aspect)/(16f/9f-4f/3f));
            TransformationVisualSource?.ApplyNarrowLayout(narrow*progress);
            if(gaugeFill!=null&&gaugeSlider!=null&&gaugeSlider.fillRect!=null)
                gaugeFill.rectTransform.sizeDelta=((RectTransform)gaugeSlider.fillRect.parent).rect.size;
            PositionStatusIcons();
        }

        // ========== 初期化 ==========
        public void Initialize(BattleSystem battleSystem)
        {
            DetachBattleEvents();
            ConfigureFloorContext(0,0);
            Olca.Presentation.Dungeon.UiLook.Label(playerHpText);
            if(playerHpText!=null)playerHpText.color=Color.white;
            if(customGaugeLabel!=null){var label=customGaugeLabel.GetComponent<Text>();if(label!=null){Olca.Presentation.Dungeon.UiLook.Label(label);label.fontSize=26;label.text="CUSTOM";}}
            ResetGaugeVisual();
            gaugeResetting = false;
            isCustomScreenOpen = false;
            this.battleSystem = battleSystem;
            RefreshDashContactCue();
            EnsureGaugeVisual();
            EnsureCustomScreenBackdrop();
            customScreenBackdrop.gameObject.SetActive(false);

            // イベント購読
            battleSystem.CustomGauge.OnGaugeChanged += OnGaugeChanged;
            battleSystem.OnPlayerAttack += OnPlayerAttack;
            battleSystem.OnBattleEnd += OnBattleEnded;

            // 初期状態設定：カスタム画面コンテナを画面外に配置
            if (customScreenContainer != null)
            {
                SetCustomSlide(CUSTOM_SCREEN_HIDDEN_X);
            }

            // CustomGaugeLabelのみ初期状態で非表示
            if (customGaugeLabel != null) customGaugeLabel.SetActive(false);

            Refresh();
        }

        // カスタム画面の表示だけを暗くし、フィールドや入力処理は変更しない。
        private void EnsureCustomScreenBackdrop()
        {
            if (customScreenBackdrop != null) return;
            var backdrop = new GameObject("CustomScreenBackdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = (RectTransform)backdrop.transform;
            rect.SetParent(transform, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            customScreenBackdrop = backdrop.GetComponent<Image>();
            customScreenBackdrop.color = new Color(.02f,.08f,.12f,.38f);
            customScreenBackdrop.raycastTarget = false;
        }

        // 元の50×750の面内に描く。フィルは一定寸法のまま、Sliderの高さでクリップする。
        private void EnsureGaugeVisual()
        {
            if(gaugeSlider!=null||customGaugeContainer==null)return;
            gaugeSlider=customGaugeContainer.GetComponentInChildren<Slider>(true);
            if(gaugeSlider==null||gaugeSlider.fillRect==null)return;
            gaugeSprites=new GaugeSpriteSet();
            var original=gaugeSlider.fillRect.GetComponent<Image>();
            if(original!=null){original.enabled=false;original.raycastTarget=false;}
            if(gaugeSlider.fillRect.GetComponent<RectMask2D>()==null)gaugeSlider.fillRect.gameObject.AddComponent<RectMask2D>();
            var area=(RectTransform)gaugeSlider.fillRect.parent;
            var energy=new GameObject("GaugeEnergy",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            energy.transform.SetParent(gaugeSlider.fillRect,false);gaugeFill=energy.GetComponent<Image>();
            var rect=gaugeFill.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,0);rect.pivot=new Vector2(.5f,0);
            rect.anchoredPosition=Vector2.zero;rect.sizeDelta=area.rect.size;
            gaugeFill.sprite=gaugeSprites.Fill;gaugeFill.color=Color.white;gaugeFill.type=Image.Type.Simple;gaugeFill.raycastTarget=false;
            var background=gaugeSlider.transform.Find("Background")?.GetComponent<Image>();
            if(background!=null){background.sprite=gaugeSprites.Track;background.color=Color.white;background.type=Image.Type.Simple;background.raycastTarget=false;}
        }
        private void Update() {Olca.Unity.BattleVisualClock.SetPaused(this,battleSystem!=null&&(battleSystem.IsDarkening||battleSystem.IsHitStopped));UpdateGaugeVisual();UpdateTransformationVisual();foreach(var label in GetComponentsInChildren<UnityEngine.UI.Text>(true))label.text=Olca.Presentation.CustomScreen.CustomDisplay.Katakana(label.text);}
        private void UpdateGaugeVisual()
        {
            if(gaugeFill==null)return;
            bool full=isActiveAndEnabled&&battleSystem!=null&&!battleSystem.IsGameOver&&battleSystem.CustomGauge.IsFull&&!gaugeResetting;
            int frame=gaugePlayback.Sample(full,battleSystem?.LogicalFrame??0);
            gaugeFill.sprite=frame<0?gaugeSprites.Fill:gaugeSprites.FullFrames[frame];
        }
        private void ResetGaugeVisual()
        {
            gaugePlayback.Reset();
            if(gaugeFill!=null&&gaugeSprites!=null)gaugeFill.sprite=gaugeSprites.Fill;
        }

        private void OnBattleEnded(BattleResult result) {ConfigureFloorContext(0,0);ClearDashContactCue();ResetRangeGuide();if(nextCardLabel!=null)nextCardLabel.transform.parent.gameObject.SetActive(false);statusIcons?.Clear();Olca.Unity.BattleVisualClock.SetPaused(this,false);ResetGaugeVisual();ResetTransformationVisual();}

        /// <summary>撤退等でセッションを破棄する。古い開閉処理が再表示しないよう所有権を先に外す。</summary>
        public void EndSessionPresentation() => EndSessionPresentationCore(true);

        /// <summary>実体破棄ではレイアウトを再生成せず、演出とモデルの購読だけを返却する。</summary>
        public void ReleaseSessionPresentation() => EndSessionPresentationCore(false);

        private void EndSessionPresentationCore(bool restoreLayout)
        {
            var previous = animationCts;
            animationCts = null;
            previous?.Cancel(); previous?.Dispose();
            TransformationVisualSource?.StopHandPresentation();
            isCustomScreenOpen = false; gaugeResetting = false;
            if (customScreenBackdrop != null) customScreenBackdrop.gameObject.SetActive(false);
            if (restoreLayout && customScreenContainer != null) {
                SetCustomSlide(CUSTOM_SCREEN_HIDDEN_X);
            }
            if (customGaugeLabel != null) customGaugeLabel.SetActive(false);
            DetachBattleEvents(); battleSystem = null;ConfigureFloorContext(0,0);statusIcons?.Clear();RefreshNextCard();ClearDashContactCue();
            Olca.Unity.BattleVisualClock.SetPaused(this,false);
            ResetGaugeVisual(); ResetTransformationVisual();
        }

        private void OnDisable() {if(floorContext!=null)floorContext.gameObject.SetActive(false);ClearDashContactCue();ResetRangeGuide();if(nextCardLabel!=null)nextCardLabel.transform.parent.gameObject.SetActive(false);statusIcons?.Clear();Olca.Unity.BattleVisualClock.SetPaused(this,false);ResetGaugeVisual();ResetTransformationVisual();}

        private void DetachBattleEvents()
        {
            if (battleSystem == null) return;
            battleSystem.CustomGauge.OnGaugeChanged -= OnGaugeChanged;
            battleSystem.OnPlayerAttack -= OnPlayerAttack;
            battleSystem.OnBattleEnd -= OnBattleEnded;
        }

        // ========== 更新 ==========
        public void Refresh()
        {
            if (battleSystem == null) return;

            RefreshStatusIcons();
            UpdateTransformationVisual();
            // プレイヤーHP表示（数値のみ）
            var player = battleSystem.Player;
            if (playerHpText != null)
                playerHpText.text = $"{player.CurrentHp}";

            // カスタムゲージ表示（カスタム画面が開いていない場合のみ）
            if (!isCustomScreenOpen && customGaugeContainer != null)
            {
                var slider = customGaugeContainer.GetComponentInChildren<Slider>();
                if (slider != null)
                    slider.value = battleSystem.CustomGauge.NormalizedGauge;
            }
            UpdateGaugeVisual();
            // フィールド・敵の更新は GameFieldView.RefreshBattleField() が担当
        }

        // ========== カスタム画面制御（UniTaskベース） ==========
        /// <summary>
        /// カスタム画面を開く（UniTaskベースのアニメーション）
        /// Phase2: オーバーランを含むスライドインアニメーション
        /// </summary>
        public void OpenCustomScreen()
        {
            if (isCustomScreenOpen) return;
            isCustomScreenOpen = true;
            EnsureCustomScreenBackdrop();
            customScreenBackdrop.gameObject.SetActive(!customInspectionHidden);

            // 前回のアニメーションをキャンセル
            animationCts?.Cancel();
            animationCts = new CancellationTokenSource();

            // アニメーション実行（非同期）
            AnimateCustomScreenOpenAsync(animationCts.Token).Forget();
        }

        /// <summary>
        /// カスタム画面を閉じる（UniTaskベースのアニメーション）
        /// Phase2: オーバーランを含むスライドアウトアニメーション
        /// アニメーション完了まで待つ
        /// </summary>
        public int CloseDurationFrames => Olca.Core.Logic.Integration.LogicalFrameClock.DurationFrames(animationDuration);

        public async UniTask CloseCustomScreenAsync()
        {
            // 勝敗による強制終了でも、画面外で手札を生成し続けない。
            TransformationVisualSource?.StopHandPresentation();
            if (!isCustomScreenOpen) return;
            isCustomScreenOpen = false;
            if (customScreenBackdrop != null) customScreenBackdrop.gameObject.SetActive(false);

            // 前回のアニメーションをキャンセル
            animationCts?.Cancel();
            var closingCts = new CancellationTokenSource();
            animationCts = closingCts;

            // アニメーション実行（完了まで待つ）
            gaugeResetting = true;
            ResetGaugeVisual();
            try
            {
                await AnimateCustomScreenCloseAsync(closingCts.Token);
            }
            catch
            {
                if (ReferenceEquals(animationCts, closingCts))
                {
                    isCustomScreenOpen = true;
                    if (customScreenBackdrop != null) customScreenBackdrop.gameObject.SetActive(!customInspectionHidden);
                }
                throw;
            }
            finally
            {
                if (ReferenceEquals(animationCts, closingCts)) gaugeResetting = false;
            }
        }

        // ========== IBattleView 明示的実装 ==========
        /// <summary>
        /// IBattleView.CloseCustomScreenAsync の実装。
        /// UniTask版をTask に変換して返す。
        /// </summary>
        async System.Threading.Tasks.Task IBattleView.CloseCustomScreenAsync()
            => await CloseCustomScreenAsync();

        // ========== アニメーション実装（UniTask） ==========
        /// <summary>
        /// カスタム画面を開くアニメーション
        /// 画面外 → オーバーラン → 定位置
        /// </summary>
        private async UniTask AnimateCustomScreenOpenAsync(CancellationToken ct)
        {
            if (customScreenContainer == null) return;

            // 「準備中」ラベルを表示
            if (customGaugeLabel != null) customGaugeLabel.SetActive(true);

            // Phase 1: 画面外 → オーバーラン (0.25秒、EaseOutQuad)
            float phase1Duration = animationDuration * 0.625f; // 0.25秒
            float elapsed = 0f;

            while (elapsed < phase1Duration)
            {
                elapsed += Olca.Unity.GameplayPause.DeltaTime;
                float t = elapsed / phase1Duration;
                float easedT = EaseOutQuad(t);

                float currentX = Mathf.Lerp(CUSTOM_SCREEN_HIDDEN_X, CUSTOM_SCREEN_VISIBLE_X + overshootAmount, easedT);
                SetCustomSlide(currentX);

                await Olca.Unity.GameplayPause.NextFrame(ct);
            }

            // Phase 2: オーバーラン → 定位置 (0.15秒、EaseInQuad)
            float phase2Duration = animationDuration * 0.375f; // 0.15秒
            elapsed = 0f;

            while (elapsed < phase2Duration)
            {
                elapsed += Olca.Unity.GameplayPause.DeltaTime;
                float t = elapsed / phase2Duration;
                float easedT = EaseInQuad(t);

                float currentX = Mathf.Lerp(CUSTOM_SCREEN_VISIBLE_X + overshootAmount, CUSTOM_SCREEN_VISIBLE_X, easedT);
                SetCustomSlide(currentX);

                await Olca.Unity.GameplayPause.NextFrame(ct);
            }

            // 最終位置を保証
            SetCustomSlide(CUSTOM_SCREEN_VISIBLE_X);
        }

        /// <summary>
        /// カスタム画面を閉じるアニメーション
        /// 定位置 → オーバーラン → 画面外
        /// </summary>
        private async UniTask AnimateCustomScreenCloseAsync(CancellationToken ct)
        {
            if (customScreenContainer == null) return;

            // Phase 1: 定位置 → オーバーラン (0.15秒、EaseOutQuad)
            float phase1Duration = animationDuration * 0.375f; // 0.15秒
            float elapsed = 0f;

            while (elapsed < phase1Duration)
            {
                elapsed += Olca.Unity.GameplayPause.DeltaTime;
                float t = elapsed / phase1Duration;
                float easedT = EaseOutQuad(t);

                float currentX = Mathf.Lerp(CUSTOM_SCREEN_VISIBLE_X, CUSTOM_SCREEN_VISIBLE_X + overshootAmount, easedT);
                SetCustomSlide(currentX);

                await Olca.Unity.GameplayPause.NextFrame(ct);
            }

            // Phase 2: オーバーラン → 画面外 (0.25秒、EaseInQuad)
            float phase2Duration = animationDuration * 0.625f; // 0.25秒
            elapsed = 0f;

            while (elapsed < phase2Duration)
            {
                elapsed += Olca.Unity.GameplayPause.DeltaTime;
                float t = elapsed / phase2Duration;
                float easedT = EaseInQuad(t);

                float currentX = Mathf.Lerp(CUSTOM_SCREEN_VISIBLE_X + overshootAmount, CUSTOM_SCREEN_HIDDEN_X, easedT);
                SetCustomSlide(currentX);

                await Olca.Unity.GameplayPause.NextFrame(ct);
            }

            // 最終位置を保証
            SetCustomSlide(CUSTOM_SCREEN_HIDDEN_X);

            // 「準備中」ラベルを非表示
            if (customGaugeLabel != null) customGaugeLabel.SetActive(false);

            // カスタムゲージを0にリセット（急速アニメーション）
            await AnimateGaugeResetAsync(ct);
        }

        /// <summary>
        /// カスタムゲージを最大から0へ急速にアニメーション
        /// </summary>
        private async UniTask AnimateGaugeResetAsync(CancellationToken ct)
        {
            if (customGaugeContainer == null) return;

            var slider = customGaugeContainer.GetComponentInChildren<Slider>();
            if (slider == null) return;

            // 消費量はモデルが確定済み。描画時間による独自の減少アニメーションを作らない。
            ct.ThrowIfCancellationRequested();
            slider.value=battleSystem?.CustomGauge.NormalizedGauge??0;
            await UniTask.CompletedTask;
        }

        // ========== イージング関数 ==========
        /// <summary>
        /// EaseOutQuad: 速く始まり、ゆっくり終わる
        /// </summary>
        private float EaseOutQuad(float t)
        {
            return 1f - (1f - t) * (1f - t);
        }

        /// <summary>
        /// EaseInQuad: ゆっくり始まり、速く終わる
        /// </summary>
        private float EaseInQuad(float t)
        {
            return t * t;
        }

        // ========== イベントハンドラー ==========
        private void OnGaugeChanged(float newValue)
        {
            UpdateGaugeVisual();
            if (!isCustomScreenOpen && customGaugeContainer != null)
            {
                var slider = customGaugeContainer.GetComponentInChildren<Slider>();
                if (slider != null)
                {
                    slider.value = newValue;
                }
            }
        }

        private void OnPlayerAttack(Enemy target, int damage)
        {
            Debug.Log($"プレイヤーが{target.Name}に{damage}ダメージ！");
            // ダメージ数値表示（後で実装）
        }

        private void OnDestroy()
        {
            if(transformationEffect!=null)transformationEffect.sprite=null;transformationAssets?.Dispose();transformationAssets=null;
            statusIcons?.Clear();
            // アニメーション用CancellationTokenをキャンセル
            animationCts?.Cancel();
            animationCts?.Dispose();

            DetachBattleEvents();
            ResetGaugeVisual();
            gaugeSprites?.Dispose();gaugeSprites=null;
        }
    }
}

namespace Olca.Presentation.Battle
{
    /// <summary>単純なUI図形から生成する固定外形の独立Sprite。既存イラストの加工はしない。</summary>
    public sealed class GaugeSpriteSet : System.IDisposable
    {
        public const int Width=128,Height=1920;
        public Sprite Track{get;}
        public Sprite Fill{get;}
        public Sprite[] FullFrames{get;}
        private readonly System.Collections.Generic.List<Sprite> owned=new System.Collections.Generic.List<Sprite>();
        public GaugeSpriteSet()
        {
            var pixels=new PixelSource();
            Track=Create("GaugeTrack",pixels.Create(-2));Fill=Create("GaugeFill",pixels.Create(-1));
            FullFrames=new Sprite[GaugeSpritePlayback.FrameCount];
            for(int i=0;i<FullFrames.Length;i++)FullFrames[i]=Create("GaugeFull_"+i,pixels.Create(i));
        }
        private static bool Inside(int x,int y,int inset)
        {
            const int corner=14;
            return x>=inset&&x<Width-inset&&y>=inset&&y<Height-inset&&
                x+y>=inset*2+corner&&Width-1-x+y>=inset*2+corner&&
                x+Height-1-y>=inset*2+corner&&Width-1-x+Height-1-y>=inset*2+corner;
        }
        // 各満タンコマの光は240行ずつの循環移動。float色のまま一度計算し、
        // Color32への変換を済ませた未マスク行をコピーして同じ角形状だけを適用する。
        // View内の生成中だけ保持し、共有static cacheやUnity資産の所有は増やさない。
        private sealed class PixelSource
        {
            private readonly Color32[] track=new Color32[Width],trackMarks=new Color32[Width],fill=new Color32[Width];
            private readonly Color32[] light=new Color32[Width*Height];
            public PixelSource()
            {
                var colors=new Color[Width];
                for(int x=0;x<Width;x++){
                    track[x]=TrackColor(x,Height/2+4);trackMarks[x]=TrackColor(x,Height/2);
                    if(x<16||x>=Width-16)continue;
                    float middle=1-Mathf.Abs(x-Width*.5f)/(Width*.5f);
                    Color color=new Color(.06f+.10f*middle,.33f+.19f*middle,.43f+.18f*middle,.82f);
                    if(x%24<2)color=Color.Lerp(color,new Color(.3f,.82f,.88f,.9f),.3f);
                    colors[x]=color;fill[x]=color;
                }
                // 光の循環距離は上下対称。同じ距離の行は丸め済みRGBAを共有する。
                for(int y=0;y<=Height/2;y++){
                    float delta=y;
                    float amount=Mathf.Exp(-delta*delta/(260f*260f))*.65f;
                    int row=y*Width;
                    for(int x=16;x<Width-16;x++)light[row+x]=Color.Lerp(colors[x],new Color(.68f,1f,1f,.98f),amount);
                    int mirror=Height-y;
                    if(mirror<Height&&mirror!=y)System.Array.Copy(light,row,light,mirror*Width,Width);
                }
            }
            private static Color32 TrackColor(int x,int y)
            {
                Color color=Color.clear;
                if(Inside(x,y,4)){
                    color=new Color(.055f,.13f,.18f,.7f);
                    if(!Inside(x,y,7))color=new Color(.33f,.88f,.94f,.85f);
                    else if(!Inside(x,y,14)&&Inside(x,y,12))color=new Color(.28f,.69f,.76f,.45f);
                    if(y%(Height/12)<3&&(x<26||x>Width-27))color=new Color(.5f,.94f,.98f,.55f);
                }
                return color;
            }
            public Color32[] Create(int frame)
            {
                if(frame< -2||frame>=GaugeSpritePlayback.FrameCount)throw new System.ArgumentOutOfRangeException(nameof(frame));
                var pixels=new Color32[Width*Height];
                for(int y=0;y<Height;y++){
                    if(frame== -2){
                        if(y>=28&&y<Height-28)System.Array.Copy(y%(Height/12)<3?trackMarks:track,0,pixels,y*Width,Width);
                        else for(int x=0;x<Width;x++)pixels[y*Width+x]=TrackColor(x,y);
                    }else{
                        if(frame== -1)System.Array.Copy(fill,0,pixels,y*Width,Width);
                        else System.Array.Copy(light,((y-frame*(Height/8)+Height)%Height)*Width,pixels,y*Width,Width);
                        if(y<30||y>=Height-30)for(int x=0;x<Width;x++)if(!Inside(x,y,16))pixels[y*Width+x]=default;
                    }
                }
                return pixels;
            }
        }
        private Sprite Create(string name,Color32[] pixels)
        {
            var texture=new Texture2D(Width,Height,TextureFormat.RGBA32,false){name=name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
            texture.SetPixels32(pixels);texture.Apply(false,true);
            var sprite=Sprite.Create(texture,new Rect(0,0,Width,Height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);sprite.name=name;sprite.hideFlags=HideFlags.HideAndDontSave;owned.Add(sprite);return sprite;
        }
        public void Dispose()
        {
            foreach(var sprite in owned){var texture=sprite.texture;if(Application.isPlaying){Object.Destroy(sprite);Object.Destroy(texture);}else{Object.DestroyImmediate(sprite);Object.DestroyImmediate(texture);}}
            owned.Clear();
        }
    }
}
