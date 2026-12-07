using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using Olca.Presentation.CustomScreen;
using Olca.Presentation.CustomScreen.CustomizeMode;
using Olca.Application.Battle;
using Olca.Core.Domain;
using Olca.Core.Logic.Battle;
using Olca.Tests.Mocks;

namespace Olca.Tests
{
    public class CustomizeMaterialBoundaryTests
    {
        private SimpleCardFactory factory;
        private SimpleFusionRecipeProvider recipes;

        [SetUp]
        public void SetUp()
        {
            factory = new SimpleCardFactory();
            recipes = new SimpleFusionRecipeProvider();
        }

        // DungeonBattleControllerと同じ3サービス・実ファクトリ・実レシピを使用する。
        private CustomScreenSystem Open(params Card[] cards)
        {
            var model = new CustomScreenSystem(new Deck(cards.ToList()),
                exceedSystem: new ExceedSystem(factory), tuningSystem: new TuningSystem(Olca.Tests.Mocks.MockTuningDefinitions.FromModifier),
                fusionSystem: new FusionSystem(recipes, factory));
            model.Open(new Card[0], new MockRandomProvider(0));
            return model;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void 全サービス構成_三枚目の超越調律候補を拒否し二枚融合の表示と実行を維持する(bool tuning)
        {
            var a = factory.CreateById(SimpleCardFactory.Sword);
            var bomb = factory.CreateById(SimpleCardFactory.Bomb);
            var third = tuning
                ? new Card("tuning", "調律", 1, CardRarity.Normal, CardCategory.Tuning, ElementType.None, CardSeries.None, 1, "検証")
                : factory.CreateById(SimpleCardFactory.Sword);
            var model = Open(a, bomb, third);
            Assert.IsFalse(model.IsCompatibleWithCurrentSelection(new[] { a, bomb }, third));
            WithView(model, (view, mode, button, selected) =>
            {
                view.OnCardClicked(a);
                Assert.IsFalse(button.interactable);
                view.OnCardClicked(bomb);
                Assert.IsTrue(button.interactable);
                view.OnCardClicked(third);
                CollectionAssert.AreEqual(new[] { a, bomb }, selected);
                Assert.IsTrue(button.interactable, "元の有効な二枚融合は実行可能");
                Assert.AreEqual("Fusion", typeof(CustomScreenView).GetMethod("DetectCustomizeOperation", Flags).Invoke(view, null).ToString());
                typeof(CustomScreenView).GetMethod("OnCustomizeExecuteRequested", Flags).Invoke(view, null);
                Assert.AreEqual(2, model.CurrentHand.Count);
                Assert.IsTrue(model.CurrentHand.Contains(third));
                Assert.IsTrue(model.CurrentHand.Any(c => c.Id == SimpleCardFactory.FireSword));
            });
        }

        [Test]
        public void 加工案内はcustomの現在割当と入力機器を使い候補と実行を区別する()
        {
            var profile=Olca.Unity.UnityInputProvider.CreateDefaultGamepadProfile();var edit=profile.BeginEdit();
            Assert.IsTrue(edit.TryAssign(("gamepad","custom","Confirm"),"LeftTrigger",out _));Assert.IsTrue(edit.TryAssign(("gamepad","custom","Cancel"),"RightTrigger",out _));profile=edit.Apply();
            var format=typeof(CustomScreenView).GetMethod("FormatProcessingHint",BindingFlags.Static|BindingFlags.NonPublic);var kindType=format.GetParameters()[0].ParameterType;
            string Hint(string kind,Olca.Unity.InputGuideDevice device)=>(string)format.Invoke(null,new object[]{System.Enum.Parse(kindType,kind),"融合",device,profile});
            var pad=Hint("Ready",Olca.Unity.InputGuideDevice.Gamepad);StringAssert.Contains("LT",pad);StringAssert.DoesNotContain("Enter",pad);StringAssert.DoesNotContain("Start",pad);
            var candidate=Hint("Candidate",Olca.Unity.InputGuideDevice.Gamepad);StringAssert.Contains("A / ×",candidate);StringAssert.DoesNotContain("South",candidate);StringAssert.Contains("LT",candidate);
            StringAssert.Contains("Enter",Hint("Ready",Olca.Unity.InputGuideDevice.KeyboardMouse));StringAssert.Contains("Space",Hint("Candidate",Olca.Unity.InputGuideDevice.KeyboardMouse));
            var touch=Hint("Ready",Olca.Unity.InputGuideDevice.Touch);StringAssert.Contains("タップ",touch);StringAssert.DoesNotContain("Enter",touch);StringAssert.DoesNotContain("LT",touch);
            var guide=typeof(CustomScreenView).GetMethod("FormatPadGuide",BindingFlags.Static|BindingFlags.NonPublic);
            var normal=(string)guide.Invoke(null,new object[]{false,false,profile});var processing=(string)guide.Invoke(null,new object[]{true,true,profile});
            StringAssert.DoesNotContain("LT:",normal);StringAssert.Contains("LT: 加工実行",processing);StringAssert.Contains("RT: 取消して戻る",processing);Assert.AreEqual(4,processing.Split('\n').Length);
            var primary=typeof(CustomScreenView).GetMethod("FormatPrimaryGuide",BindingFlags.Static|BindingFlags.NonPublic);
            string Main(Olca.Unity.InputGuideDevice device)=>(string)primary.Invoke(null,new object[]{device,profile});
            var padPrimary=Main(Olca.Unity.InputGuideDevice.Gamepad);StringAssert.Contains("LT: 確定して戦闘へ",padPrimary);StringAssert.Contains("RT: 最後の1枚を取消",padPrimary);StringAssert.Contains("A / ×: 選択",padPrimary);StringAssert.DoesNotContain("Start",padPrimary);
            var keyboardPrimary=Main(Olca.Unity.InputGuideDevice.KeyboardMouse);StringAssert.Contains("Space: 選択",keyboardPrimary);StringAssert.Contains("Esc: 最後の1枚を取消",keyboardPrimary);StringAssert.Contains("Enter: 確定して戦闘へ",keyboardPrimary);StringAssert.Contains("C: 加工",keyboardPrimary);Assert.AreEqual(2,keyboardPrimary.Split('\n').Length);StringAssert.DoesNotContain("C: 加工",padPrimary);StringAssert.DoesNotContain("C: 加工",Main(Olca.Unity.InputGuideDevice.Touch));
            var font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");
            foreach(var text in new[]{padPrimary,keyboardPrimary})foreach(int size in new[]{22,30})using(var generator=new TextGenerator()){
                var obj=new GameObject("GuideMetrics",typeof(RectTransform),typeof(Text));try{var label=obj.GetComponent<Text>();label.font=font;label.fontSize=size;label.text=CustomDisplay.Katakana(text);label.rectTransform.sizeDelta=new Vector2(740,size==22?110:140);generator.Populate(label.text,label.GetGenerationSettings(label.rectTransform.rect.size));Assert.AreEqual(label.text.Length,generator.characterCountVisible);}finally{Object.DestroyImmediate(obj);}
            }
            var captionObject=new GameObject("ConfirmCaption",typeof(RectTransform),typeof(Text));try{var label=captionObject.GetComponent<Text>();label.font=font;label.fontSize=40;label.resizeTextForBestFit=true;label.resizeTextMinSize=24;label.resizeTextMaxSize=40;label.text=CustomDisplay.Katakana("確定・戦闘へ");label.rectTransform.sizeDelta=new Vector2(260,72);using(var generator=new TextGenerator()){generator.Populate(label.text,label.GetGenerationSettings(label.rectTransform.rect.size));Assert.AreEqual(label.text.Length,generator.characterCountVisible);}}finally{Object.DestroyImmediate(captionObject);}
            Assert.AreEqual("Start",profile.Bindings[("gamepad","menu","Confirm")]);
        }
        [Test]
        public void 三枚融合は候補でも直接実行でも拒否して手札を維持する()
        {
            var a=factory.CreateById(SimpleCardFactory.Sword);var b=factory.CreateById(SimpleCardFactory.Bomb);var c=factory.CreateById(SimpleCardFactory.Heal);var model=Open(a,b,c);
            Assert.IsFalse(model.IsCompatibleWithCurrentSelection(new[]{a,b},c));Assert.IsFalse(model.ExecuteFusion(new[]{a,b,c}).IsSuccess);
            CollectionAssert.AreEquivalent(new[]{a,b,c},model.CurrentHand);
        }

        [Test]
        public void 加工素材は使用予定から除外し素材の解除順は使用順と分離する()
        {
            var a = factory.CreateById(SimpleCardFactory.Sword);
            var b = factory.CreateById(SimpleCardFactory.Bomb);
            var model = Open(a, b);
            Assert.IsTrue(model.TrySelectCard(a));
            WithView(model, (view, mode, button, selected) =>
            {
                view.OnCardClicked(a);
                Assert.AreEqual(0, selected.Count, "使用予定カードは素材にできない");
                CollectionAssert.AreEqual(new[] { a }, model.SelectedCards);
                Assert.IsFalse(button.interactable);
                Assert.IsTrue(model.TryDeselectCard(a));
                view.OnCardClicked(a);
                view.OnCardClicked(b);
                Assert.IsTrue(button.interactable);
                view.OnCardClicked(a);
                CollectionAssert.AreEqual(new[] { b }, selected, "順不同レシピの素材解除は自由");
                Assert.IsFalse(button.interactable);
                Assert.AreEqual(0, model.SelectedCards.Count);
            });
        }

        [Test]
        public void 加工プレビューは本絵と専用miniを分け借用し素材とUndoを変更しない()
        {
            Assert.AreEqual("ソザイのケイトウがヒトつです",CustomDisplay.Katakana("素材の系統が一つです"));
            var a=factory.CreateById("sword");var b=factory.CreateById("bomb");var model=Open(a,b);var before=model.CurrentHand.ToArray();var texture=new Texture2D(16,16);var art=Sprite.Create(texture,new Rect(0,0,16,16),new Vector2(.5f,.5f));var mini=Sprite.Create(texture,new Rect(0,0,8,8),new Vector2(.5f,.5f));
            try{WithView(model,(view,mode,button,selected)=>{
                var imageObject=new GameObject("SelectedCardImage",typeof(RectTransform),typeof(Image));imageObject.transform.SetParent(view.transform,false);var image=imageObject.GetComponent<Image>();typeof(CustomScreenView).GetField("selectedCardImage",Flags).SetValue(view,image);
                var textObject=new GameObject("Description",typeof(RectTransform),typeof(Text));textObject.transform.SetParent(view.transform,false);var text=textObject.GetComponent<Text>();text.font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");typeof(CustomScreenView).GetField("selectedCardDescription",Flags).SetValue(view,text);
                view.ConfigureCardVisuals(new[]{new CardVisualEntry{CardId="fire_sword",Illustration=art,CustomIcon=mini},new CardVisualEntry{CardId="sword",CustomIcon=mini},new CardVisualEntry{CardId="bomb",CustomIcon=mini}});selected.Add(a);selected.Add(b);var update=typeof(CustomScreenView).GetMethod("UpdateCustomizationPreview",Flags);update.Invoke(view,new object[]{-1});
                Assert.AreSame(art,image.sprite);Assert.AreNotSame(mini,image.sprite);Assert.AreEqual(Color.white,image.color);Assert.AreEqual(2,view.GetComponentsInChildren<Image>().Count(i=>i.name=="MaterialIcon"&&i.sprite==mini));StringAssert.Contains("ソード",text.text);StringAssert.Contains("ボム",text.text);StringAssert.Contains("ミジッコウ",text.text);CollectionAssert.AreEqual(before,model.CurrentHand);Assert.AreEqual(0,model.CustomizationUndoCount);Assert.AreEqual(0,model.SelectedCards.Count);
                mode.Exit();typeof(CustomScreenView).GetMethod("UpdateProcessingControls",Flags).Invoke(view,null);Assert.IsFalse(view.GetComponentsInChildren<Image>().Any(i=>i.name=="MaterialIcon"));Assert.IsNull(image.sprite);mode.Enter();
                selected.Clear();update.Invoke(view,new object[]{-1});Assert.IsNull(image.sprite);Assert.AreEqual(0,image.color.a);var frames=view.GetComponentsInChildren<Image>().Where(i=>i.name.StartsWith("ProcessingMaterial_")).ToArray();Assert.AreEqual(2,frames.Length);Assert.IsTrue(frames.All(i=>!i.raycastTarget));
                var emptyIcons=view.GetComponentsInChildren<Image>().Where(i=>i.name=="MaterialIcon").ToArray();Assert.AreEqual(2,emptyIcons.Length);Assert.IsTrue(emptyIcons.All(i=>!i.enabled&&i.sprite==null&&!i.raycastTarget),"空き2枠は非入力で、前回のminiを描画しない");Assert.IsFalse(button.interactable);CollectionAssert.AreEqual(before,model.CurrentHand);Assert.AreEqual(0,model.CustomizationUndoCount);
            });Assert.IsTrue(art!=null);Assert.IsTrue(mini!=null);}finally{UnityEngine.Object.DestroyImmediate(art);UnityEngine.Object.DestroyImmediate(mini);UnityEngine.Object.DestroyImmediate(texture);}
        }
        [Test]
        public void 加工操作はJiki表示で通常確定を一時退避し取消後に同じ操作位置へ戻す()
        {
            var model=Open(factory.CreateById("sword"),factory.CreateById("bomb"));WithView(model,(view,mode,button,selected)=>{
                var normal=new GameObject("Confirm",typeof(RectTransform),typeof(Button));normal.transform.SetParent(view.transform,false);var rect=(RectTransform)normal.transform;rect.anchoredPosition=new Vector2(20,-400);typeof(CustomScreenView).GetField("confirmButton",Flags).SetValue(view,normal.GetComponent<Button>());var normalLabel=new GameObject("Label",typeof(RectTransform),typeof(Text));normalLabel.transform.SetParent(normal.transform,false);normalLabel.GetComponent<Text>().font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                var guideObject=new GameObject("Guide",typeof(RectTransform),typeof(Text));guideObject.transform.SetParent(mode.transform,false);var guide=guideObject.GetComponent<Text>();typeof(CustomizeModeView).GetField("guideText",Flags).SetValue(mode,guide);var font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");mode.ConfigurePresentation(font);mode.ApplyLayout(1);Assert.AreSame(font,guide.font);Assert.AreEqual(Color.white,guide.color);
                var visibility=typeof(CustomScreenView).GetMethod("UpdateProcessingControls",Flags);visibility.Invoke(view,null);Assert.IsFalse(normal.activeSelf);typeof(CustomScreenView).GetMethod("ShowDetailsValue",Flags).Invoke(view,new object[]{"テスト"});var close=view.GetComponentsInChildren<Button>().Single(b=>b.name=="CloseCustomPadDetails");Assert.IsTrue(close.gameObject.activeInHierarchy);close.onClick.Invoke();Assert.IsTrue(mode.IsActive);Assert.IsFalse(normal.activeSelf);mode.Exit();visibility.Invoke(view,null);Assert.IsTrue(normal.activeSelf);Assert.AreEqual(new Vector2(20,-400),rect.anchoredPosition);Assert.IsFalse(model.IsConfirming);Assert.AreEqual(0,model.CustomizationUndoCount);
            });
        }

        [TestCase(false)] [TestCase(true)]
        public void 非表示からの論理取消は復帰だけに使い次の押し直しで末尾を取り消す(bool reverse)
        {
            var a=factory.CreateById("sword");var b=factory.CreateById("bomb");var model=Open(a,b);
            var order=reverse?new[]{b,a}:new[]{a,b};
            foreach(var card in order)Assert.IsTrue(model.TrySelectCard(card));
            WithView(model,(view,mode,button,selected)=>{
                mode.Exit();var cursor=new CustomScreenCursor();cursor.MoveToCard(1);
                typeof(CustomScreenView).GetField("cursor",Flags).SetValue(view,cursor);
                view.ConfigureLogicalConfirmation((stamp,action)=>action(),()=>0);
                view.ToggleCustomPresentation();Assert.IsTrue(view.IsCustomPresentationHidden);
                // 描画フレームと論理フレームの到着がずれた通常Playerの境界を再現する。
                typeof(CustomScreenView).GetField("lastModeInputFrame",Flags).SetValue(view,-1);
                var cancel=new Olca.Core.Logic.Integration.LogicalInput{MenuCancelButtonDown=true};
                view.HandleLogicalConfirmation(cancel);
                Assert.IsFalse(view.IsCustomPresentationHidden);Assert.IsTrue(model.IsOpen);Assert.IsFalse(model.IsConfirming);
                CollectionAssert.AreEqual(order,model.SelectedCards);Assert.AreEqual(order.Sum(c=>c.GetFinalCost()),model.GetTotalUsedCost());
                Assert.AreSame(cursor,typeof(CustomScreenView).GetField("cursor",Flags).GetValue(view));
                view.HandleLogicalConfirmation(cancel);CollectionAssert.AreEqual(order,model.SelectedCards,"復帰した描画フレームでは再処理しない");
                typeof(CustomScreenView).GetField("lastModeInputFrame",Flags).SetValue(view,-1);
                view.HandleLogicalConfirmation(new Olca.Core.Logic.Integration.LogicalInput());CollectionAssert.AreEqual(order,model.SelectedCards,"離すだけでは取消しない");
                view.HandleLogicalConfirmation(cancel);CollectionAssert.AreEqual(new[]{order[0]},model.SelectedCards);
            });
        }

        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        private static void WithView(CustomScreenSystem model,
            System.Action<CustomScreenView, CustomizeModeView, Button, List<Card>> check)
        {
            var root = new GameObject("CustomizeBoundaryTest", typeof(RectTransform));
            var modeObject = new GameObject("Mode", typeof(RectTransform));
            modeObject.transform.SetParent(root.transform);
            try
            {
                var view = root.AddComponent<CustomScreenView>();
                var mode = modeObject.AddComponent<CustomizeModeView>();
                var button = modeObject.AddComponent<Button>();
                typeof(CustomizeModeView).GetField("executeButton", Flags).SetValue(mode, button);
                typeof(CustomScreenView).GetField("customScreen", Flags).SetValue(view, model);
                typeof(CustomScreenView).GetField("customizeModeView", Flags).SetValue(view, mode);
                mode.Enter();
                var selected = (List<Card>)typeof(CustomScreenView).GetField("customizeSelectedCards", Flags).GetValue(view);
                check(view, mode, button, selected);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [TestCase(true)] [TestCase(false)]
        public void 加工終了を同じフレームの論理確定取消へ重ねず使用予定を維持する(bool cancel)
        {
            Olca.Unity.GameplayPause.SetPaused(false);Olca.Unity.GameplayPause.UpdateInputBarrier(false);Olca.Unity.GameplayPause.AdvanceLogicalFrame();Olca.Unity.GameplayPause.AdvanceLogicalFrame();
            var a=factory.CreateById("sword");var b=factory.CreateById("bomb");var heal=factory.CreateById("heal");var model=Open(a,b,heal);Assert.IsTrue(model.TrySelectCard(heal));
            WithView(model,(view,mode,button,selected)=>{
                view.ConfigureLogicalConfirmation((stamp,action)=>action(),()=>System.Diagnostics.Stopwatch.GetTimestamp());
                if(cancel)typeof(CustomScreenView).GetMethod("OnCustomizeModeCancelled",Flags).Invoke(view,null);
                else {view.OnCardClicked(a);view.OnCardClicked(b);model.OnFused+=card=>mode.Exit();typeof(CustomScreenView).GetMethod("OnCustomizeExecuteRequested",Flags).Invoke(view,null);Assert.AreEqual(1,model.CustomizationUndoCount);}
                view.HandleLogicalConfirmation(new Olca.Core.Logic.Integration.LogicalInput{MenuCancelButtonDown=cancel,MenuConfirmButtonDown=!cancel});
                Assert.IsFalse(mode.IsActive);Assert.IsFalse(model.IsConfirming);CollectionAssert.AreEqual(new[]{heal},model.SelectedCards);
            });
        }

        [TestCase(false)] [TestCase(true)]
        public void 加工Undoは生成物以降の使用順アイコンも解除して材料を復元する(bool paused)
        {
            bool wasPaused=Olca.Unity.GameplayPause.IsPaused;
            var pauseFlags=BindingFlags.Static|BindingFlags.NonPublic;
            var release=typeof(Olca.Unity.GameplayPause).GetField("awaitRelease",pauseFlags);
            var resume=typeof(Olca.Unity.GameplayPause).GetField("resumeFrames",pauseFlags);
            var wasRelease=release.GetValue(null);var wasResume=resume.GetValue(null);
            Olca.Unity.GameplayPause.SetPaused(paused);
            try {
            var a=factory.CreateById("bomb");var b=factory.CreateById("bomb");
            var prefix=factory.CreateById("sword");var suffix=factory.CreateById("shield");
            var model=Open(a,b,prefix,suffix);var result=model.ExecuteExceed(a,b).ResultCard;
            Assert.IsTrue(model.TrySelectCard(prefix));Assert.IsTrue(model.TrySelectCard(result));Assert.IsTrue(model.TrySelectCard(suffix));
            WithView(model,(view,mode,button,selected)=>{
                mode.Exit();var root=view.gameObject;
                try {
                typeof(CustomScreenView).GetField("cursor",Flags).SetValue(view,new CustomScreenCursor());
                var container=new GameObject("Hand",typeof(RectTransform));container.transform.SetParent(root.transform,false);
                typeof(CustomScreenView).GetField("handCardContainer",Flags).SetValue(view,container.transform);
                typeof(CustomScreenView).GetField("handCardPrefab",Flags).SetValue(view,UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/HandCardViewPrefab.prefab"));
                var indicator=new GameObject("SelectionIndicator",typeof(RectTransform));indicator.transform.SetParent(root.transform,false);
                var slots=new List<Image>();for(int i=0;i<5;i++){var slot=new GameObject("Slot"+i,typeof(RectTransform),typeof(Image));slot.transform.SetParent(indicator.transform,false);((RectTransform)slot.transform).anchoredPosition=new Vector2(i*50,0);slots.Add(slot.GetComponent<Image>());}
                typeof(CustomScreenView).GetMethod("UpdateSelectedCardDisplay",Flags).Invoke(view,null);
                Assert.IsNotNull(slots[1].sprite);Assert.IsNotNull(slots[2].sprite);
                model.OnCustomizationUndone+=()=>typeof(CustomScreenView).GetMethod("OnCustomizationUndone",Flags).Invoke(view,null);
                Assert.IsTrue(model.TryUndoCustomization());
                CollectionAssert.AreEqual(new[]{prefix},model.SelectedCards);Assert.AreEqual(prefix.GetFinalCost(),model.GetTotalUsedCost());
                CollectionAssert.AreEquivalent(new[]{a.Id,b.Id,suffix.Id},model.CurrentHand.Select(c=>c.Id));
                Assert.IsFalse(model.CurrentHand.Contains(result));Assert.AreEqual(0,model.CustomizationUndoCount);
                Assert.AreSame(view.GetCardIconForCard(prefix),slots[0].sprite);
                for(int i=1;i<5;i++)Assert.IsNull(slots[i].sprite,"解除された使用順に古い絵を残さない");
                } finally {
                    // EditModeの同期破棄より前に、このfixtureが開始した演出の所有期間を終える。
                    foreach(var hand in root.GetComponentsInChildren<HandCardView>(true)) {
                        var lifetime=(System.Threading.CancellationTokenSource)typeof(HandCardView).GetField("destroyCts",Flags).GetValue(hand);
                        var token=lifetime.Token;
                        typeof(HandCardView).GetMethod("OnDestroy",Flags).Invoke(hand,null);
                        Assert.IsTrue(token.IsCancellationRequested);
                    }
                    foreach(var effect in root.GetComponentsInChildren<Olca.Presentation.Effects.CardEffectView>(true))
                        typeof(Olca.Presentation.Effects.CardEffectView).GetMethod("OnDestroy",Flags).Invoke(effect,null);
                }
            });
            } finally {
                Olca.Unity.GameplayPause.SetPaused(wasPaused);
                release.SetValue(null,wasRelease);resume.SetValue(null,wasResume);
            }
        }

        [TestCase(1, false)]
        [TestCase(2, true)]
        public void 超越_同参照素材の実在枚数を確認する(int copies, bool allowed)
        {
            var card = factory.CreateById(SimpleCardFactory.Sword);
            var other = factory.CreateById(SimpleCardFactory.Heal);
            var cards = Enumerable.Repeat(card, copies).Concat(new[] { other }).ToArray();
            var model = Open(cards);
            model.TrySelectCard(other);
            var hand = model.CurrentHand.ToArray();
            var selection = model.SelectedCards.ToArray();
            int events = 0;
            model.OnExceeded += _ => events++;
            var result = model.ExecuteExceed(card, card);
            Assert.AreEqual(allowed, result.IsSuccess);
            Assert.AreEqual(allowed ? 1 : 0, events);
            CollectionAssert.AreEqual(selection, model.SelectedCards);
            if (allowed)
            {
                Assert.AreEqual(1, model.CurrentHand.Count);
                Assert.AreEqual(ExceedLevel.Lv1, model.CurrentHand[0].ExceedLevel);
            }
            else
            {
                Assert.AreEqual("指定カードが手札にありません", result.ErrorMessage);
                CollectionAssert.AreEqual(hand, model.CurrentHand);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void 全サービス構成_異段階の同IDを融合候補として許可しない(bool reverse)
        {
            var a = factory.CreateById(SimpleCardFactory.Sword);
            var b = factory.CreateExceeded(a, ExceedLevel.Lv1);
            var bomb = factory.CreateById(SimpleCardFactory.Bomb);
            var model = Open(a, b, bomb);
            var first = reverse ? b : a;
            var second = reverse ? a : b;
            Assert.IsFalse(model.CanExceed(first, second));
            Assert.IsFalse(model.IsCompatibleWithCurrentSelection(new[] { first }, second));
            Assert.AreEqual(!reverse,model.IsCompatibleWithCurrentSelection(new[] { first }, bomb),"特殊レシピは元定義のソードだけを登録");
            Assert.IsFalse(model.ExecuteExceed(first, second).IsSuccess);
            Assert.IsFalse(model.ExecuteFusion(new[] { first, second }).IsSuccess);
            CollectionAssert.AreEqual(new[] { a, b, bomb }, model.CurrentHand);
            Assert.AreEqual(0, model.SelectedCards.Count);
        }

        [TestCase(ExceedLevel.Normal)]
        [TestCase(ExceedLevel.Lv1)]
        [TestCase(ExceedLevel.Lv2)]
        public void 全サービス構成_同段階超越を維持する(ExceedLevel level)
        {
            var original = factory.CreateById(SimpleCardFactory.Sword);
            var a = level == ExceedLevel.Normal ? original : factory.CreateExceeded(original, level);
            var b = level == ExceedLevel.Normal ? factory.CreateById(SimpleCardFactory.Sword) : factory.CreateExceeded(original, level);
            var model = Open(a, b);
            Assert.IsTrue(model.IsCompatibleWithCurrentSelection(new[] { a }, b));
            var result = model.ExecuteExceed(a, b);
            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual((ExceedLevel)((int)level + 1), result.ResultCard.ExceedLevel);
            Assert.AreEqual(1, model.CurrentHand.Count);
        }

        [Test]
        public void 全サービス構成_上限段階2枚を融合候補にしない()
        {
            var card = factory.CreateExceeded(factory.CreateById(SimpleCardFactory.Sword), ExceedLevel.Lv3);
            var other = factory.CreateExceeded(factory.CreateById(SimpleCardFactory.Sword), ExceedLevel.Lv3);
            var model = Open(card, other);
            Assert.IsFalse(model.IsCompatibleWithCurrentSelection(new[] { card }, other));
            Assert.IsFalse(model.ExecuteExceed(card, other).IsSuccess);
            Assert.AreEqual(2, model.CurrentHand.Count);
        }

        [Test]
        public void 融合候補_部分一致でも必要枚数を超えない()
        {
            Assert.IsTrue(recipes.HasRecipeContaining(new[] { SimpleCardFactory.Sword }));
            Assert.IsTrue(recipes.HasRecipeContaining(new[] { SimpleCardFactory.Bomb }));
            Assert.IsTrue(recipes.HasRecipeContaining(new[] { SimpleCardFactory.Bomb, SimpleCardFactory.Sword }));
            Assert.IsFalse(recipes.HasRecipeContaining(new[] { SimpleCardFactory.Sword, SimpleCardFactory.Sword }));
            Assert.IsFalse(recipes.HasRecipeContaining(new[] { SimpleCardFactory.Bomb, SimpleCardFactory.Bomb }));
            Assert.IsFalse(recipes.HasRecipeContaining(new[] { SimpleCardFactory.Sword, SimpleCardFactory.Bomb, SimpleCardFactory.Sword }));
            Assert.IsFalse(recipes.HasRecipeContaining(null));
            Assert.IsFalse(recipes.HasRecipeContaining(new string[0]));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void 全サービス構成_正規融合は素材順によらず成功する(bool reverse)
        {
            var a = factory.CreateById(SimpleCardFactory.Sword);
            var b = factory.CreateById(SimpleCardFactory.Bomb);
            var model = Open(a, b);
            var materials = reverse ? new[] { b, a } : new[] { a, b };
            Assert.IsTrue(model.IsCompatibleWithCurrentSelection(new[] { materials[0] }, materials[1]));
            var result = model.ExecuteFusion(materials);
            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual(SimpleCardFactory.FireSword, result.ResultCard.Id);
            CollectionAssert.AreEqual(new[] { result.ResultCard }, model.CurrentHand);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void 融合_余分な同ID素材を消費せず拒否する(bool reverse)
        {
            var a = factory.CreateById(SimpleCardFactory.Sword);
            var b = factory.CreateById(SimpleCardFactory.Sword);
            var bomb = factory.CreateById(SimpleCardFactory.Bomb);
            var model = Open(a, b, bomb);
            var materials = reverse ? new[] { bomb, a, b } : new[] { a, b, bomb };
            Assert.IsNull(recipes.FindResultCardId(materials.Select(c => c.Id).ToArray()));
            Assert.IsFalse(model.ExecuteFusion(materials).IsSuccess);
            CollectionAssert.AreEqual(new[] { a, b, bomb }, model.CurrentHand);
        }
    }
    public class ProductCustomizationDefinitionTests
    {
        private sealed class Store : Olca.Core.Logic.Dungeon.ICheckpointStore
        {
            private readonly Olca.Core.Logic.Dungeon.MemoryCheckpointStore inner;
            public bool Fail;
            public Store(Olca.Core.Logic.Dungeon.CheckpointDefinitions definitions) { inner=new Olca.Core.Logic.Dungeon.MemoryCheckpointStore(definitions); }
            public Olca.Core.Domain.CheckpointDto Read()=>inner.Read();
            public bool TryWrite(Olca.Core.Domain.CheckpointDto dto,out string error) { if(Fail){error="保存失敗fixture";return false;}return inner.TryWrite(dto,out error); }
        }

        [TestCase(false)][TestCase(true)]
        public void 加工後の保存失敗と復帰は加工前の戦闘開始構成を保つ(bool tune)
        {
            var f=new SimpleCardFactory();var map=Olca.Core.Domain.DungeonConfig.CreateTestDungeon(20,30,3);
            var deck=new Deck(new List<Card>{f.CreateById("sword"),f.CreateById("sword"),f.CreateById("tuning")});
            var defs=Olca.Core.Logic.Dungeon.DungeonCheckpointSession.CreateDefault(map,deck).Definitions;
            var store=new Store(defs);var session=new Olca.Core.Logic.Dungeon.DungeonCheckpointSession(defs,store);
            var random=new MockRandomProvider(0);var logger=new MockLogger();
            var game=new Olca.Core.Logic.Integration.DungeonBattleManager(map,new PlayerCharacter(100),deck,random,logger,
                new ExceedSystem(f),new TuningSystem(f.GetTuningDefinition),checkpoints:session,cardDatabase:f);
            for(int n=0;n<20&&game.CurrentBattle==null;n++)game.Tick(50);
            Assert.IsNotNull(game.CurrentBattle);game.CurrentBattle.CustomGauge.SetGauge(CustomGaugeSystem.MAX_GAUGE);
            game.CurrentBattle.OpenCustomScreen(random);var cs=game.CurrentBattle.CustomScreen;
            var a=cs.CurrentHand.First(c=>c.Id=="sword");var b=cs.CurrentHand.First(c=>tune?c.Id=="tuning":c.Id=="sword"&&!object.ReferenceEquals(c,a));
            Assert.IsTrue(cs.ExecuteCustomization(new[]{a,b}).CanExecute);var sequence=store.Read().Sequence;
            store.Fail=true;foreach(var e in game.CurrentBattle.Enemies.ToArray())e.TakeDamage(e.MaxHp,ElementType.None);
            game.SelectCardReward(null);game.SelectCurrencyReward(false);
            Assert.IsTrue(game.Dungeon.IsCheckpointBlocked);Assert.AreEqual(sequence,store.Read().Sequence);
            Assert.IsTrue(Olca.Core.Logic.Integration.DungeonBattleManager.TryRestoreCheckpoint(
                new Olca.Core.Logic.Dungeon.DungeonCheckpointSession(defs,store),random,logger,out var reopened,out var error,
                new ExceedSystem(f),new TuningSystem(f.GetTuningDefinition),cardDatabase:f),error);
            reopened.ActivateCheckpoint();var restored=reopened.CurrentBattle.CustomScreen;
            if(!restored.IsOpen){reopened.CurrentBattle.CustomGauge.SetGauge(CustomGaugeSystem.MAX_GAUGE);reopened.CurrentBattle.OpenCustomScreen(random);}
            Assert.AreEqual(3,restored.CurrentHand.Count);Assert.AreEqual(2,restored.CurrentHand.Count(c=>c.Id=="sword"));
            Assert.IsTrue(restored.CurrentHand.All(c=>c.TuningCount==0&&c.ExceedLevel==ExceedLevel.Normal));
            store.Fail=false;Assert.IsTrue(game.RetryCheckpoint());Assert.AreEqual(3,game.Dungeon.GetCurrentDeck().TotalCount);
        }

        [Test]
        public void 調律は同名個体を区別して消費し取消で元の構成と値へ戻る()
        {
            var f = new SimpleCardFactory(); var a = f.CreateById("sword"); var b = f.CreateById("sword");
            var t = f.CreateById("tuning"); var deck = new Deck(new List<Card>{a,b,t});
            var cs = new CustomScreenSystem(deck, tuningSystem: new TuningSystem(f.GetTuningDefinition));
            cs.Open(new Card[0], new MockRandomProvider(0));
            var preview = cs.PreviewCustomization(new[]{t,a}); Assert.IsTrue(preview.CanExecute);
            Assert.AreEqual(40, preview.ResultCard.GetFinalPower()); Assert.AreEqual(3,cs.CurrentHand.Count);
            var result = cs.ExecuteTuning(a,t).ResultCard;
            Assert.IsNotNull(result); Assert.AreEqual(2,cs.CurrentHand.Count); Assert.Contains(b,cs.CurrentHand.ToList());
            Assert.IsFalse(cs.ExecuteTuning(a,t).IsSuccess); Assert.AreEqual(30,b.GetFinalPower());
            Assert.IsTrue(cs.TryUndoCustomization()); Assert.AreEqual(2,cs.CurrentHand.Count(c=>c.Id=="sword"));
            Assert.AreEqual(1,cs.CurrentHand.Count(c=>c.Id=="tuning"));
            Assert.AreEqual(3,cs.CurrentHand.Distinct().Count()); Assert.AreEqual(30,a.GetFinalPower());
            Assert.AreEqual(0,a.TuningCount); Assert.IsFalse(cs.TryUndoCustomization());
        }

        [Test]
        public void 調律は総回数に応じて加算し上位生成では標準状態へ戻る()
        {
            var f = new SimpleCardFactory(); var tuning = new TuningSystem(f.GetTuningDefinition);
            var a = f.CreateById("sword"); var material = f.CreateById("tuning");
            var first=tuning.Execute(a,material).ResultCard; var second=tuning.Execute(first,material).ResultCard;
            Assert.AreEqual(50,second.GetFinalPower()); Assert.AreEqual(2,second.TuningCount);
            Assert.AreEqual(1,second.GetFinalCost()); Assert.AreEqual(a.Element,second.Element);
            var upper=f.CreateExceeded(second,ExceedLevel.Lv1); Assert.AreEqual(45,upper.GetFinalPower());
            Assert.AreEqual(0,upper.TuningCount); Assert.AreEqual(30,a.GetFinalPower());
            Assert.IsNull(f.GetTuningDefinition(f.CreateById("bomb")));
        }

        [TestCase(ExceedLevel.Normal,ExceedLevel.Lv1,45)]
        [TestCase(ExceedLevel.Lv1,ExceedLevel.Lv2,60)]
        [TestCase(ExceedLevel.Lv2,ExceedLevel.Lv3,90)]
        public void ソード上位定義は元の加工値によらず固定値と固有名を参照する(ExceedLevel before,ExceedLevel after,int power)
        {
            var f=new SimpleCardFactory();var normal=f.CreateById("sword");
            var a=before==ExceedLevel.Normal?normal:f.CreateExceeded(normal,before);
            a.Modifier.BonusDamage=999; Assert.IsTrue(f.HasExceededDefinition(a,after));
            var result=new ExceedSystem(f).Execute(a,a.Clone()).ResultCard;
            Assert.AreEqual(power,result.GetFinalPower()); Assert.AreNotEqual(a.Name,result.Name);
            Assert.AreEqual(a.Series,result.Series); Assert.AreEqual(after,result.ExceedLevel);
            Assert.AreEqual(0,result.Modifier.BonusDamage); Assert.AreEqual(0,result.TuningCount);
            Assert.IsTrue(f.HasExceededDefinition(f.CreateById("bomb"),ExceedLevel.Lv1));
            Assert.IsFalse(f.HasExceededDefinition(f.CreateById("heal"),ExceedLevel.Lv1));
            Assert.IsFalse(f.HasExceededDefinition(normal,ExceedLevel.Lv3));
        }

        [TestCase("sword",0,"1218C1F2DB25767F19997CB95FC15F3A97EEEBBCFFA7E0C2036D866E68B60E55")]
        [TestCase("bomb",0,"948DDFF162CDF844C1E2B7E1B44E9B776100D14E9FD9D3C098D6B0160C7F2644")]
        [TestCase("heal",0,"E666B3AE7FBA6907FA594A0B37FD3137EF68086A13E670D005ECA54978C92626")]
        [TestCase("shield",0,"6730B35646456713B6C9C8BC84D3FB713691C3EBF9881C630F306DD8A981AC17")]
        [TestCase("tuning",0,"57DA3BACEBD001C9ED0C8F7A9FD9B617CC96F6B21E45A95EDF035D7FD168942E")]
        [TestCase("fire_sword",0,"592FA9E3C764DF64FAA94E41C21171F7DFA3EC214BBC3769D5AECCBC6E5498F5")]
        [TestCase("sword",1,"1FC17C6DD1A12891D4E424446DBC484419BF84315F551CAA860EA16D80D4FA3F")]
        [TestCase("sword",2,"32AC390531376B97233A72E81F610D49C32887CC884A40A74BDC7FFD73FA1088")]
        [TestCase("sword",3,"B58BFD0036E88A28342E20FE7E19B5C25C24DB290821348F579F1071E737F9CE")]
        public void 登録前の基本六種とソード上位三種の定義ハッシュを維持する(string id,int level,string expected)
        {
            var f=new SimpleCardFactory();var card=f.CreateById(id);
            if(level!=0)card=f.CreateExceeded(card,(ExceedLevel)level);
            Assert.AreEqual(expected,CollectionDisplay.DefinitionHash(card));
        }

        [TestCase(ExceedLevel.Normal,ExceedLevel.Lv1,60,"ボム★（カリ）")]
        [TestCase(ExceedLevel.Lv1,ExceedLevel.Lv2,80,"ボム★★（カリ）")]
        [TestCase(ExceedLevel.Lv2,ExceedLevel.Lv3,120,"ボム★★★（カリ）")]
        public void ボム上位は明示された標準定義を生成し素材補正を持ち込まない(
            ExceedLevel before,ExceedLevel after,int power,string name)
        {
            var f=new SimpleCardFactory(new CardPoiseSettings(bomb:37),cardTimings:
                new Dictionary<string,PlayerAttackTiming>{{SimpleCardFactory.Bomb,new PlayerAttackTiming(3,11,6)}});
            var normal=f.CreateById(SimpleCardFactory.Bomb);
            var a=before==ExceedLevel.Normal?normal:f.CreateExceeded(normal,before);
            a.Modifier.BonusDamage=999;
            Assert.IsTrue(f.HasExceededDefinition(a,after));
            var result=new ExceedSystem(f).Execute(a,a.Clone()).ResultCard;
            Assert.AreEqual(power,result.Power);Assert.AreEqual(power,result.GetFinalPower());Assert.AreEqual(name,result.Name);
            Assert.AreEqual(SimpleCardFactory.Bomb,result.Id);Assert.AreEqual(after,result.ExceedLevel);
            Assert.AreEqual(0,result.Modifier.BonusDamage);Assert.AreEqual(0,result.TuningCount);
            foreach(var property in new[]{"Cost","Rarity","Category","Element","Series","Description","SubCategory",
                "Properties","PoiseDamage","HitInvincibilityMs","StartupTime","RecoveryTime","StartupFrames",
                "RecoveryFrames","RecoveryCancelAfterFrames","IsInstantEffect","ExtendRecoveryDuringDerivative"})
                Assert.AreEqual(typeof(Card).GetProperty(property).GetValue(normal),
                    typeof(Card).GetProperty(property).GetValue(result),property);
            var clone=f.CreateExceeded(normal,after);Assert.AreNotSame(result,clone);
            result.Modifier.BonusDamage=123;Assert.AreEqual(power,clone.GetFinalPower());
            Assert.IsFalse(f.HasExceededDefinition(normal,ExceedLevel.Lv2));
            Assert.IsFalse(f.HasExceededDefinition(f.CreateExceeded(normal,ExceedLevel.Lv3),ExceedLevel.Lv3));
            var wrongSeries=new Card("bomb","別シリーズ",2,CardRarity.Normal,CardCategory.Attack,
                ElementType.None,CardSeries.Sword,40,"fixture");
            Assert.IsFalse(f.HasExceededDefinition(wrongSeries,ExceedLevel.Lv1));
        }

        [Test]
        public void ボム登録は加工入口と図鑑保存定義に届き未知カードは製品加工で拒否する()
        {
            var f=new SimpleCardFactory();var a=f.CreateById("bomb");var b=f.CreateById("bomb");
            var cs=new CustomScreenSystem(new Deck(new List<Card>{a,b}),exceedSystem:new ExceedSystem(f));
            cs.Open(new Card[0],new MockRandomProvider(0));Assert.IsTrue(cs.PreviewCustomization(new[]{a,b}).CanExecute);
            Assert.IsTrue(cs.ExecuteExceed(a,b).IsSuccess);Assert.AreEqual(60,cs.CurrentHand.Single().Power);
            Assert.IsTrue(cs.TryUndoCustomization());Assert.AreEqual(2,cs.CurrentHand.Count);
            var unknown=new Card("unknown","未登録",1,CardRarity.Normal,CardCategory.Attack,
                ElementType.None,CardSeries.Bomb,40,"fixture");
            var other=unknown.Clone();var rejected=new CustomScreenSystem(new Deck(new List<Card>{unknown,other}),exceedSystem:new ExceedSystem(f));
            rejected.Open(new Card[0],new MockRandomProvider(0));
            Assert.IsFalse(f.HasExceededDefinition(unknown,ExceedLevel.Lv1));
            Assert.IsFalse(rejected.PreviewCustomization(new[]{unknown,other}).CanExecute);
            Assert.AreEqual(2,rejected.CurrentHand.Count);
            var profile=new ClearReturnProfile {
                DiscoveredCards=new[]{new DiscoveredCard {Id=a.Id,Name=a.Name,Level=a.ExceedLevel,
                    Rarity=a.Rarity,DefinitionHash=CollectionDisplay.DefinitionHash(a)}},
                Owned=new[]{new OwnedCardCount {Id=a.Id,Name=a.Name,Level=a.ExceedLevel,
                    Rarity=a.Rarity,DefinitionHash=CollectionDisplay.DefinitionHash(a),Count=2}} };
            var profileBefore=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(profile);
            Assert.IsTrue(CollectionDisplay.IsKnown(profile,a,f.CollectionCards));
            var restore=typeof(Olca.Core.Logic.Dungeon.CheckpointDefinitions).GetMethod("RestoreCard",
                BindingFlags.Instance|BindingFlags.NonPublic);
            Assert.IsNotNull(restore);
            var definitions=new Olca.Core.Logic.Dungeon.CheckpointDefinitions("bomb-registration-test",
                DungeonConfig.CreateTestDungeon(20,30,3));
            foreach(var registered in f.CollectionCards)
                definitions.RegisterCard("test/"+CollectionDisplay.DefinitionHash(registered),registered);
            var processing=Olca.Core.Logic.Dungeon.PortableProcessingCatalog.Capture("test/bomb","v1",
                f.FusionCards,f,new FusionDefinitionCatalog(),f.GetTuningDefinition).Restore();
            foreach(var level in new[]{ExceedLevel.Lv1,ExceedLevel.Lv2,ExceedLevel.Lv3})
            {
                var card=f.CreateExceeded(a,level);var hash=CollectionDisplay.DefinitionHash(card);
                Assert.AreEqual(1,f.FusionCards.Count(c=>CollectionDisplay.DefinitionHash(c)==hash));
                Assert.AreEqual(level==ExceedLevel.Lv3?0:1,f.CollectionCards.Count(c=>CollectionDisplay.DefinitionHash(c)==hash));
                var portable=Olca.Core.Logic.Dungeon.PortableCardDefinition.Capture("bomb/"+level,card);
                Assert.AreEqual(hash,CollectionDisplay.DefinitionHash(portable.Restore()));
                var prior=level==ExceedLevel.Lv1?a:f.CreateExceeded(a,(ExceedLevel)((int)level-1));
                Assert.IsTrue(processing.HasExceededDefinition(prior,level));
                Assert.AreEqual(hash,CollectionDisplay.DefinitionHash(processing.CreateExceeded(prior,level)));
                Assert.AreEqual(level!=ExceedLevel.Lv3,definitions.TryResolveOwnedCard(card.Id,level,card.Rarity,card.Name,out var owned,hash));
                if(level!=ExceedLevel.Lv3)
                {
                    Assert.AreEqual(hash,CollectionDisplay.DefinitionHash(owned));
                    Assert.IsFalse(CollectionDisplay.IsKnown(profile,card,f.CollectionCards));
                    Assert.AreEqual("？？？　未入手",CollectionDisplay.CardText(profile,card,f.CollectionCards));
                    var dto=definitions.CaptureKnownCard("bomb-instance-"+level,owned);
                    var restored=(Card)restore.Invoke(definitions,new object[]{dto});
                    Assert.AreNotSame(owned,restored);Assert.AreEqual(hash,CollectionDisplay.DefinitionHash(restored));
                    dto.ValueHash="invalid-definition-hash";
                    var failure=Assert.Throws<TargetInvocationException>(()=>restore.Invoke(definitions,new object[]{dto}));
                    Assert.IsInstanceOf<System.ArgumentException>(failure.InnerException);
                }
            }
            Assert.AreEqual(2,profile.Owned.Single().Count);
            Assert.AreEqual(profileBefore,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Encode(profile));
        }

        [Test]
        public void 超越確定の素材消費と取消は元の二個体を復元する()
        {
            var f=new SimpleCardFactory();var a=f.CreateById("sword");var b=f.CreateById("sword");
            var deck=new Deck(new List<Card>{a,b});var cs=new CustomScreenSystem(deck,exceedSystem:new ExceedSystem(f));
            cs.Open(new Card[0],new MockRandomProvider(0));var preview=cs.PreviewCustomization(new[]{a,b});
            Assert.IsTrue(preview.CanExecute);Assert.AreEqual(2,cs.CurrentHand.Count);
            var result=cs.ExecuteExceed(a,b);Assert.IsTrue(result.IsSuccess);Assert.AreEqual(1,cs.CurrentHand.Count);
            Assert.IsFalse(cs.ExecuteExceed(a,b).IsSuccess);Assert.IsTrue(cs.TryUndoCustomization());
            Assert.AreEqual(2,cs.CurrentHand.Count(c=>c.Id=="sword"&&c.Power==30&&c.ExceedLevel==ExceedLevel.Normal));
            Assert.AreEqual(2,cs.CurrentHand.Distinct().Count());
            Assert.AreEqual(2,deck.GetAllCards().Count);Assert.AreEqual(30,a.Power);
        }
    }

}
