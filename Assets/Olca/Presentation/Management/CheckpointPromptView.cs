using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Olca.Presentation.Management
{
    /// <summary>checkpoint案内の表示世代と操作だけを管理し、復元/保存の判断は所有しない。</summary>
    public sealed class CheckpointPromptView : MonoBehaviour
    {
        private readonly Dictionary<Button,Button.ButtonClickedEvent> actions=new Dictionary<Button,Button.ButtonClickedEvent>();
        private Func<bool> allowed;
        private bool clicked;private int clickFrame;
        public ManagedScreenContext Context {get;private set;}
        public void Initialize(Func<bool> allowed){this.allowed=allowed;foreach(var b in GetComponentsInChildren<Button>(true))actions.Add(b,b.onClick);}
        public void Show(ManagedScreenContext context)
        {
            Context=context;clicked=false;
            foreach(var pair in actions){var action=pair.Value;var button=pair.Key;button.onClick=new Button.ButtonClickedEvent();button.onClick.AddListener(()=>{if(this!=null&&button!=null&&button.isActiveAndEnabled&&button.IsInteractable()&&ReferenceEquals(Context,context)&&context.IsCurrent&&!context.DialogBlocksInput&&(allowed?.Invoke()??false)&&(!clicked||clickFrame!=Time.frameCount)){clicked=true;clickFrame=Time.frameCount;action.Invoke();}});}
            gameObject.SetActive(true);transform.SetAsLastSibling();
        }
        public void Hide(){Context=null;gameObject.SetActive(false);}
        private void OnDisable(){Context?.NotifyHidden();Context=null;}
        private void OnDestroy(){Context?.NotifyHidden();Context=null;allowed=null;actions.Clear();}
    }
}

namespace Olca.Presentation.Exploration
{
    /// <summary>外界検証地形の表示。位置/時計/保存は所有せずSessionの連続座標を投影する。</summary>
    public sealed partial class OutsideExplorationView : MonoBehaviour
    {
        private Olca.Presentation.Management.ManagedScreenContext context;
        private Olca.Core.Logic.Integration.OutsideExplorationSession.PresentationLease presentation;
        private Olca.Unity.MenuPadScope menu;
        private Image kamuiPortrait;private Text kamuiLabel;
        private long kamuiShortcutEpoch;private Button back,pause,kamuiShortcut;private bool covered;private int uncoveredFrame=-1;
        private Action returned,entered;private Func<bool> canEnter;private Func<string> interactionHint;private Func<bool> trialRoute,transientInputBlocked;private Button entrance;private Text entranceTitle,entranceActionHint;private Text trialRouteHint;private Image trialDoor;private RectTransform reloadPoint;private Text reloadPointLabel;
        private Func<Olca.Core.Domain.Card,Sprite> cardIcon;
        private Olca.Core.Logic.Integration.OutsideExplorationCards renderedCards;
        private bool renderedDeckLocation;
        private Text handHeading,selectionGuideText,movementGuideText,cardUseText;private Func<string> cardUseGuide;private Action<Olca.Core.Logic.Integration.OutsideExplorationSession.PresentationLease,Olca.Core.Logic.Integration.OutsideExplorationCards,int,long> handPressed;private Func<string> selectionGuide,movementGuide;
        private readonly Text[] handNames=new Text[3],handCosts=new Text[3];
        private readonly Image[] handIcons=new Image[3],handSelectionMarks=new Image[3];
        private readonly Button[] handButtons=new Button[3];
        private Func<int,Sprite> authoredStaggerSprite;
        private Sprite StaggerSprite(){var actor=presentation?.Player;return actor?.IsStaggered==true?authoredStaggerSprite?.Invoke(Math.Max(0,actor.StaggerDurationFrames-actor.StaggerRemainingFrames)):null;}
        private Image outsideBackground;private AspectRatioFitter backgroundCover;private Sprite originalOutsideBackground,annexCaveBackground;
        private bool forestPreview,ruinsPreview;private Button forestSwitch,ruinsSwitch;private readonly Image[] forestLayers=new Image[3],ruinsLayers=new Image[3];
        private Sprite idleSprite,riseSprite,apexSprite,fallSprite;private AnimationClip moveClip,idleClip;private SpriteRenderer motionSample;
        private readonly System.Collections.Generic.List<(Image image,Text label)> landingViews=new System.Collections.Generic.List<(Image,Text)>();
        private OutsideWorldProjection504 worldProjection;
        private Material outsideWorldMaterial;private float outsideWorldOrtho;
        private float worldCenter504,worldVertical504;
        internal OutsideWorldProjection504 WorldProjection504=>worldProjection;
        public void ConfigureWorldPresentation(Camera camera,Func<IDisposable> suspendDungeon)
        {
            if(worldProjection!=null)throw new InvalidOperationException("外界worldの束縛が重複しています");
            worldProjection=new OutsideWorldProjection504(camera,outsideWorldMaterial,outsideWorldOrtho,suspendDungeon);
            worldProjection.CreateBackdrop(GetComponent<Image>().color);GetComponent<Image>().color=Color.clear;
            pixelsPerWorldUnit=OutsideWorldProjection504.GeometryUnitsPerWorldUnit;AdoptWorldShapes504();
        }
        private static bool IsWorldShape504(string name)
        {
            string[] prefixes={"OutsideOriginalBackground","OutsideForestLayer","OutsideRuinsLayer","OutsideEntryGround","OutsideEntryPlayer","OutsideTrialDungeonMarker","OutsideRecoveryMarker","OutsideLandingSurface-","OutsideMapDoorMarker","OutsideTrialFireKamui","OutsideDefensiveField","OutsideDashAfterimage","OutsideValidationWall-","OutsideTrialFloorGap-","OutsideTrialWater-","OutsideTrialTarget","OutsideSecondTrial","OutsideSlimeLandingMarker","OutsideGoblinLockedRange","OutsideGoblinDownSwing","OutsideTrialSword","OutsideSwordTrail","OutsideSwordSpriteTrail","OutsideAuthoredSwordLight","OutsideAuthoredHitSpark","TrialOutsideBombClip","OutsideShotWallContact461","TrialStraightShot","OutsideProvisional","OutsideHealingEffect","OutsideShieldActivation","OutsideShieldHitEffect"};
            // 操作button、HUD、数値・名前の注釈はCanvasへ残す。
            if(name=="OutsideTrialTargetName"||name.Contains("NamePlate")||name.EndsWith("Hp")||name.EndsWith("Gauge")||name.Contains("Caption"))return false;
            foreach(var prefix in prefixes)if(name.StartsWith(prefix,StringComparison.Ordinal))return true;return false;
        }
        private void AdoptWorldShapes504()
        {
            if(worldProjection==null)return;var shapes=new List<Transform>();foreach(Transform child in transform)if(IsWorldShape504(child.name))shapes.Add(child);
            foreach(var shape in shapes)worldProjection.Adopt(shape);
            var existing=new List<Transform>();foreach(Transform child in worldProjection.Layout)existing.Add(child);foreach(var shape in existing)worldProjection.Adopt(shape);
        }
        // 独立区画の背後に親HUDを残さない。子自身にはCanvasGroupを付けない。
        private readonly Dictionary<CanvasGroup,(float alpha,bool interactable,bool raycasts,bool owned)> parentHud504=new Dictionary<CanvasGroup,(float,bool,bool,bool)>();
        private void SetParentHud504(bool hidden)
        {
            if(!hidden){foreach(var item in parentHud504){if(item.Key==null)continue;item.Key.alpha=item.Value.alpha;item.Key.interactable=item.Value.interactable;item.Key.blocksRaycasts=item.Value.raycasts;if(item.Value.owned){if(Application.isPlaying)Destroy(item.Key);else DestroyImmediate(item.Key);}}parentHud504.Clear();return;}
            foreach(Transform child in transform)
            {
                if(branchView441!=null&&child==branchView441.transform)continue;
                var group=child.GetComponent<CanvasGroup>();bool owned=group==null;if(owned)group=child.gameObject.AddComponent<CanvasGroup>();
                if(!parentHud504.ContainsKey(group))parentHud504.Add(group,(group.alpha,group.interactable,group.blocksRaycasts,owned));
                group.alpha=0;group.interactable=false;group.blocksRaycasts=false;
            }
        }
        private float UiUnitsPerWorld504=>worldProjection==null?pixelsPerWorldUnit:((RectTransform)transform).rect.width/worldProjection.ViewportWidth;
        private void ProjectWorldHud504()
        {
            if(worldProjection==null)return;var size=((RectTransform)transform).rect.size;float sx=size.x/(worldProjection.ViewportWidth*pixelsPerWorldUnit),sy=size.y/WorldViewHeight504;
            foreach(Transform child in transform){var rect=child as RectTransform;if(rect==null||rect.anchorMin!=new Vector2(0,.21f)||rect.anchorMax!=rect.anchorMin)continue;var at=rect.anchoredPosition;rect.anchoredPosition=new Vector2(at.x*sx,at.y*sy);}
        }
        private float WorldViewHeight504=>worldProjection?.ViewportHeight*pixelsPerWorldUnit??((RectTransform)transform).rect.height;
        private Transform WorldSpace504=>worldProjection?.Layout??transform;
        private void RefreshWorld504(bool draw=false){if(worldProjection==null||!IsOpen)return;AdoptWorldShapes504();bool childLive=branchView441!=null&&branchView441.Live;SetParentHud504(childLive);worldProjection.SetChildVisible(childLive);if(draw)worldProjection.Sync(worldCenter504,worldVertical504);else worldProjection.SetFrame(worldCenter504,worldVertical504);}
        private Image player,terrain;private Text leftEnd,rightEnd,gaugeLabel;private RectTransform gaugeFill;private long lastGaugeUnits=-1,lastGaugeMaximum=-1;private float pixelsPerWorldUnit;
        public bool CanPlay=>IsOpen&&transientInputBlocked?.Invoke()!=true&&!covered&&Time.frameCount!=uncoveredFrame&&!context.DialogBlocksInput&&Olca.Unity.MenuPadScope.IsTopmost(transform);
        public bool IsOpen=>context?.IsCurrent==true&&presentation?.IsCurrent==true&&gameObject.activeInHierarchy;
        public static GameObject Create(Transform parent,Font font,Olca.Unity.ResourceManager resources)
        {
            var root=new GameObject("OutsideExplorationView",typeof(RectTransform),typeof(Image));root.SetActive(false);root.transform.SetParent(parent,false);
            try{root.AddComponent<OutsideExplorationView>().Initialize(font,resources);return root;}
            catch{if(UnityEngine.Application.isPlaying)Destroy(root);else DestroyImmediate(root);throw;}
        }
        private void Initialize(Font font,Olca.Unity.ResourceManager resources)
        {
            var rect=(RectTransform)transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;GetComponent<Image>().color=new Color(.02f,.05f,.08f,1);
            outsideWorldMaterial=resources.GetShared<Material>("OlcaSystem/WorldDungeonBackground");outsideWorldOrtho=resources.GetShared<GameObject>("OlcaSystem/GameplayCamera").GetComponent<Camera>().orthographicSize;
            var source=resources.GetShared<GameObject>("OlcaSystem/WorldPresentation");
            Sprite Find(string name){foreach(var sr in source.GetComponentsInChildren<SpriteRenderer>(true))if(sr.name==name)return sr.sprite;throw new InvalidOperationException("外界入口の共有素材がありません: "+name);}
            Image Picture(string name,Sprite sprite,Vector2 min,Vector2 max){if(sprite==null)throw new InvalidOperationException("外界入口の画像がありません: "+name);var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(transform,false);var image=go.GetComponent<Image>();image.sprite=sprite;image.raycastTarget=false;var r=image.rectTransform;r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;return image;}
            var background=outsideBackground=Picture("OutsideOriginalBackground",originalOutsideBackground=Find("DungeonBackground"),Vector2.zero,Vector2.one);annexCaveBackground=resources.FindShared<Sprite>("OlcaUI/AnnexCaveSpritePilot");var cover=backgroundCover=background.gameObject.AddComponent<AspectRatioFitter>();cover.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;cover.aspectRatio=background.sprite.rect.width/background.sprite.rect.height;
            // 自作の三層は地形・敵より後ろ。同じ中央coverで比率を保つ。保存対象にはしない。
            for(int layer=0;layer<3;layer++){
                var image=forestLayers[layer]=Picture("OutsideForestLayer"+layer,CreateForestLayer(layer),Vector2.zero,Vector2.one);
                var fit=image.gameObject.AddComponent<AspectRatioFitter>();fit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;fit.aspectRatio=384f/216;image.gameObject.SetActive(false);
            }
            for(int layer=0;layer<3;layer++){
                var image=ruinsLayers[layer]=Picture("OutsideRuinsLayer"+layer,CreateRuinsLayer(layer),Vector2.zero,Vector2.one);
                var fit=image.gameObject.AddComponent<AspectRatioFitter>();fit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;fit.aspectRatio=384f/216;image.gameObject.SetActive(false);
            }
            terrain=Picture("OutsideEntryGround",Find("Ground"),Vector2.zero,new Vector2(1,.21f));terrain.type=Image.Type.Tiled;
            var field=source.GetComponent<Olca.Presentation.Field.GameFieldView>();var idle=idleSprite=field.AuthoredIdlePlayerSprite;authoredStaggerSprite=field.AuthoredStaggerSprite;
            riseSprite=field.AuthoredJumpRiseSprite;apexSprite=field.AuthoredJumpApexSprite;fallSprite=field.AuthoredJumpFallSprite;moveClip=field.AuthoredMoveClip;idleClip=field.AuthoredIdleClip;
            if(moveClip!=null){var sampler=new GameObject("OutsideImportedMotionSample",typeof(SpriteRenderer),typeof(Animator));sampler.transform.SetParent(transform,false);motionSample=sampler.GetComponent<SpriteRenderer>();motionSample.enabled=false;var animator=sampler.GetComponent<Animator>();animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;animator.enabled=false;}
            player=Picture("OutsideEntryPlayer",idle,new Vector2(0,.21f),new Vector2(0,.21f));player.rectTransform.pivot=idle.pivot/idle.rect.size;pixelsPerWorldUnit=1080f/(2*resources.GetShared<GameObject>("OlcaSystem/GameplayCamera").GetComponent<Camera>().orthographicSize);player.rectTransform.sizeDelta=new Vector2(idle.bounds.size.x,idle.bounds.size.y)*pixelsPerWorldUnit;player.rectTransform.localScale=new Vector3(-1,1,1);
            InitializeTraversal(resources,field);InitializeTrialSword(font,field);InitializeKickEffects(font);
            var header=Picture("OutsideHeadingSurface",resources.GetShared<Sprite>("OlcaUI/window"),new Vector2(0,1),Vector2.one);header.type=Image.Type.Sliced;header.rectTransform.pivot=new Vector2(.5f,1);header.rectTransform.sizeDelta=new Vector2(0,120);
            var factory=new Olca.Presentation.Management.GameplayPanelFactory(transform,font,null);var title=factory.Label("OutsideExplorationTitle",transform,new Vector2(0,1),new Vector2(630,-62),new Vector2(1180,70));title.text="外界探索  /  ケンショウ チケイ";title.alignment=TextAnchor.MiddleLeft;title.fontSize=28;title.color=Olca.Presentation.Dungeon.UiLook.Ink;title.rectTransform.anchorMin=new Vector2(0,1);title.rectTransform.anchorMax=Vector2.one;title.rectTransform.offsetMin=new Vector2(40,-97);title.rectTransform.offsetMax=new Vector2(-580,-27);
            InitializeItemHud(factory);
            forestSwitch=factory.Button("OutsideForestPreview","モリ ミホン（カリ）",transform,new Vector2(0,.5f),new Vector2(195,-130));forestSwitch.GetComponent<RectTransform>().sizeDelta=new Vector2(350,48);forestSwitch.navigation=new Navigation{mode=Navigation.Mode.None};Olca.Presentation.Dungeon.UiLook.Button(forestSwitch);forestSwitch.gameObject.SetActive(false);
            forestSwitch.onClick.AddListener(()=>{if(CanPlay&&presentation.Core.TrialMapId==Olca.Core.Logic.Integration.OutsideTrialRoute.AnnexMapId){ruinsPreview=false;forestPreview=!forestPreview;Render();ClearFocus();}});

            ruinsSwitch=factory.Button("OutsideRuinsPreview","イセキ ミホン（カリ）",transform,new Vector2(0,1),new Vector2(195,-460));ruinsSwitch.GetComponent<RectTransform>().sizeDelta=new Vector2(350,48);ruinsSwitch.navigation=new Navigation{mode=Navigation.Mode.None};Olca.Presentation.Dungeon.UiLook.Button(ruinsSwitch);ruinsSwitch.gameObject.SetActive(false);
            ruinsSwitch.onClick.AddListener(()=>{if(CanPlay&&presentation.Core.TrialMapId==Olca.Core.Logic.Integration.OutsideTrialRoute.AnnexMapId){forestPreview=false;ruinsPreview=!ruinsPreview;Render();ClearFocus();}});
            InitializeBranch441(factory);
            recoveryPoint=factory.Button("OutsideRecoveryPoint","ケンショウ カイフク（カリ）",transform,new Vector2(0,.21f),Vector2.zero);recoveryPoint.GetComponent<RectTransform>().sizeDelta=new Vector2(350,104);Olca.Presentation.Dungeon.UiLook.Button(recoveryPoint);recoveryPoint.gameObject.SetActive(false);
            recoveryMarker=Picture("OutsideRecoveryMarker",resources.GetShared<Sprite>("OlcaUI/window"),new Vector2(0,.21f),new Vector2(0,.21f));recoveryMarker.type=Image.Type.Sliced;recoveryMarker.color=new Color(.25f,.85f,.95f,.75f);recoveryMarker.rectTransform.pivot=new Vector2(.5f,0);recoveryMarker.rectTransform.sizeDelta=new Vector2(96,10);recoveryMarker.transform.SetSiblingIndex(player.transform.GetSiblingIndex());recoveryMarker.gameObject.SetActive(false);
            outsideHp=factory.Label("OutsidePlayerHp",transform,new Vector2(1,1),new Vector2(-255,-320),new Vector2(470,42));outsideHp.fontSize=24;outsideHp.color=Color.white;outsideHp.resizeTextForBestFit=true;outsideHp.resizeTextMinSize=18;outsideHp.resizeTextMaxSize=24;outsideHp.raycastTarget=false;
            outsidePoise=factory.Label("OutsidePlayerPoise",transform,Vector2.one,new Vector2(-255,-278),new Vector2(470,32));outsidePoise.fontSize=18;outsidePoise.color=Color.white;outsidePoise.raycastTarget=false;
            var poiseTrack=new GameObject("OutsidePlayerPoiseTrack",typeof(RectTransform),typeof(Image));poiseTrack.transform.SetParent(transform,false);var poiseRect=(RectTransform)poiseTrack.transform;poiseRect.anchorMin=poiseRect.anchorMax=Vector2.one;poiseRect.pivot=new Vector2(0,.5f);poiseRect.anchoredPosition=new Vector2(-470,-300);poiseRect.sizeDelta=new Vector2(430,6);var poiseBack=poiseTrack.GetComponent<Image>();poiseBack.color=new Color(.12f,.13f,.08f,1);poiseBack.raycastTarget=false;
            var poiseFill=new GameObject("OutsidePlayerPoiseFill",typeof(RectTransform),typeof(Image));poiseFill.transform.SetParent(poiseTrack.transform,false);outsidePoiseFill=poiseFill.GetComponent<Image>();outsidePoiseFill.color=new Color(.95f,.8f,.27f,1);outsidePoiseFill.raycastTarget=false;var poiseFillRect=(RectTransform)poiseFill.transform;poiseFillRect.anchorMin=poiseFillRect.anchorMax=new Vector2(0,.5f);poiseFillRect.pivot=new Vector2(0,.5f);poiseFillRect.anchoredPosition=Vector2.zero;poiseFillRect.sizeDelta=new Vector2(430,6);
            gaugeLabel=factory.Label("OutsideCardGaugeLabel",transform,new Vector2(0,1),new Vector2(240,-148),new Vector2(400,28));gaugeLabel.fontSize=22;gaugeLabel.alignment=TextAnchor.MiddleLeft;gaugeLabel.color=Color.white;gaugeLabel.raycastTarget=false;gaugeLabel.horizontalOverflow=HorizontalWrapMode.Wrap;gaugeLabel.verticalOverflow=VerticalWrapMode.Truncate;gaugeLabel.resizeTextForBestFit=true;gaugeLabel.resizeTextMinSize=18;gaugeLabel.resizeTextMaxSize=22;
            var track=new GameObject("OutsideCardGaugeTrack",typeof(RectTransform),typeof(Image));track.transform.SetParent(transform,false);var trackImage=track.GetComponent<Image>();trackImage.color=new Color(.05f,.14f,.2f,.94f);trackImage.raycastTarget=false;var trackRect=track.GetComponent<RectTransform>();trackRect.anchorMin=trackRect.anchorMax=new Vector2(0,1);trackRect.pivot=new Vector2(0,.5f);trackRect.anchoredPosition=new Vector2(40,-174);trackRect.sizeDelta=new Vector2(400,10);
            var fill=new GameObject("OutsideCardGaugeFill",typeof(RectTransform),typeof(Image));fill.transform.SetParent(track.transform,false);var fillImage=fill.GetComponent<Image>();fillImage.color=new Color(.55f,.88f,1,1);fillImage.raycastTarget=false;gaugeFill=fill.GetComponent<RectTransform>();gaugeFill.anchorMin=gaugeFill.anchorMax=new Vector2(0,.5f);gaugeFill.pivot=new Vector2(0,.5f);gaugeFill.anchoredPosition=new Vector2(2,0);gaugeFill.sizeDelta=new Vector2(396,6);
            movementGuideText=factory.Label("OutsideMovementGuide",transform,new Vector2(0,1),new Vector2(380,-244),new Vector2(680,128));movementGuideText.font=Resources.Load<Font>("OlcaUI/LINESeedJP-Bold")??movementGuideText.font;movementGuideText.lineSpacing=1.3f;movementGuideText.fontSize=18;movementGuideText.alignment=TextAnchor.MiddleLeft;movementGuideText.color=Color.white;movementGuideText.raycastTarget=false;movementGuideText.horizontalOverflow=HorizontalWrapMode.Wrap;movementGuideText.verticalOverflow=VerticalWrapMode.Truncate;movementGuideText.resizeTextForBestFit=true;movementGuideText.resizeTextMinSize=16;movementGuideText.resizeTextMaxSize=18;
            handHeading=factory.Label("OutsideHandHeading",transform,Vector2.one,new Vector2(-365,-145),new Vector2(650,36));handHeading.fontSize=20;handHeading.alignment=TextAnchor.MiddleLeft;handHeading.color=Color.white;handHeading.raycastTarget=false;
            for(int slot=0;slot<3;slot++){
                float x=-580+slot*220;
                var hit=new GameObject("OutsideHandButton"+slot,typeof(RectTransform),typeof(Image),typeof(Button));hit.transform.SetParent(transform,false);
                var hitRect=hit.GetComponent<RectTransform>();hitRect.anchorMin=hitRect.anchorMax=Vector2.one;hitRect.anchoredPosition=new Vector2(x,-195);hitRect.sizeDelta=new Vector2(204,66);
                var hitImage=hit.GetComponent<Image>();hitImage.color=new Color(.05f,.12f,.16f,.35f);handButtons[slot]=hit.GetComponent<Button>();handButtons[slot].targetGraphic=hitImage;handButtons[slot].transition=Selectable.Transition.None;handButtons[slot].navigation=new Navigation{mode=Navigation.Mode.None};
                var mark=new GameObject("OutsideHandSelected"+slot,typeof(RectTransform),typeof(Image));mark.transform.SetParent(hit.transform,false);handSelectionMarks[slot]=mark.GetComponent<Image>();handSelectionMarks[slot].color=new Color(.65f,.95f,1,1);handSelectionMarks[slot].raycastTarget=false;var mr=mark.GetComponent<RectTransform>();mr.anchorMin=new Vector2(0,0);mr.anchorMax=new Vector2(1,0);mr.anchoredPosition=new Vector2(0,2);mr.sizeDelta=new Vector2(0,3);
                // 名前は上段の全幅を使い、アイコンはコスト横へ収める。手札の操作領域は変えない。
                var icon=new GameObject("OutsideHandIcon"+slot,typeof(RectTransform),typeof(Image));icon.transform.SetParent(transform,false);handIcons[slot]=icon.GetComponent<Image>();handIcons[slot].raycastTarget=false;handIcons[slot].preserveAspect=true;var ir=handIcons[slot].rectTransform;ir.anchorMin=ir.anchorMax=Vector2.one;ir.anchoredPosition=new Vector2(x-72,-210);ir.sizeDelta=new Vector2(32,32);
                handNames[slot]=factory.Label("OutsideHandName"+slot,transform,Vector2.one,new Vector2(x,-180),new Vector2(184,28));var label=handNames[slot];label.fontSize=20;label.alignment=TextAnchor.MiddleLeft;label.color=Color.white;label.raycastTarget=false;label.resizeTextForBestFit=true;label.resizeTextMinSize=16;label.resizeTextMaxSize=20;
                // 実メニューフォントの単行高を確保し、コスト全文が切り落とされないようにする。
                handCosts[slot]=factory.Label("OutsideHandCost"+slot,transform,Vector2.one,new Vector2(x+20,-210),new Vector2(138,32));handCosts[slot].fontSize=18;handCosts[slot].alignment=TextAnchor.MiddleLeft;handCosts[slot].color=new Color(.7f,.89f,1);handCosts[slot].raycastTarget=false;
            }
            selectionGuideText=factory.Label("OutsideSelectionGuide",transform,Vector2.one,new Vector2(-370,-246),new Vector2(650,26));selectionGuideText.fontSize=18;selectionGuideText.color=Color.white;selectionGuideText.raycastTarget=false;selectionGuideText.resizeTextForBestFit=true;selectionGuideText.resizeTextMinSize=16;selectionGuideText.resizeTextMaxSize=18;
            for(int i=0;i<5;i++){var button=factory.Button(i==0?"OutsideSupplyChest":i==1?"OutsidePoisonSupplyChest":i==2?"OutsideTrialPoisonPoint":i==3?"OutsideCardSupplyChest":"OutsideShopPoint","ホキュウバコ（カリ）",transform,new Vector2(0,.21f),Vector2.zero);button.GetComponent<RectTransform>().sizeDelta=new Vector2(420,140);Olca.Presentation.Dungeon.UiLook.Button(button);button.gameObject.SetActive(false);var label=button.GetComponentInChildren<Text>();label.rectTransform.offsetMin=new Vector2(18,8);label.rectTransform.offsetMax=new Vector2(-18,-8);label.horizontalOverflow=HorizontalWrapMode.Wrap;label.verticalOverflow=VerticalWrapMode.Truncate;supplySlots[i]=new SupplySlot{Button=button,Index=i,X=i==0?Olca.Core.Logic.Integration.OutsideTrialRoute.SupplyX:i==1?Olca.Core.Logic.Integration.OutsideTrialRoute.PoisonSupplyX:i==2?Olca.Core.Logic.Integration.OutsideTrialRoute.PoisonTrialX:i==3?Olca.Core.Logic.Integration.OutsideTrialRoute.CardSupplyX:Olca.Core.Logic.Integration.OutsideTrialRoute.ShopX};}

            cardUseText=factory.Label("OutsideCardUseGuide",transform,new Vector2(1,0),new Vector2(-450,180),new Vector2(700,96));cardUseText.fontSize=20;cardUseText.alignment=TextAnchor.MiddleLeft;cardUseText.color=Color.white;cardUseText.raycastTarget=false;
            leftEnd=factory.Label("OutsideLeftBoundary",transform,new Vector2(0,.21f),new Vector2(0,-35),new Vector2(140,60));leftEnd.font=Resources.Load<Font>("OlcaUI/LINESeedJP-Bold")??leftEnd.font;leftEnd.text="左端";leftEnd.fontSize=24;leftEnd.color=Color.white;leftEnd.raycastTarget=false;
            rightEnd=factory.Label("OutsideRightBoundary",transform,new Vector2(0,.21f),new Vector2(0,-35),new Vector2(140,60));rightEnd.font=Resources.Load<Font>("OlcaUI/LINESeedJP-Bold")??rightEnd.font;rightEnd.text="右端";rightEnd.fontSize=24;rightEnd.color=Color.white;rightEnd.raycastTarget=false;
            // 白い細字の周囲だけを濃紺で縁取り、ガラス窓や背景全体の明るさは維持する。
            void OutlineHud(Text text){var edge=text.gameObject.AddComponent<Outline>();edge.effectColor=new Color(.025f,.075f,.10f,.85f);edge.effectDistance=new Vector2(1,-1);edge.useGraphicAlpha=true;}
            foreach(var label in new[]{outsideHp,outsidePoise,gaugeLabel,movementGuideText,handHeading,selectionGuideText,cardUseText,leftEnd,rightEnd})OutlineHud(label);
            foreach(var label in handNames)OutlineHud(label);foreach(var label in handCosts)OutlineHud(label);
            pause=factory.Button("PauseOutsideExploration","ポーズ",transform,Vector2.one,new Vector2(-430,-62));Olca.Presentation.Dungeon.UiLook.Button(pause);
            back=factory.Button("CloseOutsideExploration","戻る",transform,Vector2.one,new Vector2(-160,-62));Olca.Presentation.Dungeon.UiLook.Button(back);
            kamuiShortcut=factory.Button("OutsideKamuiShortcut","カムイ",transform,new Vector2(1,0),new Vector2(-160,70));kamuiShortcut.GetComponent<RectTransform>().sizeDelta=new Vector2(240,90);kamuiShortcut.navigation=new Navigation{mode=Navigation.Mode.None};Olca.Presentation.Dungeon.UiLook.Button(kamuiShortcut);kamuiShortcut.gameObject.SetActive(false);
            // 専用顔素材が揃うまで、既存の固定待機コマの顔をUIマスクで借用する。画像・セーブは加工しない。
            kamuiLabel=kamuiShortcut.GetComponentInChildren<Text>();kamuiLabel.rectTransform.anchorMin=kamuiLabel.rectTransform.anchorMax=new Vector2(.5f,.5f);kamuiLabel.rectTransform.sizeDelta=new Vector2(148,72);kamuiLabel.rectTransform.anchoredPosition=new Vector2(36,0);kamuiLabel.fontSize=20;kamuiLabel.resizeTextForBestFit=false;
            var faceMask=new GameObject("OutsideKamuiPortraitMask",typeof(RectTransform),typeof(Image),typeof(RectMask2D));faceMask.transform.SetParent(kamuiShortcut.transform,false);var faceRect=(RectTransform)faceMask.transform;faceRect.anchorMin=faceRect.anchorMax=new Vector2(.5f,.5f);faceRect.sizeDelta=new Vector2(64,64);faceRect.anchoredPosition=new Vector2(-78,0);var faceBack=faceMask.GetComponent<Image>();faceBack.color=new Color(.03f,.12f,.19f,1);faceBack.raycastTarget=false;
            var face=new GameObject("OutsideKamuiPortraitImage",typeof(RectTransform),typeof(Image));face.transform.SetParent(faceMask.transform,false);kamuiPortrait=face.GetComponent<Image>();kamuiPortrait.raycastTarget=false;kamuiPortrait.rectTransform.anchorMin=kamuiPortrait.rectTransform.anchorMax=new Vector2(.5f,.5f);kamuiPortrait.rectTransform.sizeDelta=new Vector2(256,256);kamuiPortrait.rectTransform.anchoredPosition=new Vector2(0,-80);kamuiPortrait.enabled=false;

            var doorObject=new GameObject("OutsideTrialDungeonMarker",typeof(RectTransform),typeof(Image));doorObject.transform.SetParent(transform,false);trialDoor=doorObject.GetComponent<Image>();trialDoor.sprite=resources.GetShared<Sprite>("OlcaUI/window");trialDoor.type=Image.Type.Sliced;trialDoor.color=new Color(.15f,.45f,.55f,.92f);trialDoor.raycastTarget=false;var doorRect=trialDoor.rectTransform;doorRect.anchorMin=doorRect.anchorMax=new Vector2(0,.21f);doorRect.pivot=new Vector2(.5f,0);doorRect.sizeDelta=new Vector2(140,200);doorObject.transform.SetSiblingIndex(player.transform.GetSiblingIndex());
            var reloadObject=new GameObject("OutsideReloadPoint",typeof(RectTransform),typeof(Image));reloadObject.transform.SetParent(transform,false);reloadPoint=reloadObject.GetComponent<RectTransform>();reloadPoint.anchorMin=reloadPoint.anchorMax=new Vector2(0,.21f);reloadObject.GetComponent<Image>().color=new Color(.025f,.07f,.1f,.9f);reloadObject.GetComponent<Image>().raycastTarget=false;
            reloadPointLabel=factory.Label("OutsideReloadPointLabel",reloadPoint,new Vector2(.5f,.5f),Vector2.zero,new Vector2(210,48));reloadPointLabel.fontSize=24;reloadPointLabel.alignment=TextAnchor.MiddleCenter;reloadPointLabel.color=Color.white;reloadPointLabel.raycastTarget=false;reloadPointLabel.resizeTextForBestFit=true;reloadPointLabel.resizeTextMinSize=18;reloadPointLabel.resizeTextMaxSize=24;
            entrance=factory.Button("OutsideDungeonEntrance","ダンジョン イリグチ",transform,new Vector2(0,.21f),new Vector2(0,340));entrance.GetComponent<RectTransform>().sizeDelta=new Vector2(340,100);entrance.navigation=new Navigation{mode=Navigation.Mode.None};entranceTitle=entrance.GetComponentInChildren<Text>();entranceTitle.rectTransform.anchorMin=entranceTitle.rectTransform.anchorMax=new Vector2(.5f,.5f);entranceTitle.rectTransform.sizeDelta=new Vector2(320,42);entranceTitle.rectTransform.anchoredPosition=new Vector2(0,22);entranceTitle.fontSize=24;entranceTitle.color=new Color(.6f,.94f,1f);entranceTitle.raycastTarget=false;
            entranceActionHint=factory.Label("OutsideEntranceActionHint",entrance.transform,new Vector2(.5f,.5f),new Vector2(0,-23),new Vector2(320,40));entranceActionHint.fontSize=22;entranceActionHint.color=Color.white;entranceActionHint.raycastTarget=false;entranceActionHint.gameObject.SetActive(false);trialRouteHint=factory.Label("OutsideTrialRouteHint",transform,new Vector2(.5f,0),new Vector2(0,75),new Vector2(1100,60));trialRouteHint.font=Resources.Load<Font>("OlcaUI/LINESeedJP-Bold")??trialRouteHint.font;trialRouteHint.fontSize=22;trialRouteHint.color=Color.white;trialRouteHint.resizeTextForBestFit=true;trialRouteHint.resizeTextMinSize=18;trialRouteHint.resizeTextMaxSize=22;
        }
        // 利用判定は呼出側の既存条件を使い、目印と操作案内だけを分離する。
        private void RenderEntranceHint(bool visible,bool available,bool grounded,string key)
        {
            entrance.gameObject.SetActive(visible);entrance.interactable=available;
            // 空中では以前の非表示時と同様に、背面の入力を遮らない。
            entrance.image.raycastTarget=grounded;entrance.image.enabled=grounded;
            bool show=visible&&available&&!string.IsNullOrWhiteSpace(key)&&key!="ミワリアテ"&&key!="未割当";
            entranceActionHint.gameObject.SetActive(show);entranceActionHint.text=show?("["+key+"] 調べる"):"";
        }
        private static float EntranceTitleOffset(Rect label,Rect actor,Rect viewport)
        {
            if(!label.Overlaps(actor))return 0;
            const float gap=16;float half=label.width*.5f;float left=actor.xMin-gap-half,right=actor.xMax+gap+half;
            bool Fits(float center)=>center-half>=viewport.xMin+gap&&center+half<=viewport.xMax-gap;
            float target=Fits(right)?right:left;
            if(!Fits(target))target=Fits(left)?left:right;
            return target-label.center.x;
        }
        private Rect BoundsInView(RectTransform value)
        {
            var corners=new Vector3[4];value.GetWorldCorners(corners);var min=new Vector2(float.PositiveInfinity,float.PositiveInfinity);var max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            foreach(var point in corners){Vector2 local;if(worldProjection!=null&&value.IsChildOf(worldProjection.Layout)){var screen=worldProjection.Camera.WorldToScreenPoint(point);var canvas=GetComponentInParent<Canvas>();RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,screen,canvas!=null&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null,out local);}else local=transform.InverseTransformPoint(point);min=Vector2.Min(min,local);max=Vector2.Max(max,local);}
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
        // 操作領域は固定したまま、空中で重なる入口名だけをキャラの横へ避ける。
        private void PlaceEntranceTitle(bool grounded)
        {
            entranceTitle.rectTransform.anchoredPosition=new Vector2(0,22);entranceTitle.text="ダンジョン イリグチ";
            if(grounded||!entrance.gameObject.activeInHierarchy)return;
            float shift=EntranceTitleOffset(BoundsInView(entranceTitle.rectTransform),BoundsInView(player.rectTransform),((RectTransform)transform).rect);
            entranceTitle.rectTransform.anchoredPosition+=new Vector2(shift,0);
            if(shift!=0)entranceTitle.text=shift>0?"< ダンジョン イリグチ":"ダンジョン イリグチ >";
        }
        // 操作できない空中で本体と重なる詳細だけを隠す。地点の目印と操作判定は固定。
        private void PlaceRecoveryPanel(bool grounded)
        {
            if(recoveryMarker==null||recoveryPoint==null)return;
            bool visible=recoveryPoint.gameObject.activeSelf;
            recoveryMarker.gameObject.SetActive(visible);
            var p=recoveryPoint.GetComponent<RectTransform>().anchoredPosition;
            recoveryMarker.rectTransform.anchoredPosition=new Vector2(p.x,p.y-340);
            if(visible&&!grounded&&BoundsInView((RectTransform)recoveryPoint.transform).Overlaps(BoundsInView(player.rectTransform)))recoveryPoint.gameObject.SetActive(false);
        }
        // 空中、または利用不可の高い足場で本体を覆う補給button全体だけを隠す。Shop/操作可能な入口は維持する。
        private void PlaceSupplyPanels(bool grounded)
        {
            if(grounded&&(presentation?.Core.Height??0)==0)return;
            var actor=BoundsInView(player.rectTransform);
            foreach(var slot in supplySlots)if(slot!=null&&slot.Index<4&&slot.Button.gameObject.activeSelf&&(!grounded||!slot.Button.interactable)&&
                BoundsInView((RectTransform)slot.Button.transform).Overlaps(actor))slot.Button.gameObject.SetActive(false);
        }
        // ワールド追従の案内だけを避け、固定HUDやゲーム座標は動かさない。
        private void PlaceReloadBelowVitals()
        {
            Rect LocalRect(RectTransform value)=>new Rect((Vector2)value.localPosition+value.rect.min,value.rect.size);
            var hp=LocalRect(outsideHp.rectTransform);var poise=LocalRect(outsidePoise.rectTransform);
            var hud=Rect.MinMaxRect(Mathf.Min(hp.xMin,poise.xMin)-12,Mathf.Min(hp.yMin,poise.yMin)-12,Mathf.Max(hp.xMax,poise.xMax)+12,Mathf.Max(hp.yMax,poise.yMax)+12);
            var point=LocalRect(reloadPoint);if(!point.Overlaps(hud))return;
            var position=reloadPoint.localPosition;position.y-=point.yMax-hud.yMin;reloadPoint.localPosition=position;
        }
        public void Show(Olca.Presentation.Management.ManagedScreenContext owner,Olca.Core.Logic.Integration.OutsideExplorationSession.PresentationLease lease,Action onBack,Action onPause=null,Func<Olca.Core.Domain.Card,Sprite> icon=null,Func<string> selectionGuide=null,Func<string> movementGuide=null,Action onEntrance=null,Func<bool> canEnter=null,Func<string> interactionHint=null,Func<bool> trialRoute=null,Func<bool> inputBlocked=null,Action<Olca.Core.Logic.Integration.OutsideExplorationSession.PresentationLease,Olca.Core.Logic.Integration.OutsideExplorationCards,int,long> handPressed=null,Func<string> cardUseGuide=null)
        {
            Hide();this.handPressed=handPressed;this.cardUseGuide=cardUseGuide;transientInputBlocked=inputBlocked;this.trialRoute=trialRoute;this.entered=onEntrance;this.canEnter=canEnter;this.interactionHint=interactionHint;this.selectionGuide=selectionGuide;this.movementGuide=movementGuide;cardIcon=icon;renderedCards=null;handHeading.text="";covered=false;uncoveredFrame=-1;context=owner;presentation=lease;returned=onBack;gameObject.SetActive(true);worldProjection?.Show();transform.SetAsLastSibling();
            var captured=owner;var capturedLease=lease;var capturedCards=lease.Cards;BindItemHudUse(owner,lease);
            BindHandSelection(owner,lease,capturedCards);
            entrance.onClick=new Button.ButtonClickedEvent();entrance.onClick.AddListener(()=>{if(this!=null&&ReferenceEquals(context,captured)&&captured.IsCurrent&&capturedLease.IsCurrent&&CanPlay&&Olca.Core.Logic.Integration.OutsideTrialRoute.CanInspect(capturedLease.Core)&&(this.canEnter?.Invoke()??false))entered?.Invoke();});
            back.onClick=new Button.ButtonClickedEvent();back.onClick.AddListener(()=>{if(this!=null&&ReferenceEquals(context,captured)&&captured.IsCurrent&&capturedLease.IsCurrent&&transientInputBlocked?.Invoke()!=true&&!covered&&Time.frameCount!=uncoveredFrame&&!captured.DialogBlocksInput)returned?.Invoke();});
            if(pause!=null){pause.gameObject.SetActive(onPause!=null);pause.onClick=new Button.ButtonClickedEvent();pause.onClick.AddListener(()=>{if(this!=null&&ReferenceEquals(context,captured)&&captured.IsCurrent&&capturedLease.IsCurrent&&CanPlay)onPause?.Invoke();});}
            if(landingViews.Count==0){var factory=new Olca.Presentation.Management.GameplayPanelFactory(transform,back.GetComponentInChildren<Text>().font,null);
                foreach(var surface in lease.Core.Definition.LandingSurfaces){var go=new GameObject("OutsideLandingSurface-"+surface.Id,typeof(RectTransform),typeof(Image));go.transform.SetParent(transform,false);var image=go.GetComponent<Image>();image.sprite=terrain.sprite;image.type=Image.Type.Tiled;image.color=new Color(.8f,.95f,1,.9f);image.raycastTarget=false;var rect=image.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(0,.21f);rect.pivot=new Vector2(0,1);
                    var label=factory.Label("OutsideLandingLabel-"+surface.Id,transform,new Vector2(0,.21f),Vector2.zero,new Vector2(300,32));label.text="ケンショウ アシバ";label.fontSize=20;label.color=Color.white;label.raycastTarget=false;image.transform.SetSiblingIndex(player.transform.GetSiblingIndex());label.transform.SetSiblingIndex(player.transform.GetSiblingIndex());
                    var lip=new GameObject("RuinsPlatformEdges",typeof(RectTransform));lip.transform.SetParent(image.transform,false);var lr=(RectTransform)lip.transform;lr.anchorMin=Vector2.zero;lr.anchorMax=Vector2.one;lr.offsetMin=lr.offsetMax=Vector2.zero;
                    void Edge(string name,Vector2 min,Vector2 max,Vector2 size){var e=new GameObject(name,typeof(RectTransform),typeof(Image));e.transform.SetParent(lip.transform,false);var im=e.GetComponent<Image>();im.color=new Color(.73f,.94f,1,1);im.raycastTarget=false;var er=im.rectTransform;er.anchorMin=min;er.anchorMax=max;er.anchoredPosition=Vector2.zero;er.sizeDelta=size;}
                    Edge("Top",new Vector2(0,1),Vector2.one,new Vector2(0,3));Edge("Left",Vector2.zero,new Vector2(0,1),new Vector2(3,0));Edge("Right",new Vector2(1,0),Vector2.one,new Vector2(3,0));lip.SetActive(false);landingViews.Add((image,label));}}
            menu=new Olca.Unity.MenuPadScope(()=>CanPlay){CancelOnly=true,SuppressPadCancel=true};menu.Bind(transform,back.name,()=>back.onClick.Invoke());UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(back.gameObject);Render();
        }
        /// <summary>探索HUDの専用ボタン。古い画面/leaseや覆われた画面からは開かない。</summary>
        public void ConfigureKamuiShortcut(Action action)
        {
            if(kamuiShortcut==null)return;long ticket=++kamuiShortcutEpoch;var owner=context;var lease=presentation;
            kamuiShortcut.onClick=new Button.ButtonClickedEvent();kamuiShortcut.gameObject.SetActive(action!=null);kamuiShortcut.interactable=CanPlay;RenderKamuiShortcut();
            kamuiShortcut.onClick.AddListener(()=>{if(this!=null&&ticket==kamuiShortcutEpoch&&kamuiShortcut.isActiveAndEnabled&&action!=null&&ReferenceEquals(context,owner)&&owner?.IsCurrent==true&&ReferenceEquals(presentation,lease)&&lease?.IsCurrent==true&&CanPlay)action();});
        }
        private void RenderKamuiShortcut()
        {
            if(kamuiShortcut==null||!kamuiShortcut.gameObject.activeSelf||kamuiLabel==null||kamuiPortrait==null)return;
            var style=presentation?.Player?.DepartureStyle;string name=style==null?"—":style.Id==Olca.Core.Domain.DepartureStyleDefinition.BasicId?"通常":(style.Name);
            kamuiLabel.text="カムイ\n"+name;
            // 現在のジャンプ/移動コマや左右向きを顔へ転用せず、同じ待機コマを読み続ける。
            kamuiPortrait.sprite=style==null?null:ResolveBodyCostume(idleSprite);kamuiPortrait.enabled=kamuiPortrait.sprite!=null;
        }
        private void ClearKamuiShortcut(){if(kamuiPortrait!=null){kamuiPortrait.sprite=null;kamuiPortrait.enabled=false;}if(kamuiLabel!=null)kamuiLabel.text="カムイ";kamuiShortcutEpoch++;if(kamuiShortcut!=null){kamuiShortcut.onClick=new Button.ButtonClickedEvent();kamuiShortcut.gameObject.SetActive(false);}}
        public void SetCovered(bool value)
        {
            if(!value&&branchView441!=null&&branchView441.Live)return;
            if(covered==value)return;covered=value;
            if(value){ClearItemPresses();menu?.Suspend();ClearFocus();transform.SetAsFirstSibling();}
            else if(IsOpen){uncoveredFrame=Time.frameCount;transform.SetAsLastSibling();menu?.Bind(transform,back.name,()=>back.onClick.Invoke());UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(back.gameObject);}
        }
        // 小数表示を切り捨て、整数コストの消費可能量や満量を過大表示しない。
        public static string FormatCardGauge(Olca.Core.Logic.Integration.OutsideCardGauge gauge)
        {
            if(gauge==null)throw new ArgumentNullException(nameof(gauge));
            decimal shown=(gauge.CurrentUnits*10/Olca.Core.Logic.Integration.OutsideCardGauge.UnitsPerPoint)/10m;
            return "カードゲージ  "+shown.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" / "+gauge.Maximum.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        private Button recoveryPoint;private Image recoveryMarker;private Action recover;private Func<bool> canRecover;private Func<string> recoveryMessage;private long shownHandRevision=-1;
        public void ConfigureRecovery(Action action,Func<bool> canUse,Func<string> message)
        {
            recover=action;canRecover=canUse;recoveryMessage=message;var captured=context;var lease=presentation;
            recoveryPoint.onClick=new Button.ButtonClickedEvent();recoveryPoint.onClick.AddListener(()=>{if(this!=null&&captured!=null&&ReferenceEquals(context,captured)&&captured.IsCurrent&&lease!=null&&lease.IsCurrent&&!covered&&!captured.DialogBlocksInput&&canRecover?.Invoke()==true)recover?.Invoke();});
        }
        private void ClearRecovery(){recover=null;canRecover=null;recoveryMessage=null;if(recoveryPoint!=null)recoveryPoint.gameObject.SetActive(false);if(recoveryMarker!=null)recoveryMarker.gameObject.SetActive(false);}
        private sealed class SupplySlot{public Button Button;public int Index;public long X;public bool? Expanded;public string RenderedMessage;public Action Claim;public Func<bool> CanUse;public Func<string> Message;}
        private readonly SupplySlot[] supplySlots=new SupplySlot[5];
        // 遠方は名称/概要の2行だけ。操作範囲や入力可否は既存Core/呼出側に従う。
        private static string CompactSupplyMessage(string value,Text label)
        {
            var settings=label.GetGenerationSettings(Vector2.zero);settings.fontSize=18;settings.resizeTextForBestFit=false;settings.horizontalOverflow=HorizontalWrapMode.Overflow;
            float width=Mathf.Max(0,label.rectTransform.rect.width-2);
            float Measure(string text)=>label.cachedTextGeneratorForLayout.GetPreferredWidth(text,settings)/label.pixelsPerUnit;
            string Fit(string line){line=line.TrimEnd('\r');if(Measure(line)<=width)return line;int n=line.Length;while(n>0){n--;if(n>0&&char.IsHighSurrogate(line[n-1])&&char.IsLowSurrogate(line[n]))n--;string candidate=line.Substring(0,n)+"...";if(Measure(candidate)<=width)return candidate;}return "...";}
            int first=value.IndexOf('\n');if(first<0)return Fit(value);int second=value.IndexOf('\n',first+1);return Fit(value.Substring(0,first))+"\n"+Fit(second<0?value.Substring(first+1):value.Substring(first+1,second-first-1));
        }

        public void ConfigureShop(Action action,Func<bool> canUse,Func<string> message)=>ConfigureSupplySlot(4,action,canUse,message);
        public void ConfigureSupply(Action action,Func<bool> canUse,Func<string> message)=>ConfigureSupplySlot(0,action,canUse,message);
        public void ConfigurePoisonSupply(Action action,Func<bool> canUse,Func<string> message)=>ConfigureSupplySlot(1,action,canUse,message);
        public void ConfigureCardSupply(Action action,Func<bool> canUse,Func<string> message)=>ConfigureSupplySlot(3,action,canUse,message);
        public void ConfigureTrialPoison(Action action,Func<bool> canUse,Func<string> message)=>ConfigureSupplySlot(2,action,canUse,message);
        private void ConfigureSupplySlot(int index,Action action,Func<bool> canUse,Func<string> message)
        {
            var slot=supplySlots[index];slot.Claim=action;slot.CanUse=canUse;slot.Message=message;var captured=context;var lease=presentation;
            slot.Button.onClick=new Button.ButtonClickedEvent();slot.Button.onClick.AddListener(()=>{if(this!=null&&slot.Button!=null&&slot.Button.isActiveAndEnabled&&slot.Button.IsInteractable()&&captured!=null&&ReferenceEquals(context,captured)&&captured.IsCurrent&&lease!=null&&lease.IsCurrent&&CanPlay&&slot.CanUse?.Invoke()==true)slot.Claim?.Invoke();});
        }
        private void ClearSupply(){foreach(var slot in supplySlots)if(slot!=null){slot.Claim=null;slot.CanUse=null;slot.Message=null;slot.Expanded=null;slot.RenderedMessage=null;if(slot.Button!=null){slot.Button.onClick=new Button.ButtonClickedEvent();slot.Button.gameObject.SetActive(false);}}}
        private Text outsideHp,outsidePoise;private Image outsidePoiseFill;
        private Olca.Presentation.Battle.CombatStatusIconStrip outsideStatusIcons;
        // 戦闘と同じ読取/画像/残時間表示を使い、外界Viewは時計や状態を変更しない。
        private void RefreshOutsideStatusIcons()
        {
            var entries=Olca.Presentation.Battle.CombatStatusIcons.ForPlayer(presentation.Player);
            // 毒の視認用の調整色。既存の確定状態だけを読み、姿勢/alpha/時計は変えない。
            bool poisoned=false;foreach(var entry in entries)if(entry.Icon==Olca.Presentation.Battle.CombatIconId.Poison){poisoned=true;break;}
            if(player!=null)player.color=poisoned?new Color(.84f,.64f,1f,1f):Color.white;
            if(outsideStatusIcons==null){
                if(entries.Count==0)return;
                var row=new GameObject("OutsideCombatStatusIcons",typeof(RectTransform));row.transform.SetParent(transform,false);
                var rect=(RectTransform)row.transform;rect.anchorMin=rect.anchorMax=Vector2.one;rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(-470,-350);
                outsideStatusIcons=row.AddComponent<Olca.Presentation.Battle.CombatStatusIconStrip>();outsideStatusIcons.Configure(5);
            }
            outsideStatusIcons.Show(entries);
        }
        private void BindHandSelection(Olca.Presentation.Management.ManagedScreenContext captured,Olca.Core.Logic.Integration.OutsideExplorationSession.PresentationLease capturedLease,Olca.Core.Logic.Integration.OutsideExplorationCards capturedCards)
        {
            for(int slot=0;slot<handButtons.Length;slot++){
                int index=slot;var button=handButtons[slot];button.onClick=new Button.ButtonClickedEvent();button.onClick.AddListener(()=>{
                    if(this==null||button==null||!button.isActiveAndEnabled||!button.IsInteractable()||!ReferenceEquals(context,captured)||!captured.IsCurrent||!capturedLease.IsCurrent||!ReferenceEquals(presentation?.Cards,capturedCards)||capturedCards==null||!CanPlay||capturedLease.IsDeckEditingLocation)return;
                    if(handPressed!=null)handPressed(capturedLease,capturedCards,index,capturedCards.HandRevision);else if(capturedCards.TrySelect(index))Render();
                });
            }
        }
        private static string CardRestrictionText(Olca.Core.Logic.Integration.OutsideCardUseRestriction value)
        {
            switch(value){
                case Olca.Core.Logic.Integration.OutsideCardUseRestriction.EmptyHand:return "カードが ありません";
                case Olca.Core.Logic.Integration.OutsideCardUseRestriction.UnsupportedCard:return "選択カード: 探索では未対応";
                case Olca.Core.Logic.Integration.OutsideCardUseRestriction.UnsupportedLocation:return "選択カード: ここでは使用できません";
                case Olca.Core.Logic.Integration.OutsideCardUseRestriction.RequiresGrounded:return "選択カード: 着地して使えます";
                case Olca.Core.Logic.Integration.OutsideCardUseRestriction.UnsupportedTrajectory:return "ボム: この地形は未対応（仮）";
                case Olca.Core.Logic.Integration.OutsideCardUseRestriction.InsufficientGauge:return "選択カード: ゲージが不足しています";
                default:return null;
            }
        }
        public void Render()
        {
            Olca.Unity.BattleVisualClock.SetPaused(this,IsOpen&&presentation?.IsHitStopped==true);
            if(!IsOpen||player==null)return;
            // Annexの遠景だけを差し替え、移動先では共有の元背景へ戻す。
            var sceneBackground=presentation.Core.TrialMapId==Olca.Core.Logic.Integration.OutsideTrialRoute.AnnexMapId&&annexCaveBackground!=null?annexCaveBackground:originalOutsideBackground;
            if(outsideBackground.sprite!=sceneBackground){outsideBackground.sprite=sceneBackground;outsideBackground.color=sceneBackground==annexCaveBackground?new Color(.72f,.72f,.78f,1):Color.white;backgroundCover.aspectRatio=sceneBackground.rect.width/sceneBackground.rect.height;}
            bool annex=presentation.Core.TrialMapId==Olca.Core.Logic.Integration.OutsideTrialRoute.AnnexMapId;
            if(!annex)forestPreview=ruinsPreview=false;
            if(presentation.IsForest460){forestPreview=true;ruinsPreview=false;}
            forestSwitch.gameObject.SetActive(annex);forestSwitch.interactable=CanPlay;
            forestSwitch.GetComponentInChildren<Text>().text=forestPreview?"ドウクツヘ（カリ）":"モリ ミホン（カリ）";
            foreach(var layer in forestLayers)layer.gameObject.SetActive(annex&&forestPreview);
            ruinsSwitch.gameObject.SetActive(annex);ruinsSwitch.interactable=CanPlay;ruinsSwitch.GetComponentInChildren<Text>().text=ruinsPreview?"ドウクツヘ（カリ）":"イセキ ミホン（カリ）";
            foreach(var layer in ruinsLayers)layer.gameObject.SetActive(annex&&ruinsPreview);

            RenderBranchEntry441();
            RefreshItemHud();RenderMiniMap();
            RefreshOutsideStatusIcons();
            // Custom詳細と同じ残強靭度の読取。のけぞり/回復の計算は既存Playerが所有する。
            var poiseActor=presentation.Player;int remainingPoise=poiseActor==null||poiseActor.IsStaggered?0:System.Math.Max(0,poiseActor.Poise-poiseActor.AccumulatedDamage);
            outsidePoise.text=poiseActor==null?"キョウジン —":$"キョウジン {remainingPoise} / {poiseActor.Poise}";outsidePoiseFill.fillAmount=poiseActor==null||poiseActor.Poise<=0?0:Mathf.Clamp01(remainingPoise/(float)poiseActor.Poise);outsidePoiseFill.rectTransform.sizeDelta=new Vector2(430*outsidePoiseFill.fillAmount,6);
            if(outsideHp!=null){var actor=presentation.Player;outsideHp.text=actor==null?"HP —":$"HP  {actor.CurrentHp} / {actor.MaxHp}";}
            var core=presentation.Core;double unit=Olca.Core.Logic.Integration.OutsideMovementDefinition.UnitsPerWorldUnit;
            float worldX=(float)(core.Position/unit),width=(float)(core.Definition.Width/unit);
            float viewport=worldProjection?.ViewportWidth??((RectTransform)transform).rect.width/pixelsPerWorldUnit;
            float camera=presentation.Camera.ResolveHorizontalCenter(core.Position,core.Definition.Width,viewport);
            float verticalOffset=ResolveVerticalViewOffset(core);worldCenter504=camera;worldVertical504=verticalOffset;RefreshWorld504();
            var cards=presentation.Cards;bool editingLocation=presentation.IsDeckEditingLocation;cardUseText.gameObject.SetActive(!editingLocation);string restriction=CardRestrictionText(presentation.SelectedCardRestriction);string feedback=presentation.CardUseMessageFrame>=0&&core.Frame>=presentation.CardUseMessageFrame&&core.Frame-presentation.CardUseMessageFrame<90?presentation.CardUseMessage:null;cardUseText.text=((cardUseGuide?.Invoke()??"")+(presentation.TrialBarrierHp>0?" / バリア "+presentation.TrialBarrierHp+"（カリ）":"")+(restriction!=null?"\n"+restriction:feedback==null?"":"\n"+feedback));movementGuideText.text=movementGuide?.Invoke()??"";selectionGuideText.text=editingLocation?"戻る→探索デッキ":cards==null?"":selectionGuide?.Invoke()??"";
            if(!ReferenceEquals(renderedCards,cards)||renderedDeckLocation!=editingLocation||shownHandRevision!=(cards?.HandRevision??-1)||handHeading.text==""){
                if(!ReferenceEquals(renderedCards,cards))BindHandSelection(context,presentation,cards);renderedDeckLocation=editingLocation;renderedCards=cards;shownHandRevision=cards?.HandRevision??-1;handHeading.text=editingLocation?"編成地点（仮）":cards==null?"手札  /  デッキ未登録":"手札 "+cards.Hand.Count+"  /  山札 "+cards.RemainingCount;
                for(int slot=0;slot<3;slot++){
                    var card=cards!=null&&slot<cards.Hand.Count?cards.Hand[slot]:null;handNames[slot].text=card==null?"—":(card.Name);handCosts[slot].text=card==null?"":"コスト "+card.GetFinalCost();handIcons[slot].sprite=card==null?null:cardIcon?.Invoke(card);handIcons[slot].enabled=handIcons[slot].sprite!=null;
                }
            }
            for(int slot=0;slot<handButtons.Length;slot++){
                handNames[slot].gameObject.SetActive(!editingLocation);handCosts[slot].gameObject.SetActive(!editingLocation);handIcons[slot].gameObject.SetActive(!editingLocation);handButtons[slot].gameObject.SetActive(cards!=null&&!editingLocation);handButtons[slot].interactable=cards!=null&&slot<cards.Hand.Count&&!editingLocation&&CanPlay;
                handSelectionMarks[slot].gameObject.SetActive(cards!=null&&!editingLocation&&slot<cards.Hand.Count&&cards.SelectedIndex==slot);
            }
            var gauge=core.CardGauge;
            if(lastGaugeUnits!=gauge.CurrentUnits||lastGaugeMaximum!=gauge.MaximumUnits){lastGaugeUnits=gauge.CurrentUnits;lastGaugeMaximum=gauge.MaximumUnits;gaugeLabel.text=FormatCardGauge(gauge);gaugeFill.sizeDelta=new Vector2(396*(gauge.CurrentUnits/(float)gauge.MaximumUnits),6);}

            float Origin(float x)=>(x-camera+viewport*.5f)*pixelsPerWorldUnit;
            bool homeTrial=trialRoute?.Invoke()==true&&core.TrialMapId==null;bool reloadMap=homeTrial||core.Definition.Id=="validation-landing-32"&&core.TrialMapId==Olca.Core.Logic.Integration.OutsideTrialRoute.AnnexMapId;bool reloadNearby=Olca.Core.Logic.Integration.OutsideTrialRoute.IsReloadZone(core);reloadPoint.gameObject.SetActive(reloadMap);reloadPoint.anchoredPosition=new Vector2(Origin((float)(Olca.Core.Logic.Integration.OutsideTrialRoute.ReloadPosition(core)/unit)),520-verticalOffset*pixelsPerWorldUnit);reloadPoint.sizeDelta=reloadPointLabel.rectTransform.sizeDelta=reloadNearby?new Vector2(350,100):new Vector2(210,48);reloadPointLabel.font=Resources.Load<Font>("OlcaUI/LINESeedJP-Bold")??reloadPointLabel.font;reloadPointLabel.text=reloadNearby?"リロード（カリ）\n通るとデッキ・ゲージ回復\n戻る→デッキ":"リロード（カリ）";PlaceReloadBelowVitals();
            trialDoor.gameObject.SetActive(entered!=null&&trialRoute?.Invoke()==true);trialDoor.rectTransform.anchoredPosition=new Vector2(Origin((float)(Olca.Core.Logic.Integration.OutsideTrialRoute.EntranceX/unit)),-verticalOffset*pixelsPerWorldUnit);trialRouteHint.gameObject.SetActive(homeTrial);trialRouteHint.text=core.TraversalProfile?.WallActionsUnlocked==true?"試用地形 / 右18: ソード ヒョウテキ（カリ） / 入口・壁":"試用地形 / 右: ダンジョン入口 / 壁は未解放";
            if(entrance!=null){entrance.GetComponent<RectTransform>().anchoredPosition=new Vector2(Origin((float)(Olca.Core.Logic.Integration.OutsideTrialRoute.EntranceX/unit)),340-verticalOffset*pixelsPerWorldUnit);RenderEntranceHint(entered!=null&&trialRoute?.Invoke()==true,CanPlay&&Olca.Core.Logic.Integration.OutsideTrialRoute.CanInspect(core)&&(canEnter?.Invoke()??false),core.IsGrounded,interactionHint?.Invoke());}

            if(kamuiShortcut!=null)kamuiShortcut.interactable=CanPlay;RenderKamuiShortcut();
            foreach(var slot in supplySlots)if(slot?.Button!=null){
                bool shop=slot.Index==4;bool nearShop=shop&&Olca.Core.Logic.Integration.OutsideTrialRoute.CanVisitShop(core);bool naming=presentation.MapNameOpacity>0;slot.Button.gameObject.SetActive(slot.Claim!=null&&trialRoute?.Invoke()==true&&(!shop||!naming||nearShop));var rect=slot.Button.GetComponent<RectTransform>();rect.anchoredPosition=new Vector2(Origin((float)(slot.X/unit)),(shop?(naming?625:430):slot.Index==3?510:340)-verticalOffset*pixelsPerWorldUnit);slot.Button.interactable=slot.CanUse?.Invoke()==true;
                // 遠方・使用済みでも案内を読めるようにする。操作可能時の既存配色は維持する。
                slot.Button.GetComponentInChildren<Text>().color=slot.Button.interactable?Olca.Presentation.Dungeon.UiLook.Ink:Color.white;
                bool expanded=slot.Index==0?Olca.Core.Logic.Integration.OutsideTrialRoute.CanClaimSupply(core):slot.Index==1?Olca.Core.Logic.Integration.OutsideTrialRoute.CanClaimPoisonSupply(core):slot.Index==2?Olca.Core.Logic.Integration.OutsideTrialRoute.CanTryPoison(core):slot.Index==3?Olca.Core.Logic.Integration.OutsideTrialRoute.CanClaimCardSupply(core):Olca.Core.Logic.Integration.OutsideTrialRoute.CanVisitShop(core);
                var message=(slot.Message?.Invoke()??"ホキュウバコ（カリ）");
                if(slot.Expanded!=expanded||slot.RenderedMessage!=message){var label=slot.Button.GetComponentInChildren<Text>();rect.sizeDelta=shop?(expanded?new Vector2(420,72):new Vector2(300,60)):(expanded?new Vector2(420,140):new Vector2(320,82));label.resizeTextForBestFit=true;label.resizeTextMinSize=expanded?18:16;label.resizeTextMaxSize=expanded?24:18;label.text=expanded?message:CompactSupplyMessage(message,label);slot.Expanded=expanded;slot.RenderedMessage=message;}
            }

            if(recoveryPoint!=null){recoveryPoint.gameObject.SetActive(recover!=null&&trialRoute?.Invoke()==true);recoveryPoint.GetComponent<RectTransform>().anchoredPosition=new Vector2(Origin((float)(Olca.Core.Logic.Integration.OutsideTrialRoute.RecoveryX/unit)),340-verticalOffset*pixelsPerWorldUnit);recoveryPoint.interactable=canRecover?.Invoke()==true;var label=recoveryPoint.GetComponentInChildren<Text>();label.text=(recoveryMessage?.Invoke()??"ケンショウ カイフク（カリ）");label.resizeTextForBestFit=true;label.resizeTextMinSize=18;label.resizeTextMaxSize=24;}
            PaintSupportFeedback();var supportSprite=TrialSupportSprite();
            Sprite sprite=StaggerSprite()??TrialShotSprite()??TrialSwordSprite()??TrialBombSprite()??TrialKickSprite()??supportSprite??TraversalSprite(core);
            if(sprite==null){sprite=idleSprite;
            if(!core.IsGrounded)sprite=System.Math.Abs(core.VerticalVelocity)<=Olca.Core.Logic.Integration.OutsideExplorationCore.ValidationGravity?apexSprite:core.VerticalVelocity>0?riseSprite:fallSprite;
            else{var clip=core.IsMoving?moveClip:idleClip;if(clip!=null&&motionSample!=null){long frame=core.IsMoving?core.MovementFrame:core.IdleFrame;clip.SampleAnimation(motionSample.gameObject,(float)((frame/60d)%clip.length));sprite=motionSample.sprite;}}
            }
            if(sprite==null)sprite=idleSprite;
            sprite=ResolveBodyCostume(sprite);
            player.sprite=sprite;player.rectTransform.pivot=sprite.pivot/sprite.rect.size;player.rectTransform.sizeDelta=new Vector2(sprite.bounds.size.x,sprite.bounds.size.y)*pixelsPerWorldUnit;
            bool supportPose=trialSupportBody?.Contains(sprite)==true,shotPose=trialShotBody?.Contains(sprite)==true,bombPose=trialBombMotion?.Contains(sprite)==true,swordPose=trialSwordMotion?.Contains(sprite)==true||trialSpearBody?.Contains(sprite)==true;
            player.rectTransform.anchoredPosition=new Vector2(Origin(worldX),(float)(core.Height/unit-verticalOffset)*pixelsPerWorldUnit);player.rectTransform.localScale=new Vector3((supportPose||shotPose||swordPose||bombPose||trialGroundCombo?.Contains(sprite)==true||trialChargeMotion?.Contains(sprite)==true?1:-1)*(supportPose||shotPose||swordPose?core.Facing:bombPose?(presentation.IsSwingingSword?core.Facing:presentation.BombThrowFacing):presentation.NormalKickFacing??core.Facing),1,1);PlaceEntranceTitle(core.IsGrounded);PlaceRecoveryPanel(core.IsGrounded);PlaceSupplyPanels(core.IsGrounded);
            RenderOutsideDefensiveField(presentation.Player?.HasBarrier==true,presentation.Player?.HasAura==true);RenderOutsideKamui();RenderMapDoor(Origin((float)(Olca.Core.Logic.Integration.OutsideTrialRoute.DoorPosition(core)/unit)),verticalOffset);RenderTraversal(core,camera,viewport,verticalOffset);RenderTrialSword(camera,viewport,verticalOffset);RenderKickEffects(camera,viewport,verticalOffset);RenderTargetBursts(camera,viewport,verticalOffset);RenderMapName();
            float viewportPixels=((RectTransform)transform).rect.width;
            void Boundary(Text label,float x,bool left)
            {
                float half=label.rectTransform.rect.width*.5f;bool visible=viewportPixels>=half*2&&x>=0&&x<=viewportPixels;
                label.gameObject.SetActive(visible);
                if(visible)label.rectTransform.anchoredPosition=new Vector2(Mathf.Clamp(x+(left?half:-half),half,viewportPixels-half),-35-verticalOffset*pixelsPerWorldUnit);
            }
            for(int i=0;i<landingViews.Count;i++){var surface=core.Definition.LandingSurfaces[i];var view=landingViews[i];float x=Origin((float)(surface.Left/unit)),y=(float)(surface.Top/unit-verticalOffset)*pixelsPerWorldUnit;view.image.rectTransform.anchoredPosition=new Vector2(x,y);view.image.rectTransform.sizeDelta=new Vector2((float)((surface.Right-surface.Left)/unit)*pixelsPerWorldUnit,18);view.label.rectTransform.anchoredPosition=new Vector2(x+150,y-42);bool ruins=ruinsPreview&&annex;view.image.color=ruins?new Color(.32f,.42f,.47f,1):new Color(.8f,.95f,1,.9f);view.image.transform.Find("RuinsPlatformEdges").gameObject.SetActive(ruins);view.label.text=ruins?"ノレル アシバ（カリ）":"ケンショウ アシバ";}
            Boundary(leftEnd,Origin(0),true);Boundary(rightEnd,Origin(width),false);
            RenderCombatFeedback(camera,verticalOffset);
            // border0の共有素材。画像の実UIタイル周期でwrapし、投影108とCanvas参照100を混同しない。
            float tile=terrain.sprite.rect.width/(terrain.pixelsPerUnit*terrain.pixelsPerUnitMultiplier);
            float shift=tile>0?Mathf.Repeat((camera-viewport*.5f)*pixelsPerWorldUnit,tile):0;
            terrain.rectTransform.offsetMin=new Vector2(-shift,-verticalOffset*pixelsPerWorldUnit);terrain.rectTransform.offsetMax=new Vector2(tile-shift,-verticalOffset*pixelsPerWorldUnit);
            terrain.enabled=WorldViewHeight504*.21f>verticalOffset*pixelsPerWorldUnit;
            RenderPair445();ProjectWorldHud504();RefreshWorld504();
        }
        private void ClearFocus(){var selected=UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;if(this!=null&&selected!=null&&selected.transform.IsChildOf(transform))UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);}
        private void ClearHandActions(){foreach(var button in handButtons)if(button!=null)button.onClick=new Button.ButtonClickedEvent();}
        private void ClearHandIcons(){foreach(var image in handIcons)if(image!=null){image.sprite=null;image.enabled=false;}}
        public void Hide(){SetParentHud504(false);worldProjection?.Hide();ClearPair445();ClearBranch441();ClearForestPreview();if(player!=null)player.color=Color.white;if(outsideStatusIcons!=null)outsideStatusIcons.Clear();ClearOutsideDefensiveField();ClearOutsideKamui();ClearCombatFeedback();ClearTrialSword();ClearKickEffects();ClearMapDoor();ClearMiniMap();ClearKamuiShortcut();ClearRecovery();ClearSupply();ClearItemProviders();ClearTraversalDisplay();ClearHandActions();ClearFocus();menu?.Dispose();menu=null;presentation?.Dispose();presentation=null;context=null;returned=null;entered=null;canEnter=null;interactionHint=null;trialRoute=null;transientInputBlocked=null;cardIcon=null;selectionGuide=null;movementGuide=null;handPressed=null;cardUseGuide=null;renderedCards=null;ClearHandIcons();if(this!=null)gameObject.SetActive(false);}
        private void LateUpdate(){if(context!=null&&!context.IsCurrent){Hide();return;}menu?.Tick();RefreshWorld504(true);}
        private void ClearForestPreview(){foreach(var view in landingViews)if(view.image!=null){view.image.color=new Color(.8f,.95f,1,.9f);if(view.label!=null)view.label.text="ケンショウ アシバ";var edge=view.image.transform.Find("RuinsPlatformEdges");if(edge!=null)edge.gameObject.SetActive(false);}forestPreview=ruinsPreview=false;foreach(var layer in ruinsLayers)if(layer!=null)layer.gameObject.SetActive(false);if(ruinsSwitch!=null)ruinsSwitch.gameObject.SetActive(false);foreach(var layer in forestLayers)if(layer!=null)layer.gameObject.SetActive(false);if(forestSwitch!=null)forestSwitch.gameObject.SetActive(false);}
        private void OnDisable(){SetParentHud504(false);worldProjection?.Hide();ClearPair445();ClearBranch441();ClearForestPreview();Olca.Unity.BattleVisualClock.SetPaused(this,false);if(player!=null)player.color=Color.white;ClearOutsideDefensiveField();ClearOutsideKamui();ClearCombatFeedback();ClearTrialSword();ClearKickEffects();ClearMapDoor();ClearMiniMap();ClearKamuiShortcut();ClearRecovery();ClearSupply();ClearItemProviders();ClearTraversalDisplay();ClearHandActions();ClearFocus();context?.NotifyHidden();menu?.Dispose();menu=null;presentation?.Dispose();presentation=null;context=null;returned=null;entered=null;canEnter=null;interactionHint=null;trialRoute=null;transientInputBlocked=null;cardIcon=null;selectionGuide=null;movementGuide=null;handPressed=null;cardUseGuide=null;renderedCards=null;ClearHandIcons();}
        private void OnDestroy(){OnDisable();ReleaseTraversalReferences();foreach(var layer in System.Linq.Enumerable.Concat(forestLayers,ruinsLayers))if(layer!=null&&layer.sprite!=null){var sprite=layer.sprite;var texture=sprite.texture;if(UnityEngine.Application.isPlaying){Destroy(sprite);Destroy(texture);}else{DestroyImmediate(sprite);DestroyImmediate(texture);}}worldProjection?.Dispose();worldProjection=null;back=null;pause=null;kamuiShortcut=null;}
        // 自作の暖色の遠景。薄い柱に実足場と同じ縁を付けず、接触面のような強い上端も作らない。
        internal static Sprite CreateRuinsLayer(int layer)
        {
            const int w=384,h=216;var pixels=new Color32[w*h];
            void Rect(int x,int y,int width,int height,Color32 c){for(int yy=Math.Max(0,y);yy<Math.Min(h,y+height);yy++)for(int xx=Math.Max(0,x);xx<Math.Min(w,x+width);xx++)pixels[yy*w+xx]=c;}
            if(layer==0){for(int y=0;y<h;y++)Rect(0,y,w,1,new Color32((byte)(198+y/12),(byte)(184+y/10),(byte)(157+y/7),255));for(int x=0;x<w;x++){int top=70+(int)(12*Math.Sin(x*.017)+7*Math.Cos(x*.033));Rect(x,0,1,top,new Color32(176,159,132,255));}for(int y=0;y<40;y+=6)for(int x=y%12;x<w;x+=18)Rect(x,y,11,1,new Color32(184,166,137,255));}
            else if(layer==1){
                foreach(int x in new[]{25,90,175,270,351}){int top=132+(x*7%34),bottom=69+(x%13);Rect(x-7,bottom,14,top-bottom,new Color32(186,175,151,255));Rect(x-3,bottom,3,top-bottom,new Color32(200,188,164,255));Rect(x-12,top,24,5,new Color32(180,166,142,255));for(int y=bottom+10;y<top;y+=13)Rect(x-7,y,14,1,new Color32(172,158,134,255));}
                for(int x=29;x<90;x+=3){int y=137+(int)(16*Math.Sin((x-29)/61f*Math.PI));Rect(x,y,4,6,new Color32(187,174,148,255));}
                for(int x=274;x<351;x+=3){int y=141+(int)(22*Math.Sin((x-274)/77f*Math.PI));if(x<311||x>324)Rect(x,y,4,5,new Color32(184,169,143,255));}
            }else{
                foreach(int x in new[]{0,376}){Rect(x,32,8,122,new Color32(163,147,119,255));for(int y=35;y<151;y+=16)Rect(x,y,8,1,new Color32(183,164,132,255));}for(int x=0;x<w;x+=29)Rect(x,8+x%7,6,2,new Color32(164,144,111,255));
            }
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,false){name="OriginalRuinsTrialLayer"+layer,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};texture.SetPixels32(pixels);texture.Apply(false,true);var sprite=Sprite.Create(texture,new Rect(0,0,w,h),new Vector2(.5f,.5f),100);sprite.name=texture.name;return sprite;
        }
        // 固定整数の描画なので外部画像・共有Art・乱数状態を使わず再現できる仮の森。
        private static Sprite CreateForestLayer(int layer)
        {
            const int w=384,h=216;var pixels=new Color32[w*h];
            void Rect(int x,int y,int width,int height,Color32 c){for(int yy=Math.Max(0,y);yy<Math.Min(h,y+height);yy++)for(int xx=Math.Max(0,x);xx<Math.Min(w,x+width);xx++)pixels[yy*w+xx]=c;}
            if(layer==0){
                for(int y=0;y<h;y++){byte t=(byte)(y/12);Rect(0,y,w,1,new Color32((byte)(151+t),(byte)(161+t*2),(byte)(163+t*3),255));}
                // 遠い山と林。中央下部は低彩度の霧色で敵・予告・白金の輪を分離。
                for(int x=0;x<w;x++){int top=91+(int)(20*Math.Sin(x*.023)+11*Math.Cos(x*.051));Rect(x,0,1,top,new Color32(121,144,145,255));}
                Rect(0,0,w,68,new Color32(137,146,132,255));
                for(int x=2;x<w;x+=13){int top=70+(x*17%19);Rect(x,60,2,top-60,new Color32(118,137,132,255));for(int y=70;y<top;y+=4)Rect(x-(top-y)/5,y,2+(top-y)*2/5,3,new Color32(126,144,137,255));}
            }else if(layer==1){
                foreach(int x in new[]{13,65,308,365}){int height=146+x%29;Rect(x,0,7,height,new Color32(99,100,90,255));Rect(x+2,0,2,height,new Color32(132,126,106,255));for(int cluster=0;cluster<5;cluster++){int cx=x+(cluster-2)*12,cy=height+18+(cluster*13+x)%24,rx=22+(cluster*7)%12,ry=22+cluster%3*4;for(int yy=-ry;yy<=ry;yy+=2){int half=(int)(rx*Math.Sqrt(Math.Max(0,1-yy*yy/(double)(ry*ry))));Rect(cx-half,cy+yy,half*2,2,new Color32(95,119,105,255));if(yy>2&&half>8)Rect(cx-half+3,cy+yy,half*2-8,2,new Color32(122,145,115,255));}}}
            }else{
                // 控えめな近景も背景レイヤー。足場や敵の手前には描かない。
                foreach(int x in new[]{0,379}){Rect(x,0,5,h,new Color32(68,78,73,255));for(int y=168;y<216;y+=6)Rect(x-18,y,36,4,new Color32(79,105,84,255));}
                for(int x=0;x<w;x+=7){int height=3+x*11%6;Rect(x,0,4,height,new Color32(96,113,91,255));}
            }
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,false){name="OriginalForestTrialLayer"+layer,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};texture.SetPixels32(pixels);texture.Apply(false,true);var result=Sprite.Create(texture,new Rect(0,0,w,h),new Vector2(.5f,.5f),100);result.name=texture.name;return result;
        }
    }
}

namespace Olca.Presentation.Management
{
    /// <summary>起動の表示だけ。保存判断やhost生成は注入された開始要求へ委譲する。</summary>
    public sealed class BootstrapTitleView:MonoBehaviour
    {
        private ManagedScreenContext context;private Action hidden;private Button start,newGame;private Text status;private Olca.Unity.MenuPadScope menu;
        private GameplayPanelFactory factory;private ProgressActionDialog newGameDialog;private bool busy,canContinue,canCreate;private string hint,statusError;private Text inputGuide;private GameObject newGameFocus,startFocus;
        public static GameObject Create(Transform parent,Olca.Unity.ResourceManager resources){
            var root=new GameObject("BootstrapTitle",typeof(RectTransform),typeof(Image));root.SetActive(false);root.transform.SetParent(parent,false);var rect=(RectTransform)root.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;root.GetComponent<Image>().color=new Color(.015f,.04f,.06f,1);
            try{var view=root.AddComponent<BootstrapTitleView>();var source=resources.GetShared<GameObject>("OlcaSystem/WorldPresentation");Sprite background=null;foreach(var sr in source.GetComponentsInChildren<SpriteRenderer>(true))if(sr.name=="DungeonBackground")background=sr.sprite;if(background==null)throw new InvalidOperationException("タイトルの共有背景がありません");
                var bg=new GameObject("TitleOriginalBackground",typeof(RectTransform),typeof(Image),typeof(AspectRatioFitter));bg.transform.SetParent(root.transform,false);var image=bg.GetComponent<Image>();image.sprite=background;image.raycastTarget=false;var br=image.rectTransform;br.anchorMin=Vector2.zero;br.anchorMax=Vector2.one;br.offsetMin=br.offsetMax=Vector2.zero;var fit=bg.GetComponent<AspectRatioFitter>();fit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;fit.aspectRatio=background.rect.width/background.rect.height;
                var factory=view.factory=new GameplayPanelFactory(root.transform,resources.GetShared<Font>("OlcaUI/MenuText"),null);var title=factory.Label("TitleHeading",root.transform,new Vector2(.5f,.5f),new Vector2(0,200),new Vector2(1000,130));title.text="OLCA";title.fontSize=80;title.color=Color.white;
                view.newGame=factory.Button("TitleNewGame","はじめから",root.transform,new Vector2(.5f,.5f),new Vector2(0,30));view.start=factory.Button("TitleStart","つづきから",root.transform,new Vector2(.5f,.5f),new Vector2(0,-90));
                foreach(var button in new[]{view.newGame,view.start})button.GetComponent<RectTransform>().sizeDelta=new Vector2(460,90);
                view.status=factory.Label("TitleStatus",root.transform,new Vector2(.5f,.5f),new Vector2(0,-240),new Vector2(1100,150));view.status.font=Resources.Load<Font>("OlcaUI/LINESeedJP-Bold")??view.status.font;view.status.lineSpacing=1f;view.status.color=Color.white;view.status.fontSize=24;view.newGameFocus=AddFocusFrame(view.newGame);view.startFocus=AddFocusFrame(view.start);
                view.inputGuide=factory.Label("TitleInputGuide",root.transform,new Vector2(.5f,.5f),new Vector2(0,-365),new Vector2(1400,100));view.inputGuide.font=Resources.Load<Font>("OlcaUI/LINESeedJP-Bold")??view.inputGuide.font;view.inputGuide.lineSpacing=1f;view.inputGuide.color=Color.white;view.inputGuide.fontSize=24;return root;
            }catch{if(Application.isPlaying)Destroy(root);else DestroyImmediate(root);throw;}
        }
        // 既存のView寿命検証向け互換入口。通常起動は保存判定を渡す。
        public void Show(ManagedScreenContext value,Action begin,Action hidden=null)=>Show(value,begin,null,true,false,null,hidden);
        public void Show(ManagedScreenContext value,Action resume,Action create,bool continueAvailable,bool createAvailable,string message,Action hidden=null)
        {
            Hide();context=value;this.hidden=hidden;canContinue=continueAvailable;canCreate=createAvailable;hint=message??(continueAvailable?"保存した進行から再開します":"続きのセーブがありません");
            void Bind(Button button,Action action){button.onClick=new Button.ButtonClickedEvent();button.onClick.AddListener(()=>{if(this!=null&&context==value&&value.IsCurrent&&!value.DialogBlocksInput&&button.IsInteractable())action?.Invoke();});}
            Bind(start,resume);Bind(newGame,create);SetBusy(false,null);gameObject.SetActive(true);transform.SetAsLastSibling();menu=new Olca.Unity.MenuPadScope(()=>context?.IsCurrent==true&&!context.DialogBlocksInput&&!busy);var focus=canContinue?start:newGame;menu.Bind(transform,focus.name,null);UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(focus.IsInteractable()?focus.gameObject:null);
        }
        public void SetContinueAvailable(){canContinue=true;hint="保存した進行から再開します";SetBusy(busy,null);}
        public void OpenNewGame(IProgressActionOperations operations,DialogManager manager,Action saved)
        {
            if(context?.IsCurrent!=true||busy||context.DialogBlocksInput||!canCreate)return;var owner=context;
            if(newGameDialog==null){var panel=factory.Panel("TitleNewGameConfirmation",true);panel.GetComponent<Image>().color=new Color(.025f,.07f,.10f,1f);newGameDialog=panel.AddComponent<ProgressActionDialog>();newGameDialog.Initialize(factory);newGameDialog.ConfigureTitlePresentation(factory);}
            // 再表示時にも同じserviceの未保存計画を使う。保存/初期化そのものはDialogへ複製しない。
            newGameDialog.Completed-=completed;completed=result=>{if(this==null||context!=owner||!owner.IsCurrent)return;if(result.Outcome==ProgressActionOutcome.NewGameStarted){SetContinueAvailable();saved?.Invoke();}};newGameDialog.Completed+=completed;
            newGameDialog.OpenNewGame(operations,manager,owner,()=>this!=null&&context==owner&&owner.IsCurrent);
        }
        private Action<ProgressActionResult> completed;
        // タイトルだけの表示。開始/保存の判断や入力処理は既存の経路を使う。
        internal static GameObject AddFocusFrame(Button button)
        {
            var frame=new GameObject("TitleSelectionFrame",typeof(RectTransform));frame.transform.SetParent(button.transform,false);var rect=(RectTransform)frame.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(-5,-5);rect.offsetMax=new Vector2(5,5);
            void Edge(string name,Vector2 min,Vector2 max,Vector2 size){var edge=new GameObject(name,typeof(RectTransform),typeof(Image));edge.transform.SetParent(frame.transform,false);var image=edge.GetComponent<Image>();image.color=new Color(.3f,.95f,1f);image.raycastTarget=false;var area=(RectTransform)edge.transform;area.anchorMin=min;area.anchorMax=max;area.anchoredPosition=Vector2.zero;area.sizeDelta=size;}
            Edge("Top",new Vector2(0,1),Vector2.one,new Vector2(0,4));Edge("Bottom",Vector2.zero,new Vector2(1,0),new Vector2(0,4));Edge("Left",Vector2.zero,new Vector2(0,1),new Vector2(4,0));Edge("Right",new Vector2(1,0),Vector2.one,new Vector2(4,0));frame.SetActive(false);return frame;
        }
        public static string InputGuideText(Olca.Core.Domain.InputBindingProfile profile,bool gamepad,bool confirmation=false,bool canCancel=true)
        {
            string Label(string action)=>Olca.Unity.UnityInputProvider.GamepadBindingLabel(profile!=null&&profile.Bindings.TryGetValue(("gamepad","menu",action),out var value)?value:null);
            string direction=gamepad?"方向":confirmation?"← / →":"↑ / ↓";
            string decide=gamepad?Label("Decide"):"Enter",cancel=gamepad?Label("Cancel"):"Esc";
            return direction+" : 選択    "+decide+" : 決定"+(canCancel?"\n"+cancel+(confirmation?" : 取消":" : 確認画面で戻る"):"\n保存の再試行が必要です");
        }
        public void RefreshPresentation()
        {
            if(status==null)return;var selected=UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;string focus=selected!=null?selected.name:menu?.FocusName;
            bool visible=context?.IsCurrent==true&&!context.DialogBlocksInput&&!busy;
            newGameFocus.SetActive(visible&&focus==newGame.name&&newGame.IsInteractable());startFocus.SetActive(visible&&focus==start.name&&start.IsInteractable());
            status.text=busy?"読み込み中":statusError!=null?statusError:!canCreate?hint:focus==newGame.name?"新しい進行を開始します。\n確認画面で取り消せます。"+(!canContinue?"\n続きのセーブがありません":""):hint;
            inputGuide.gameObject.SetActive(visible);if(visible)inputGuide.text=InputGuideText(Olca.Unity.UnityInputProvider.ActiveGamepadProfile,Olca.Unity.InputGuideActivity.Current==Olca.Unity.InputGuideDevice.Gamepad);
        }
        public void SetBusy(bool value,string error){busy=value;statusError=error;start.interactable=!busy&&canContinue;newGame.interactable=!busy&&canCreate;RefreshPresentation();}
        public void Hide(){newGameDialog?.Abort();var ended=hidden;hidden=null;ended?.Invoke();menu?.Dispose();menu=null;context=null;if(start!=null)start.onClick=new Button.ButtonClickedEvent();if(newGame!=null)newGame.onClick=new Button.ButtonClickedEvent();if(this!=null)gameObject.SetActive(false);}
        private void LateUpdate(){newGameDialog?.RefreshLifetime();menu?.Tick();RefreshPresentation();}private void OnDisable(){newGameDialog?.Abort();var ended=hidden;hidden=null;ended?.Invoke();menu?.Dispose();menu=null;context?.NotifyHidden();context=null;}private void OnDestroy(){OnDisable();completed=null;}
    }
}

namespace Olca.Presentation.Exploration
{
    /// <summary>外界の形状をカメラが描くメッシュへ渡す。UIの倍率・時計・論理状態は所有しない。</summary>
    public sealed class OutsideWorldProjection504 : IDisposable
    {
        public const float GeometryUnitsPerWorldUnit=108f;
        private readonly Camera camera;
        private readonly Material material;
        private readonly RectTransform layout;
        private readonly Func<IDisposable> suspendDungeon;
        private sealed class Drawing
        {
            public MeshRenderer Renderer;public Mesh Mesh;public bool Dirty=true;
            public void MarkDirty(){Dirty=true;}
        }
        private readonly Dictionary<Graphic,Drawing> drawings=new Dictionary<Graphic,Drawing>();
        private readonly MaterialPropertyBlock properties=new MaterialPropertyBlock();private readonly List<Graphic> stale=new List<Graphic>();
        private IDisposable dungeonLease;
        private bool showing,childVisible,disposed;
        private float center,vertical,orthographicSize;
        // 108は既存形状の著作座標。画面倍率はこの値ではなく実カメラの投影だけで決まる。
        public RectTransform Layout=>layout;
        public Camera Camera=>camera;
        public Material Material=>material;
        public float ViewportWidth=>2f*orthographicSize*Mathf.Max(.01f,camera.aspect);
        public float ViewportHeight=>2f*orthographicSize;
        public bool IsVisible=>showing&&!childVisible&&!disposed;
        public OutsideWorldProjection504(Camera camera,Material material,float orthographicSize,Func<IDisposable> suspendDungeon=null)
        {
            this.camera=camera!=null?camera:throw new ArgumentNullException(nameof(camera));
            if(!camera.orthographic||orthographicSize<=0)throw new ArgumentException("外界には既存の正投影カメラと既存の外界投影寸法が必要です");
            if(material==null)throw new ArgumentNullException(nameof(material));
            var shader=Shader.Find("Sprites/Default");if(shader==null)throw new InvalidOperationException("外界の既存world非照明shaderがありません");
            this.material=new Material(material){name="OutsideWorldUnlit",shader=shader};
            this.orthographicSize=orthographicSize;this.suspendDungeon=suspendDungeon;
            var go=new GameObject("OutsideWorldGeometry",typeof(RectTransform));layout=(RectTransform)go.transform;
            layout.pivot=Vector2.zero;layout.localScale=Vector3.one/GeometryUnitsPerWorldUnit;go.SetActive(false);
        }
        public void CreateBackdrop(Color color){var go=new GameObject("OutsideWorldBackgroundColor",typeof(RectTransform),typeof(Image));go.transform.SetParent(layout,false);var image=go.GetComponent<Image>();image.color=color;image.raycastTarget=false;image.rectTransform.anchorMin=Vector2.zero;image.rectTransform.anchorMax=Vector2.one;image.rectTransform.offsetMin=image.rectTransform.offsetMax=Vector2.zero;Adopt(go.transform);}
        public void Show(){if(disposed)throw new ObjectDisposedException(nameof(OutsideWorldProjection504));if(showing)return;dungeonLease=suspendDungeon?.Invoke();showing=true;childVisible=false;layout.gameObject.SetActive(true);}
        public void Hide()
        {
            if(!showing)return;showing=false;childVisible=false;
            // 終了時に表示rootが先に破棄されても、貸出は切り離して一度だけ返す。
            var lease=dungeonLease;dungeonLease=null;
            try{if(layout!=null)layout.gameObject.SetActive(false);}
            finally{lease?.Dispose();}
        }
        public void SetChildVisible(bool value){if(childVisible==value)return;childVisible=value;layout.gameObject.SetActive(IsVisible);if(IsVisible)Sync(center,vertical);}
        public void Adopt(Transform shape)
        {
            if(shape==null||shape==layout)return;
            // worldPositionStays=falseで既存のanchor/pivot/形状寸法をそのまま使う。
            if(!shape.IsChildOf(layout))shape.SetParent(layout,false);
            foreach(var graphic in shape.GetComponentsInChildren<Graphic>(true)){
                if(drawings.ContainsKey(graphic))continue;
                if(graphic.canvas!=null)throw new InvalidOperationException("ワールド形状をCanvasに残すことはできません");
                var go=new GameObject(graphic.name+"WorldMesh",typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(graphic.transform,false);
                var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;renderer.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
                renderer.sortingLayerID=0;var drawing=new Drawing{Renderer=renderer,Mesh=new Mesh{name=graphic.name+"WorldGeometry"}};drawing.Mesh.MarkDynamic();go.GetComponent<MeshFilter>().sharedMesh=drawing.Mesh;drawings.Add(graphic,drawing);graphic.RegisterDirtyVerticesCallback(drawing.MarkDirty);
                if(graphic.GetComponentInParent<RectMask2D>(true)!=null&&graphic.GetComponent<OutsideWorldRectClip504>()==null)graphic.gameObject.AddComponent<OutsideWorldRectClip504>();
            }
        }
        private static int Order(Transform shape,Transform layout)
        {
            var root=shape;while(root.parent!=null&&root.parent!=layout)root=root.parent;
            string name=root.name;int group=name.Contains("Background")||name.Contains("Backdrop")||name.StartsWith("WaterwayFar",StringComparison.Ordinal)||name.Contains("ForestLayer")||name.Contains("RuinsLayer")?-30000:
                name.Contains("Ground")||name.Contains("Floor")?-24000:
                name.Contains("Wall")&&!name.Contains("Contact")||name=="OutsideTrialDungeonMarker"||name=="OutsideRecoveryMarker"||name=="OutsideMapDoorMarker"||name.Contains("LandingSurface")||name.Contains("Platform")||name.Contains("Masonry")?-23000:
                name.Contains("Water")||name.Contains("Gap")?-22000:
                name.Contains("Afterimage")?-1000:
                name.Contains("Warning")||name.Contains("LockedRange")||name.Contains("LandingMarker")?-500:
                name.Contains("Target")||name.Contains("Player")||name.Contains("Guard")?0:1000;
            int depth=0;var at=shape;while(at!=null&&at!=layout){depth+=at.GetSiblingIndex();at=at.parent;}
            return group+Mathf.Min(800,depth);
        }
        public void SetFrame(float horizontalCenter,float verticalOffset)
        {
            center=horizontalCenter;vertical=verticalOffset;if(!IsVisible)return;
            float width=ViewportWidth,height=ViewportHeight;
            camera.orthographicSize=height*.5f;var at=camera.transform.position;at.x=center;at.y=vertical+height*.29f;camera.transform.position=at;
            layout.sizeDelta=new Vector2(width,height)*GeometryUnitsPerWorldUnit;
            layout.position=new Vector3(center-width*.5f,vertical-height*.21f,0);
            // AspectRatioFitterはCanvasでなく実カメラの矩形を参照する。
            foreach(var fit in layout.GetComponentsInChildren<AspectRatioFitter>(true))if(fit.enabled&&fit.gameObject.activeInHierarchy){var r=(RectTransform)fit.transform;float aspect=fit.aspectRatio;var size=layout.rect.size;float h=Mathf.Max(size.y,size.x/aspect);r.anchorMin=r.anchorMax=Vector2.one*.5f;r.sizeDelta=new Vector2(h*aspect,h);r.anchoredPosition=Vector2.zero;}
        }
        public void Sync(float horizontalCenter,float verticalOffset)
        {
            SetFrame(horizontalCenter,verticalOffset);if(!IsVisible)return;stale.Clear();
            foreach(var pair in drawings){
                var graphic=pair.Key;var drawing=pair.Value;var renderer=drawing.Renderer;if(graphic==null||renderer==null){stale.Add(graphic);continue;}
                bool visible=graphic.enabled&&graphic.gameObject.activeInHierarchy;renderer.enabled=visible;if(!visible)continue;
                // CanvasRendererはCanvas外で形状の生成器としてのみ使う。描画はMeshRendererだけ。
                if(graphic.GetComponent<OutsideWorldRectClip504>()!=null)drawing.Dirty=true;
                if(drawing.Dirty){
                    graphic.canvasRenderer.cull=false;graphic.SetVerticesDirty();graphic.Rebuild(CanvasUpdate.PreRender);var source=graphic.canvasRenderer.GetMesh();
                    if(source==null){renderer.enabled=false;continue;}
                    // CanvasRenderer.Clearは取得した内部meshを破棄するため、world側で形状を所有する。
                    using(var vertices=new VertexHelper(source))vertices.FillMesh(drawing.Mesh);drawing.Dirty=false;
                }
                properties.Clear();properties.SetTexture("_MainTex",graphic.mainTexture??Texture2D.whiteTexture);renderer.SetPropertyBlock(properties);renderer.sortingOrder=Order(graphic.transform,layout);
            }
            foreach(var graphic in stale){ReleaseDrawing(graphic,drawings[graphic]);drawings.Remove(graphic);}
        }
        private static void ReleaseDrawing(Graphic graphic,Drawing drawing){if(graphic!=null)graphic.UnregisterDirtyVerticesCallback(drawing.MarkDirty);if(drawing.Mesh!=null){if(UnityEngine.Application.isPlaying)UnityEngine.Object.Destroy(drawing.Mesh);else UnityEngine.Object.DestroyImmediate(drawing.Mesh);}}
        public void Dispose(){if(disposed)return;Hide();disposed=true;foreach(var pair in drawings)ReleaseDrawing(pair.Key,pair.Value);drawings.Clear();if(material!=null){if(UnityEngine.Application.isPlaying)UnityEngine.Object.Destroy(material);else UnityEngine.Object.DestroyImmediate(material);}if(layout!=null){if(UnityEngine.Application.isPlaying)UnityEngine.Object.Destroy(layout.gameObject);else UnityEngine.Object.DestroyImmediate(layout.gameObject);}}
    }
    /// <summary>Canvasの矩形マスクと同じ境界でワールドの三角形を切る。判定には使用しない。</summary>
    public sealed class OutsideWorldRectClip504 : BaseMeshEffect
    {
        private readonly List<UIVertex> source=new List<UIVertex>(),output=new List<UIVertex>(),polygon=new List<UIVertex>(),next=new List<UIVertex>();
        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive())return;source.Clear();mesh.GetUIVertexStream(source);
            foreach(var mask in GetComponentsInParent<RectMask2D>(true)){
                if(!mask.enabled||!mask.gameObject.activeInHierarchy)continue;
                var transformToMask=mask.rectTransform.worldToLocalMatrix*transform.localToWorldMatrix;var rect=mask.rectTransform.rect;output.Clear();
                float Distance(UIVertex v,int edge){var p=transformToMask.MultiplyPoint3x4(v.position);return edge==0?p.x-rect.xMin:edge==1?rect.xMax-p.x:edge==2?p.y-rect.yMin:rect.yMax-p.y;}
                for(int n=0;n+2<source.Count;n+=3){polygon.Clear();polygon.Add(source[n]);polygon.Add(source[n+1]);polygon.Add(source[n+2]);
                    for(int edge=0;edge<4&&polygon.Count>0;edge++){next.Clear();var previous=polygon[polygon.Count-1];float prior=Distance(previous,edge);foreach(var current in polygon){float d=Distance(current,edge);if((prior>=0)!=(d>=0))next.Add(Interpolate(previous,current,Mathf.Clamp01(prior/(prior-d))));if(d>=0)next.Add(current);previous=current;prior=d;}polygon.Clear();polygon.AddRange(next);}
                    for(int k=1;k+1<polygon.Count;k++){output.Add(polygon[0]);output.Add(polygon[k]);output.Add(polygon[k+1]);}
                }
                source.Clear();source.AddRange(output);
            }
            mesh.Clear();mesh.AddUIVertexTriangleStream(source);
        }
        private static UIVertex Interpolate(UIVertex a,UIVertex b,float t){a.position=Vector3.LerpUnclamped(a.position,b.position,t);a.normal=Vector3.LerpUnclamped(a.normal,b.normal,t);a.tangent=Vector4.LerpUnclamped(a.tangent,b.tangent,t);a.color=Color.LerpUnclamped(a.color,b.color,t);a.uv0=Vector4.LerpUnclamped(a.uv0,b.uv0,t);a.uv1=Vector4.LerpUnclamped(a.uv1,b.uv1,t);a.uv2=Vector4.LerpUnclamped(a.uv2,b.uv2,t);a.uv3=Vector4.LerpUnclamped(a.uv3,b.uv3,t);return a;}
    }
}
