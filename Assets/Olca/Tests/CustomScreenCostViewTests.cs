using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Olca.Core.Domain;
using Olca.Core.Logic.Battle;
using Olca.Presentation.CustomScreen;
using Olca.Presentation.Field;
using Olca.Presentation.Dungeon;
using Olca.Tests.Mocks;
using UnityEngine;
using UnityEngine.UI;

namespace Olca.Tests
{
    public sealed class Japanese509Tests
    {
        private static readonly BindingFlags Fields=BindingFlags.Instance|BindingFlags.NonPublic;
        private static Text Label(GameObject root,string name){var g=new GameObject(name,typeof(RectTransform),typeof(Text));g.transform.SetParent(root.transform,false);var t=g.GetComponent<Text>();t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");return t;}
        private static void PositiveGlyphGaps(Text text,int expectedLines)
        {
            Canvas.ForceUpdateCanvases();using(var g=new TextGenerator()){
                g.Populate(text.text,text.GetGenerationSettings(text.rectTransform.rect.size));Assert.AreEqual(expectedLines,g.lineCount);Assert.GreaterOrEqual(g.characterCountVisible,text.text.Length,"末尾まで表示する");var boxes=new List<Rect>();
                for(int v=0;v+3<g.verts.Count;v+=4){var quad=g.verts.Skip(v).Take(4).Select(x=>x.position).ToArray();var box=Rect.MinMaxRect(quad.Min(x=>x.x),quad.Min(x=>x.y),quad.Max(x=>x.x),quad.Max(x=>x.y));if(box.width>.01f&&box.height>.01f)boxes.Add(box);}
                var rows=new List<List<Rect>>();foreach(var box in boxes.OrderByDescending(b=>b.center.y)){if(rows.Count==0||rows.Last()[0].center.y-box.center.y>text.fontSize*.65f)rows.Add(new List<Rect>());rows.Last().Add(box);}Assert.AreEqual(expectedLines,rows.Count);for(int row=1;row<rows.Count;row++)Assert.Greater(rows[row-1].Min(b=>b.yMin)-rows[row].Max(b=>b.yMax),1f,"隣接行の実字形に隙間を保つ");
            }
        }
        [TestCase(1920)] [TestCase(1440)]
        public void 資源報酬509の三行を字形接触させず全文表示する(int width)
        {
            var root=new GameObject("ResourceGlyph509",typeof(RectTransform));try{
                ((RectTransform)root.transform).sizeDelta=new Vector2(width,1080);var factory=new Olca.Presentation.Management.GameplayPanelFactory(root.transform,Resources.Load<Font>("OlcaUI/MenuText"),null);factory.Reward(true,out var message,out _,true);message.text="通貨報酬: 20\n所持: 0（攻略中のみ）\n評価: 優 / 撃破タイム: 00:03.28";Assert.AreEqual(1f,message.lineSpacing);PositiveGlyphGaps(message,3);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920)] [TestCase(1440)]
        public void 外界509の共通案内は五行で全文と行間を保ちミニマップへ重ならない(int width)
        {
            var root=new GameObject("OutsideGlyph509",typeof(RectTransform));var resources=new Olca.Unity.ResourceManager();try{
                ((RectTransform)root.transform).sizeDelta=new Vector2(width,1080);var panel=Olca.Presentation.Exploration.OutsideExplorationView.Create(root.transform,Resources.Load<Font>("OlcaUI/MenuText"),resources);var text=panel.GetComponentsInChildren<Text>(true).Single(t=>t.name=="OutsideMovementGuide");string original="移動 左: LeftArrow/A 右: RightArrow/D / 固有攻撃: Z\nジャンプ: Space / ダッシュ: LeftShift/RightShift\n調べる/話す: Enter / カムイホイール: Tab";text.text=Olca.Presentation.Exploration.OutsideExplorationView.FormatTraversalGuide(original,true,true,true,true,1);Assert.AreEqual(original,Olca.Presentation.Exploration.OutsideExplorationView.FormatTraversalGuide(original,false,false,false,false,0));Assert.AreEqual("",Olca.Presentation.Exploration.OutsideExplorationView.FormatTraversalGuide("",true,true,true,true,1));foreach(var word in new[]{"方向保持で滑る","ジャンプで蹴る","二段ジャンプ","空中で押し直し","回復の左","落下復帰の穴","さらに左","呼吸0で復帰","ダッシュ待ち: 0.1s"})StringAssert.Contains(word,text.text);Assert.AreEqual(1.3f,text.lineSpacing);PositiveGlyphGaps(text,5);typeof(Olca.Presentation.Exploration.OutsideExplorationView).GetMethod("CreateMiniMap",Fields).Invoke(panel.GetComponent<Olca.Presentation.Exploration.OutsideExplorationView>(),null);var map=(RectTransform)panel.transform.Find("OutsideMiniMap");Assert.Greater(text.rectTransform.anchoredPosition.y-text.rectTransform.rect.height/2-(map.anchoredPosition.y+map.rect.height/2),1f);var ruins=(RectTransform)panel.transform.Find("OutsideRuinsPreview");Assert.Greater(-ruins.anchoredPosition.y-ruins.rect.height/2-(-map.anchoredPosition.y+map.rect.height/2),1f);
            }finally{Object.DestroyImmediate(root);resources.Dispose();}
        }
        [TestCase(false)] [TestCase(true)]
        public void 資源報酬509の原文は明示指定だけに限定しボタンと情報欄を保持する(bool natural)
        {
            var root=new GameObject("Resource509",typeof(RectTransform));try{
                var original=Resources.Load<Font>("OlcaUI/MenuText");var factory=new Olca.Presentation.Management.GameplayPanelFactory(root.transform,original,null);var panel=factory.Reward(true,out var message,out var receive,natural);Assert.AreEqual(natural?"受け取る":"ウケトル",receive.GetComponentInChildren<Text>(true).text);Assert.AreEqual(3,panel.GetComponentsInChildren<Button>(true).Length);Assert.AreEqual("CurrencyRewardText",message.name);if(natural)Assert.AreSame(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),message.font);Assert.AreEqual(new Vector2(1280,320),message.rectTransform.sizeDelta);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920)] [TestCase(1440)]
        public void ダンジョン509は階と枚数だけ原文にしHPとダッシュの書体を保持する(int width)
        {
            var root=new GameObject("Dungeon509",typeof(RectTransform));try{
                ((RectTransform)root.transform).sizeDelta=new Vector2(width,1080);var view=root.AddComponent<DungeonHudView>();
                var hp=Label(root,"HP");var floor=Label(root,"Floor");var deck=Label(root,"Deck");var dash=Label(root,"Dash");
                foreach(var pair in new[]{("hpText",hp),("progressText",floor),("deckCountText",deck),("dashStateText",dash)})typeof(DungeonHudView).GetField(pair.Item1,Fields).SetValue(view,pair.Item2);
                var original=hp.font;var font=Resources.Load<Font>("OlcaUI/LINESeedJP-Bold");Assert.NotNull(font);view.ConfigureNaturalLabels(font);
                var data=new DungeonHudData(90,100,2,40,false,false,30,3,2);view.Refresh(data);view.Refresh(data);
                Assert.AreEqual("2階  2 / 40",floor.text);Assert.AreEqual("デッキ: 30枚\n獲得: 3枚",deck.text);Assert.AreSame(font,floor.font);Assert.AreSame(font,deck.font);Assert.AreSame(original,hp.font);Assert.AreSame(original,dash.font);Assert.AreEqual("HP: 90 / 100",hp.text);Assert.AreEqual("READY",dash.text);
                foreach(char c in "階獲得枚")Assert.IsTrue(font.HasCharacter(c));
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(false)] [TestCase(true)]
        public async System.Threading.Tasks.Task 報酬509は原文の見出しと時間を反復表示し最初の確定だけを受理する(bool skip)
        {
            var root=new GameObject("Reward509",typeof(RectTransform));try{
                ((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);var heading=Label(root,"TitleText");heading.text="カードを1枚獲得";
                var view=root.AddComponent<CardSelectionView>();typeof(CardSelectionView).GetField("containerRoot",Fields).SetValue(view,root);typeof(CardSelectionView).GetField("deckCountText",Fields).SetValue(view,Label(root,"Deck"));typeof(CardSelectionView).GetField("cardItems",Fields).SetValue(view,new CardSelectionItemView[0]);view.ConfigurePresentation(heading.font,null,true);
                var card=new Card("reward509","確認の剣ABC",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,30,"確認します。ひらがなABC12!?");
                for(int repeat=0;repeat<2;repeat++){
                    var task=view.ShowAsync(new[]{card},30,battleLogicalFrames:61).AsTask();Assert.AreEqual("カードを1枚獲得",heading.text);Assert.AreEqual("撃破タイム: 00:01.01",root.transform.Find("BattleTimeText").GetComponent<Text>().text);var button=root.GetComponentInChildren<Button>(true);Assert.AreEqual("受け取らずに進む",button.GetComponentInChildren<Text>(true).text);
                    Olca.Unity.GameplayPause.SetPaused(true);button.onClick.Invoke();Assert.IsFalse(task.IsCompleted);Olca.Unity.GameplayPause.SetPaused(false);Olca.Unity.GameplayPause.UpdateInputBarrier(false);Olca.Unity.GameplayPause.AdvanceLogicalFrame();Olca.Unity.GameplayPause.AdvanceLogicalFrame();
                    if(skip)button.onClick.Invoke();typeof(CardSelectionView).GetMethod("OnItemClicked",Fields).Invoke(view,new object[]{card});button.onClick.Invoke();Assert.AreSame(skip?null:card,await task);Assert.IsFalse(root.activeSelf);Assert.AreEqual(1,root.GetComponentsInChildren<Button>(true).Length);
                }
            }finally{Object.DestroyImmediate(root);Olca.Unity.GameplayPause.SetPaused(false);Olca.Unity.GameplayPause.UpdateInputBarrier(false);Olca.Unity.GameplayPause.AdvanceLogicalFrame();Olca.Unity.GameplayPause.AdvanceLogicalFrame();}
        }
        [TestCase(false)] [TestCase(true)]
        public void 報酬509のカード名と説明は明示指定だけ原文を保持する(bool natural)
        {
            var root=new GameObject("Card509",typeof(RectTransform));try{
                var name=Label(root,"Name");var desc=Label(root,"Description");var view=root.AddComponent<CardSelectionItemView>();typeof(CardSelectionItemView).GetField("cardNameText",Fields).SetValue(view,name);typeof(CardSelectionItemView).GetField("cardDescText",Fields).SetValue(view,desc);
                var card=new Card("reward509","確認の剣ABC",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,30,"確認します。ひらがなABC12!?");view.ConfigurePresentation(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),null,natural);view.Setup(card);view.Setup(card);
                string n=CustomDisplay.CardDisplayName(card),d=CustomDisplay.CardDisplayDescription(card);Assert.AreEqual(natural?n:CustomDisplay.Katakana(n),name.text);Assert.AreEqual(natural?d:CustomDisplay.Katakana(d),desc.text);Assert.AreEqual(1,root.GetComponentsInChildren<ScrollRect>(true).Length);Assert.AreEqual(1,root.GetComponentsInChildren<Image>(true).Count(x=>x.name=="RewardCardIllustration"));Assert.IsFalse(desc.supportRichText);
            }finally{Object.DestroyImmediate(root);}
        }
    }

    public sealed class DepartureJapanese504Tests
    {
        [TestCase(1920)] [TestCase(1440)]
        public void 出撃504は自然な日本語だけを限定適用し選択と無効と戻るを保つ(int width)
        {
            var root=new GameObject("Departure504",typeof(RectTransform));ClearReturnView view=null;
            try{
                ((RectTransform)root.transform).sizeDelta=new Vector2(width,1080);view=root.AddComponent<ClearReturnView>();view.Initialize(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),null,null,null,null);
                int chosen=-1;int closed=0;
                view.RenderDungeonSelection(new[]{"原名：森の試用","未解放の秘密"},new[]{true,false},0,i=>chosen=i,()=>{},()=>closed++,false,null,()=>{},cleared:new[]{true,false},unlockConditions:new[]{"","最初の戦いをクリア"},descriptions:new[]{"地上で予告を避けて反撃する。","隠れた説明"},outsideExploration:()=>{});
                var texts=root.GetComponentsInChildren<Text>();Text Find(string n)=>texts.Single(t=>t.name==n);
                Assert.AreEqual("出撃先を選ぶ",Find("DungeonSelectionTitle").text);Assert.AreEqual("外界探索",Find("OutsideExplorationEntryLabel").text);
                StringAssert.Contains("原名：森の試用",Find("DungeonChoice_0Label").text);StringAssert.Contains("選択中",Find("DungeonChoice_0Label").text);StringAssert.Contains("クリア済み",Find("DungeonChoice_0Label").text);
                StringAssert.Contains("未解放",Find("DungeonChoice_1Label").text);Assert.AreEqual(1f,Find("DungeonChoice_1Label").lineSpacing);
                var lockedText=Find("DungeonChoice_1Label");using(var glyphs=new TextGenerator()){
                    glyphs.Populate(lockedText.text,lockedText.GetGenerationSettings(lockedText.rectTransform.rect.size));Assert.AreEqual(2,glyphs.lineCount);
                    var boxes=new List<Rect>();var vertices=glyphs.verts;
                    for(int v=0;v+3<vertices.Count;v+=4){var quad=vertices.Skip(v).Take(4).Select(x=>x.position).ToArray();var box=Rect.MinMaxRect(quad.Min(x=>x.x),quad.Min(x=>x.y),quad.Max(x=>x.x),quad.Max(x=>x.y));if(box.width>.01f&&box.height>.01f)boxes.Add(box);}
                    float split=(boxes.Min(b=>b.center.y)+boxes.Max(b=>b.center.y))/2;var upper=boxes.Where(b=>b.center.y>split).ToArray();var lower=boxes.Where(b=>b.center.y<=split).ToArray();Assert.IsNotEmpty(upper);Assert.IsNotEmpty(lower);Assert.Greater(upper.Min(b=>b.yMin)-lower.Max(b=>b.yMax),.1f,"解放条件の2行の実グリフを接触させない");
                }StringAssert.DoesNotContain("未解放の秘密",string.Join("\n",texts.Select(t=>t.text)));
                foreach(var t in texts){Assert.AreSame(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),t.font);foreach(char c in t.text.Where(c=>!char.IsWhiteSpace(c)))Assert.IsTrue(t.font.HasCharacter(c),t.name+":"+c);}
                var buttons=root.GetComponentsInChildren<Button>();var first=buttons.Single(b=>b.name=="DungeonChoice_0");var locked=buttons.Single(b=>b.name=="DungeonChoice_1");
                Assert.IsTrue(first.interactable);Assert.IsFalse(locked.interactable);Assert.AreNotEqual("Olca/UI/LiquidGlass",first.image.material.shader.name);Assert.IsNull(first.transform.Find("GlassFocusRing"));
                first.onClick.Invoke();Assert.AreEqual(0,chosen);buttons.Single(b=>b.name=="CancelDungeonSelection").onClick.Invoke();Assert.AreEqual(1,closed);
                Canvas.ForceUpdateCanvases();Assert.IsFalse(Olca.Presentation.Management.ReturnDialogWidgets.Overflows(Find("DungeonSelectionTitle")));
                // 再描画時にガラスの装飾を積み重ねない。
                view.RenderDungeonSelection(new[]{"次"},new[]{true},0,_=>{},()=>{},()=>{},false,"保存できません。再試行してください。",()=>{});
                Assert.AreEqual(0,root.GetComponentsInChildren<Image>().Count(i=>i.name=="LiquidGlassMenuSurface"));StringAssert.Contains("保存できません",root.GetComponentsInChildren<Text>().Single(t=>t.name=="DungeonSelectionHelp").text);
            }finally{if(view!=null)typeof(ClearReturnView).GetMethod("OnDestroy",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Object.DestroyImmediate(root);}
        }
        [Test] public void 出撃費用504は実確認の初期表示と残高再判定を自然な日本語で保ち取消では消費しない()
        {
            var root=new GameObject("DepartureFee504",typeof(RectTransform));ClearReturnView view=null;
            try{
                var font=Resources.Load<Font>("OlcaUI/LINESeedJP-Bold");view=root.AddComponent<ClearReturnView>();view.Initialize(font,null,null,null,null);
                view.RenderDungeonSelection(new[]{"試験の森"},new[]{true},0,_=>{},()=>{},()=>{},false,null,()=>{});
                var inventory=new OutsideInventoryData{Currency=5};var terms=new DepartureTermsData{DungeonId="fee-japanese",DefinitionKey="display-only",Cost=new DepartureCostData{Currency=1},ReturnSettings=new ClearReturnSettings()};var key=terms.Key();int accepted=0,cancelled=0;
                Assert.IsTrue(view.ConfirmDepartureCost(terms,"試験の森",()=>inventory,_=>accepted++,()=>cancelled++,()=>{}));
                var dialog=root.GetComponentInChildren<Olca.Presentation.Management.ConfirmationDialog>(true);Assert.IsNotNull(dialog);
                var status=dialog.GetComponentsInChildren<Text>(true).Single(t=>t.name=="DepartureCostStatus");Assert.AreSame(font,status.font);Assert.AreEqual("出撃時には消費しません",status.text);
                inventory.Currency=0;Assert.IsFalse(dialog.CanConfirm());Assert.AreEqual("費用が不足しています: 通貨 1（所持 0）",status.text);
                inventory.Currency=5;Assert.IsTrue(dialog.CanConfirm());Assert.AreEqual("出撃時には消費しません",status.text);
                dialog.CancelButton.onClick.Invoke();Assert.AreEqual(0,accepted);Assert.AreEqual(1,cancelled);Assert.AreEqual(5,inventory.Currency);Assert.AreEqual(key,terms.Key());
            }finally{if(view!=null)typeof(ClearReturnView).GetMethod("OnDestroy",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Object.DestroyImmediate(root);}
        }
        [TestCase(false)] [TestCase(true)]
        public void 確認504の自然日本語は明示指定だけに適用し既存の見た目を保つ(bool natural)
        {
            var root=new GameObject("Confirm504",typeof(RectTransform));
            try{
                var dialog=Olca.Presentation.Management.ConfirmationDialog.Create(root.transform,Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),new Olca.Presentation.Management.ConfirmationContent{NaturalJapanese=natural,Title="出撃費用の確認",Subject="森の正式名",Message="クリア時の費用: 通貨 0 / アイテムなし\n\nクリア時に報酬とまとめて保存します。\n敗北・撤退では消費しません。",Status="通貨が不足しています。",ConfirmEnabled=false,ConfirmLabel="この費用で出撃",CancelLabel="戻る"});
                var texts=dialog.GetComponentsInChildren<Text>(true);var title=texts.Single(t=>t.name=="ConfirmationTitle");Assert.AreEqual(natural?"出撃費用の確認":CustomDisplay.Katakana("出撃費用の確認"),title.text);
                if(natural)Assert.IsFalse(Olca.Presentation.Management.ReturnDialogWidgets.Overflows(texts.Single(t=>t.name=="ConfirmationMessage")));
                Assert.IsFalse(dialog.ConfirmButton.interactable);Assert.IsTrue(dialog.CancelButton.interactable);Assert.AreNotEqual("Olca/UI/LiquidGlass",dialog.ConfirmButton.image.material.shader.name);
                var widgets=new Olca.Presentation.Management.ReturnDialogWidgets(root.transform,title.font,natural);var status=widgets.Text("Dynamic","通貨が不足しています。",0,0,800,80,25);Assert.AreEqual(natural?"通貨が不足しています。":CustomDisplay.Katakana("通貨が不足しています。"),status.text);
            }finally{Object.DestroyImmediate(root);}
        }
    }
    public sealed class ManagementJapanese505Tests
    {
        [TestCase(1920,0)] [TestCase(1440,0)] [TestCase(1920,1)] [TestCase(1440,1)] [TestCase(1920,2)] [TestCase(1440,2)]
        public void 管理505は帰還交換スタイルの原文と動的状態を保ち保存や選択を行わない(int width,int mode)
        {
            var root=new GameObject("Japanese505",typeof(RectTransform));ClearReturnView view=null;int actions=0;
            try{
                ((RectTransform)root.transform).sizeDelta=new Vector2(width,1080);view=root.AddComponent<ClearReturnView>();view.Initialize(Resources.Load<Font>("OlcaUI/MenuText"),_=>actions++,()=>actions++,()=>actions++,()=>actions++);
                var profile=new ClearReturnProfile{Revision=7,Tokens=0,ExchangeStock=new ExchangeStockData{RoundId="same",Offers=new[]{new ExchangeOfferData{Id="offer",CardId="original-id",Name="原名：回復の剣",Price=3,Limit=ExchangeLimit.Unlimited}}}};
                Text Find(string n)=>root.GetComponentsInChildren<Text>().Single(t=>t.name==n);Button Button(string n)=>root.GetComponentsInChildren<Button>().Single(b=>b.name==n);
                if(mode==0){
                    var flow=new ClearReturnData{RunId="same-run",Stage=ClearReturnStage.Awarded,Outcome=RunReturnOutcome.Cleared,Selected=new int[0],Candidates=new ReturnCardData[0]};
                    view.Render(profile,flow,false,null);Assert.AreEqual("持ち帰り・経験値を反映しました",Find("Title").text);Assert.AreEqual("帰還を確定",Find("ConfirmReturnLabel").text);
                    view.Render(profile,flow,true,"保存できません。再試行してください。");Assert.IsFalse(Button("ConfirmReturn").interactable);Assert.AreEqual("保存できません。再試行してください。",Find("ReturnStatus").text);
                }else if(mode==1){
                    void Render(bool pending,string error)=>view.RenderTokenExchange(profile,"offer",pending,error,_=>actions++,()=>actions++,()=>actions++,()=>actions++,()=>actions++);
                    Render(false,null);Assert.AreEqual("トークン交換所",Find("ExchangeTitle").text);StringAssert.Contains("原名：回復の剣",Find("ExchangeOffer_offerLabel").text);Assert.IsFalse(Button("ConfirmTokenExchange").interactable);
                    profile.Tokens=4;Render(false,null);Assert.IsTrue(Button("ConfirmTokenExchange").interactable);Render(true,"保存中です。操作を停止しています。");Assert.IsFalse(Button("ConfirmTokenExchange").interactable);Assert.AreEqual(4,profile.Tokens);Assert.AreEqual("原名：回復の剣",profile.ExchangeStock.Offers[0].Name);
                }else{
                    var names=new[]{"原名：通常状態","未解放の神依"};view.RenderStyleSelection(names,new[]{true,false},0,_=>actions++,()=>actions++,()=>actions++,false,null,()=>actions++,current:0);
                    Assert.AreEqual("出撃スタイル",Find("StyleSelectionTitle").text);StringAssert.Contains(names[0],Find("StyleChoice_0Label").text);Assert.IsFalse(Button("StyleChoice_1").interactable);Assert.AreEqual("スタイルを保存",Find("ConfirmStyleSelectionLabel").text);
                    view.RenderStyleSelection(names,new[]{true,false},0,_=>actions++,()=>actions++,()=>actions++,true,"保存できません。再試行してください。",()=>actions++,current:0);Assert.IsFalse(Button("ConfirmStyleSelection").interactable);
                }
                Canvas.ForceUpdateCanvases();foreach(var name in mode==0?new[]{"Title","ReturnStatus","ConfirmReturnLabel"}:mode==1?new[]{"ExchangeTitle","ExchangeBalance","ConfirmTokenExchangeLabel"}:new[]{"StyleSelectionTitle","StyleSelectionHelp","ConfirmStyleSelectionLabel"})Assert.IsFalse(Olca.Presentation.Management.ReturnDialogWidgets.Overflows(Find(name)),name);var font=Resources.Load<Font>("OlcaUI/LINESeedJP-Bold");foreach(var text in root.GetComponentsInChildren<Text>()){Assert.AreSame(font,text.font,text.name);foreach(char c in text.text.Where(c=>!char.IsWhiteSpace(c)))Assert.IsTrue(font.HasCharacter(c),text.name+":"+c);}
                Assert.AreEqual(7,profile.Revision);Assert.AreEqual("original-id",profile.ExchangeStock.Offers[0].CardId);Assert.AreEqual(0,actions);
            }finally{if(view!=null)typeof(ClearReturnView).GetMethod("OnDestroy",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Object.DestroyImmediate(root);}
        }
        [Test] public void 外界505のアイテム結果は日本語の再描画でも戻らず数値の書体を変えない()
        {
            var root=new GameObject("Outside505",typeof(RectTransform));var resources=new Olca.Unity.ResourceManager();GameObject panel=null;
            try{panel=Olca.Presentation.Exploration.OutsideExplorationView.Create(root.transform,Resources.Load<Font>("OlcaUI/MenuText"),resources);var view=panel.GetComponent<Olca.Presentation.Exploration.OutsideExplorationView>();var texts=panel.GetComponentsInChildren<Text>(true);var count=texts.Single(t=>t.name=="OutsideItemCount_0");var prior=count.font;
                view.ShowItemFeedback("回復しました。HP +25 / ABC123");var label=texts.Single(t=>t.text=="回復しました。HP +25 / ABC123");panel.SetActive(true);Canvas.ForceUpdateCanvases();Assert.AreEqual("回復しました。HP +25 / ABC123",label.text);view.ShowItemFeedback("毒はありません。");Canvas.ForceUpdateCanvases();Assert.AreEqual("毒はありません。",label.text);Assert.AreSame(prior,count.font);foreach(char c in label.text)Assert.IsTrue(label.font.HasCharacter(c),c.ToString());
            }finally{Object.DestroyImmediate(root);resources.Dispose();}
        }
    }
    public sealed class BarrierImpact449Tests
    {
        private Olca.Unity.GeneratedSpriteAssets.Lease fixtureAssets;
        [SetUp] public void SetUp()=>fixtureAssets=Olca.Unity.GeneratedSpriteAssets.Acquire();
        [TearDown] public void TearDown()=>fixtureAssets?.Dispose();
        private static BattleSystem Battle()=>new BattleSystem(new PlayerCharacter(100,new Olca.Core.Domain.Vector2Int(1,0)),new List<Enemy>{new Enemy("e","e",100,ElementType.None,new Olca.Core.Domain.Vector2Int(3,0))},new Deck());
        private SpriteRenderer Body(GameObject go){var body=go.AddComponent<SpriteRenderer>();body.sprite=Resources.LoadAll<Sprite>("OlcaCharacterMotion/trial_bomb_throw").FirstOrDefault();if(body.sprite==null)body.sprite=Olca.Presentation.Effects.DefensiveFieldVisual.GetSprite(Olca.Presentation.Effects.DefensiveFieldKind.Barrier,fixtureAssets);return body;}
        [TestCase(5,false,10)][TestCase(30,true,0)]
        public void 防御449は吸収後の確定耐久で破壊を区別しHPを変えない(int damage,bool broken,int remaining)
        {
            var root=new GameObject("BarrierImpact");using(var visual=new Olca.Presentation.Effects.BattleBarrierImpactVisual())try{
                var body=Body(root);var b=Battle();b.Player.SetBarrier(15);b.Player.OnCombatFeedback+=f=>{if(f.Kind==CombatFeedbackKind.BarrierDamage)visual.Notify(b);};b.Player.TakeDamage(damage);
                visual.Render(body,b);Assert.IsTrue(visual.IsVisible);Assert.AreEqual(broken,visual.IsBroken);Assert.AreEqual(100,b.Player.CurrentHp);Assert.AreEqual(remaining,b.Player.BarrierHp);
                var pieces=root.GetComponentsInChildren<SpriteRenderer>();Assert.AreEqual(1,pieces.Length,"外周は本体の変形や子階層を変更しない");Assert.AreEqual(Vector3.one,body.transform.localScale);
                for(int n=0;n<18;n++)b.TickFrame(17);visual.Render(body,b);Assert.IsFalse(visual.IsVisible);Assert.AreEqual(100,b.Player.CurrentHp);
            }finally{Object.DestroyImmediate(root);}
        }
        [Test] public void 防御449はカスタムとポーズで破片位置と寿命を保ち解除後に消える()
        {
            var root=new GameObject("BarrierPause");using(var v=new Olca.Presentation.Effects.BattleBarrierImpactVisual())try{
                var body=Body(root);var b=Battle();b.Player.SetBarrier(15);b.Player.TakeDamage(30);v.Notify(b);v.Render(body,b);
                b.CustomGauge.SetGauge(100);b.CustomScreen.Commands.Execute(new CustomScreenCommand(CustomCommandKind.Open),new MockRandomProvider());Assert.IsTrue(b.CustomScreen.IsOpen);
                for(int n=0;n<30;n++){b.TickFrame(17);v.Render(body,b);}Assert.AreEqual(0,b.LogicalFrame);Assert.IsTrue(v.IsVisible);
                b.CustomScreen.Close();b.Pause(BattlePauseReason.User);for(int n=0;n<30;n++){b.TickFrame(17);v.Render(body,b);}Assert.AreEqual(0,b.LogicalFrame);Assert.IsTrue(v.IsVisible);b.Resume(BattlePauseReason.User);
                for(int n=0;n<17;n++)b.TickFrame(17);v.Render(body,b);Assert.IsTrue(v.IsVisible);b.TickFrame(17);v.Render(body,b);Assert.IsFalse(v.IsVisible);
            }finally{Object.DestroyImmediate(root);}
        }
        [Test] public void 防御449は移動中の瞬間非表示で破壊通知を失わず到着後の残り期間だけ表示する()
        {
            var root=new GameObject("BarrierMoving");using(var v=new Olca.Presentation.Effects.BattleBarrierImpactVisual())try{
                var body=Body(root);var b=Battle();b.Player.SetBarrier(15);b.Player.TakeDamage(30);body.forceRenderingOff=true;v.Notify(b);v.Render(body,b);Assert.IsFalse(v.IsVisible);Assert.IsTrue(v.IsBroken);
                for(int n=0;n<4;n++)b.TickFrame(17);body.forceRenderingOff=false;v.Render(body,b);Assert.IsTrue(v.IsVisible);Assert.IsTrue(v.IsBroken);Assert.AreEqual(100,b.Player.CurrentHp);
                for(int n=0;n<14;n++)b.TickFrame(17);v.Render(body,b);Assert.IsFalse(v.IsVisible);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(0)][TestCase(1)][TestCase(2)]
        public void 防御449は終了と別セッションと明示クリアへ残さない(int boundary)
        {
            var root=new GameObject("BarrierBoundary");using(var v=new Olca.Presentation.Effects.BattleBarrierImpactVisual())try{
                var body=Body(root);var b=Battle();v.Notify(b);v.Render(body,b);Assert.IsTrue(v.IsVisible);
                if(boundary==0)b.Player.TakeDamage(1000);else if(boundary==1)b=Battle();else v.Clear();v.Render(body,b);Assert.IsFalse(v.IsVisible);
            }finally{Object.DestroyImmediate(root);}
        }
        [Test] public void 防御449は被弾と回復では生成せず実Viewの吸収通知だけで表示する()
        {
            var root=new GameObject("BarrierView");try{
                var body=Body(root);var view=root.AddComponent<GameFieldView>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;var type=view.GetType();var b=Battle();type.GetField("playerSprite",flags).SetValue(view,body);type.GetField("currentBattle",flags).SetValue(view,b);type.GetMethod("BindPlayerDamage",flags).Invoke(view,new object[]{b.Player});
                b.Player.TakeDamage(1);Assert.IsNull(type.GetField("barrierImpact",flags).GetValue(view));b.Player.SetBarrier(15);b.Player.TakeDamage(30);
                var v=(Olca.Presentation.Effects.BattleBarrierImpactVisual)type.GetField("barrierImpact",flags).GetValue(view);Assert.IsNotNull(v);v.Render(body,b);Assert.IsTrue(v.IsVisible);Assert.IsTrue(v.IsBroken);Assert.AreEqual(99,b.Player.CurrentHp);
                type.GetMethod("OnDisable",flags).Invoke(view,null);Assert.IsFalse(v.IsVisible);
            }finally{Object.DestroyImmediate(root);}
        }
    }
    public sealed class DashContactCue448Tests
    {
        private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        private static BattleSystem Battle(bool dash,int effect,int value,bool apply=true)
        {
            var b=new BattleSystem(new PlayerCharacter(100,new Olca.Core.Domain.Vector2Int(1,0)),new List<Enemy>{
                new Enemy("front","前衛",50,ElementType.None,new Olca.Core.Domain.Vector2Int(3,0)),
                new Enemy("rear","後衛",60,ElementType.None,new Olca.Core.Domain.Vector2Int(4,0))},new Deck());
            b.StartEffects.Configure(dash,effect<0?(int?)null:effect,effect<0?(int?)null:value);
            if(apply)b.StartEffects.Complete();return b;
        }
        private static Olca.Presentation.Battle.BattleView Bind(GameObject root,BattleSystem b)
        {
            var view=root.GetComponent<Olca.Presentation.Battle.BattleView>()??root.AddComponent<Olca.Presentation.Battle.BattleView>();
            view.GetType().GetField("battleSystem",Flags).SetValue(view,b);Refresh(view);return view;
        }
        private static void Refresh(Olca.Presentation.Battle.BattleView view)=>view.GetType().GetMethod("RefreshDashContactCue",Flags).Invoke(view,null);
        [TestCase(false,-1,0)][TestCase(true,-1,0)][TestCase(true,0,0)]
        [TestCase(true,1,18)][TestCase(true,2,0)][TestCase(true,3,7)]
        public void 接敵448の初撃表示は通常と無効果と別効果には出ない(bool dash,int effect,int value)
        {
            var root=new GameObject("ContactCueNegative",typeof(RectTransform));try{
                var b=Battle(dash,effect,value);int hp=b.Player.CurrentHp;var enemies=b.Enemies.Select(x=>x.CurrentHp).ToArray();Bind(root,b);
                Assert.IsNull(root.transform.Find("DashContactCue448"));Assert.AreEqual(hp,b.Player.CurrentHp);CollectionAssert.AreEqual(enemies,b.Enemies.Select(x=>x.CurrentHp));Assert.AreEqual(0,b.LogicalFrame);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1440f)][TestCase(1920f)]
        public void 接敵448はカスタムとポーズで停止し初撃とカードを混ぜず36論理フレームで消える(float width)
        {
            var root=new GameObject("ContactCueViewport",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,1080);
            try{
                var b=Battle(true,0,15);var view=Bind(root,b);var panel=root.transform.Find("DashContactCue448");var label=panel.GetComponentInChildren<Text>();
                Assert.IsTrue(panel.gameObject.activeSelf);StringAssert.Contains("ダッシュ",label.text);StringAssert.Contains("カードとはベツ",label.text);
                Assert.AreSame(Resources.Load<Font>("OlcaUI/MenuText"),label.font);Assert.IsFalse(label.raycastTarget);Assert.IsFalse(panel.GetComponent<Image>().raycastTarget);
                Canvas.ForceUpdateCanvases();Assert.LessOrEqual(label.preferredWidth,label.rectTransform.rect.width);Assert.LessOrEqual(label.preferredHeight,label.rectTransform.rect.height);
                var rect=(RectTransform)panel;Assert.LessOrEqual(rect.rect.width,width*.5f);var color=label.color;
                b.CustomGauge.SetGauge(100);b.CustomScreen.Commands.Execute(new CustomScreenCommand(CustomCommandKind.Open),new MockRandomProvider());Assert.IsTrue(b.CustomScreen.IsOpen);
                for(int n=0;n<40;n++){b.TickFrame(17);Refresh(view);}Assert.AreEqual(0,b.LogicalFrame);Assert.AreEqual(color,label.color);Assert.IsTrue(panel.gameObject.activeSelf);
                b.CustomScreen.Close();b.Pause(BattlePauseReason.User);for(int n=0;n<40;n++){b.TickFrame(17);Refresh(view);}Assert.AreEqual(0,b.LogicalFrame);Assert.AreEqual(color,label.color);b.Resume(BattlePauseReason.User);
                for(int n=0;n<35;n++)b.TickFrame(17);Refresh(view);Assert.AreEqual(35,b.LogicalFrame);Assert.IsTrue(panel.gameObject.activeSelf);
                b.TickFrame(17);Refresh(view);Assert.AreEqual(36,b.LogicalFrame);Assert.IsFalse(panel.gameObject.activeSelf);
                Assert.AreEqual(100,b.Player.CurrentHp);CollectionAssert.AreEqual(new[]{35,45},b.Enemies.Select(x=>x.CurrentHp));Assert.IsFalse(b.StartEffects.Complete());
            }finally{Object.DestroyImmediate(root);}
        }
        [Test] public void 接敵448は初撃の適用前に表示しない()
        {
            var root=new GameObject("ContactBeforeApply",typeof(RectTransform));try{var b=Battle(true,0,15,false);var v=Bind(root,b);Assert.IsNull(root.transform.Find("DashContactCue448"));b.StartEffects.Complete();Refresh(v);Assert.IsTrue(root.transform.Find("DashContactCue448").gameObject.activeSelf);}finally{Object.DestroyImmediate(root);}
        }
        [Test] public void 接敵448は無効化とセッション終了で消え通常戦闘へ残らない()
        {
            var root=new GameObject("ContactCueLifetime",typeof(RectTransform));try{var dash=Battle(true,0,15);var view=Bind(root,dash);var panel=root.transform.Find("DashContactCue448");Assert.IsTrue(panel.gameObject.activeSelf);
                // 裸のEditMode componentにはPlayのlifecycle通知がないため、実コールバックを明示して検査する。
                root.SetActive(false);view.GetType().GetMethod("OnDisable",Flags).Invoke(view,null);Assert.IsFalse(panel.gameObject.activeSelf);Refresh(view);Assert.IsFalse(panel.gameObject.activeSelf);root.SetActive(true);Refresh(view);Assert.IsTrue(panel.gameObject.activeSelf);
                view.ReleaseSessionPresentation();Assert.IsFalse(panel.gameObject.activeSelf);Bind(root,Battle(false,-1,0));Assert.IsFalse(panel.gameObject.activeSelf);Assert.AreEqual(0,dash.LogicalFrame);CollectionAssert.AreEqual(new[]{35,45},dash.Enemies.Select(x=>x.CurrentHp));
            }finally{Object.DestroyImmediate(root);}
        }
    }
    public class CustomScreenCostViewTests
    {
        [TestCase(false)][TestCase(true)]
        public void 射程427は再接続で旧要求を消し古い画面の終了から新戦闘を保護する(bool disableOnly)
        {
            var root=new GameObject("RangeOwnerBoundary",typeof(RectTransform));
            try{
                var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                BattleSystem Battle(){var c=Create("bomb",CardSeries.Bomb);var b=new BattleSystem(new PlayerCharacter(100,new Olca.Core.Domain.Vector2Int(0,0)),new List<Enemy>{new Enemy("e","e",100,ElementType.None,new Olca.Core.Domain.Vector2Int(4,0))},new Deck(new List<Card>{c}));b.CardUsage.EnqueueCards(new List<Card>{c});return b;}
                var a=Battle();var b=Battle();var gridObject=new GameObject("Grid");gridObject.transform.SetParent(root.transform,false);var grid=gridObject.AddComponent<Olca.Presentation.Field.WorldBattleGridView>();grid.GetType().GetMethod("Awake",flags).Invoke(grid,null);
                Olca.Presentation.Battle.BattleView View(string name,BattleSystem battle){var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(root.transform,false);var view=go.AddComponent<Olca.Presentation.Battle.BattleView>();view.GetType().GetField("battleSystem",flags).SetValue(view,battle);view.GetType().GetField("rangeGuideGrid",flags).SetValue(view,grid);view.GetType().GetMethod("RefreshNextCard",flags).Invoke(view,null);go.GetComponentsInChildren<Button>(true).Single(x=>x.name=="CardRangeGuide").onClick.Invoke();return view;}
                grid.Show(a.Field,0);grid.BindTelegraphs(a);var oldView=View("OldView",a);Assert.IsTrue(grid.transform.Find("PlayerCardRange_3").gameObject.activeSelf);
                grid.Show(b.Field,0);grid.BindTelegraphs(b);Assert.IsTrue(grid.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("PlayerCardRange_")).All(t=>!t.gameObject.activeSelf),"別戦闘に旧ON要求を持ち込まない");
                var newView=View("NewView",b);Assert.IsTrue(grid.transform.Find("PlayerCardRange_3").gameObject.activeSelf);
                if(disableOnly)oldView.GetType().GetMethod("OnDisable",flags).Invoke(oldView,null);else oldView.ReleaseSessionPresentation();Assert.IsTrue(grid.transform.Find("PlayerCardRange_3").gameObject.activeSelf,"旧画面の終了または無効化で新ガイドを消さない");
                Assert.IsFalse(grid.SetCardPreviewRequested(a,false));Assert.IsFalse(grid.SetCardPreviewRequested(a,true));Assert.IsTrue(grid.transform.Find("PlayerCardRange_3").gameObject.activeSelf);
                grid.BindTelegraphs(b);Assert.IsTrue(grid.transform.Find("PlayerCardRange_3").gameObject.activeSelf,"同一戦闘の再bindは維持");
                newView.ReleaseSessionPresentation();Assert.IsFalse(grid.transform.Find("PlayerCardRange_3").gameObject.activeSelf,"所有する現画面の終了は消去");
                Assert.AreEqual(1,a.CardUsage.RemainingCount);Assert.AreEqual(1,b.CardUsage.RemainingCount);Assert.AreEqual(0,a.LogicalFrame);Assert.AreEqual(0,b.LogicalFrame);
            }finally{Object.DestroyImmediate(root);}
        }

        [Test]
        public void 射程425の確認ボタンは通常キューを消費せず閉じると床目印を消す()
        {
            var root=new GameObject("RangeFixture",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);
            var card=Create("bomb",CardSeries.Bomb);var player=new PlayerCharacter(100,new Olca.Core.Domain.Vector2Int(0,0));
            var battle=new BattleSystem(player,new List<Enemy>{new Enemy("e","e",100,ElementType.None,new Olca.Core.Domain.Vector2Int(4,0))},new Deck(new List<Card>{card}));battle.CardUsage.EnqueueCards(new List<Card>{card});
            try{
                var gridObj=new GameObject("Grid",typeof(Olca.Presentation.Field.WorldBattleGridView));gridObj.transform.SetParent(root.transform,false);var grid=gridObj.GetComponent<Olca.Presentation.Field.WorldBattleGridView>();typeof(Olca.Presentation.Field.WorldBattleGridView).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(grid,null);grid.Show(battle.Field,0);grid.BindTelegraphs(battle);
                var view=root.AddComponent<Olca.Presentation.Battle.BattleView>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;var type=view.GetType();type.GetField("battleSystem",flags).SetValue(view,battle);type.GetField("rangeGuideGrid",flags).SetValue(view,grid);
                var refresh=type.GetMethod("RefreshNextCard",flags);refresh.Invoke(view,null);
                var button=root.GetComponentsInChildren<Button>(true).Single(x=>x.name=="CardRangeGuide");Assert.IsTrue(button.gameObject.activeSelf);Assert.AreEqual(Color.white,button.GetComponentInChildren<Text>().color);
                Assert.IsNull(grid.transform.Find("PlayerCardRange_3"));button.onClick.Invoke();
                StringAssert.Contains("チャクダン3マスサキ",button.GetComponentInChildren<Text>().text);Assert.IsTrue(grid.transform.Find("PlayerCardRange_3").gameObject.activeSelf);Assert.IsTrue(grid.transform.Find("PlayerCardRange_3/Landing").gameObject.activeSelf);Assert.IsFalse(grid.transform.Find("PlayerCardRange_1").gameObject.activeSelf);
                Assert.AreSame(card,battle.CardUsage.CurrentCard);Assert.AreEqual(1,battle.CardUsage.RemainingCount);Assert.AreEqual(0,battle.LogicalFrame);
                button.onClick.Invoke();Assert.IsFalse(grid.transform.Find("PlayerCardRange_3").gameObject.activeSelf);
                button.onClick.Invoke();view.SetCustomInspectionHidden(true);refresh.Invoke(view,null);Assert.IsFalse(grid.transform.Find("PlayerCardRange_3").gameObject.activeSelf);Assert.IsFalse(button.gameObject.activeSelf);
            }finally{Object.DestroyImmediate(root);}
        }

        [TestCase(1440f)][TestCase(1920f)]
        public void 射程517は開いたまま穴の条件を案内し復旧と開閉でも消費しない(float width)
        {
            var root=new GameObject("BombHoleGuide",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,1080);
            var card=Create("bomb",CardSeries.Bomb);var player=new PlayerCharacter(100,new Olca.Core.Domain.Vector2Int(0,0));var enemy=new Enemy("e","e",100,ElementType.None,new Olca.Core.Domain.Vector2Int(4,0));
            var battle=new BattleSystem(player,new List<Enemy>{enemy},new Deck(new List<Card>{card}));battle.CardUsage.EnqueueCards(new List<Card>{card});
            try{
                var flags=BindingFlags.Instance|BindingFlags.NonPublic;var gridObj=new GameObject("Grid",typeof(Olca.Presentation.Field.WorldBattleGridView));gridObj.transform.SetParent(root.transform,false);var grid=gridObj.GetComponent<Olca.Presentation.Field.WorldBattleGridView>();grid.GetType().GetMethod("Awake",flags).Invoke(grid,null);grid.Show(battle.Field,0);grid.BindTelegraphs(battle);
                var view=root.AddComponent<Olca.Presentation.Battle.BattleView>();var type=view.GetType();type.GetField("battleSystem",flags).SetValue(view,battle);type.GetField("rangeGuideGrid",flags).SetValue(view,grid);var refresh=type.GetMethod("RefreshNextCard",flags);refresh.Invoke(view,null);
                var button=root.GetComponentsInChildren<Button>(true).Single(x=>x.name=="CardRangeGuide");var label=root.GetComponentsInChildren<Text>(true).Single(x=>x.name=="NextBattleCardLabel");var tile=new Olca.Core.Domain.Vector2Int(3,0);button.onClick.Invoke();var marker=grid.transform.Find("PlayerCardRange_3/Landing").gameObject;
                Assert.IsTrue(marker.activeInHierarchy);StringAssert.DoesNotContain("チャクダンサキはアナ",label.text);
                battle.Field.ChangePanelType(tile,Olca.Core.Domain.PanelType.Hole);refresh.Invoke(view,null);Assert.IsFalse(marker.activeInHierarchy);StringAssert.Contains("（イマのチャクダンサキはアナ）",label.text);StringAssert.DoesNotContain("バンメンガイ",label.text);
                battle.Field.ChangePanelType(tile,Olca.Core.Domain.PanelType.Normal);refresh.Invoke(view,null);Assert.IsTrue(marker.activeInHierarchy);StringAssert.DoesNotContain("チャクダンサキはアナ",label.text);
                player.MoveTo(new Olca.Core.Domain.Vector2Int(3,0));refresh.Invoke(view,null);StringAssert.Contains("（チャクダンはバンメンガイ）",label.text);StringAssert.DoesNotContain("チャクダンサキはアナ",label.text);Assert.IsFalse(marker.activeInHierarchy);
                player.MoveTo(new Olca.Core.Domain.Vector2Int(0,0));battle.Field.ChangePanelType(tile,Olca.Core.Domain.PanelType.Hole);refresh.Invoke(view,null);button.onClick.Invoke();StringAssert.DoesNotContain("チャクダンサキはアナ",label.text);Assert.IsFalse(marker.activeInHierarchy);button.onClick.Invoke();StringAssert.Contains("チャクダンサキはアナ",label.text);
                Assert.AreSame(card,battle.CardUsage.CurrentCard);Assert.AreEqual(1,battle.CardUsage.RemainingCount);Assert.AreEqual(0,battle.LogicalFrame);Assert.AreEqual(100,player.CurrentHp);Assert.AreEqual(100,enemy.CurrentHp);
            }finally{Object.DestroyImmediate(root);}
        }

        [TestCase("sword",0,1,-1)][TestCase("sword",4,5,-1)][TestCase("sword",5,-1,-1)]
        [TestCase("bomb",0,2,3)][TestCase("bomb",2,4,5)][TestCase("bomb",3,-1,6)][TestCase("bomb",5,-1,8)]
        public void 射程425の目安は通常対象規則と盤面外着弾に従い消費しない(string id,int source,int firstTile,int landingX)
        {
            var card=Create(id,id=="bomb"?CardSeries.Bomb:CardSeries.Sword);
            var player=new PlayerCharacter(100,new Olca.Core.Domain.Vector2Int(source,0));
            var enemy=new Enemy("e","e",100,ElementType.None,new Olca.Core.Domain.Vector2Int(4,0));
            var battle=new BattleSystem(player,new List<Enemy>{enemy},new Deck(new List<Card>{card}));battle.CardUsage.EnqueueCards(new List<Card>{card});
            int notices=0;battle.CardUsage.OnCardUsed+=_=>notices++;
            for(int i=0;i<3;i++){
                Assert.IsTrue(battle.CardUsage.TryPreviewCurrentCard(out var tiles,out var landing));
                Assert.AreEqual(landingX<0?(int?)null:landingX,landing?.X);
                Assert.AreEqual(firstTile<0?0:id=="bomb"&&source==0?3:id=="bomb"?2:1,tiles.Count);
                if(firstTile>=0)Assert.IsTrue(tiles.Any(t=>t.X==firstTile));
            }
            Assert.AreSame(card,battle.CardUsage.CurrentCard);Assert.AreEqual(1,battle.CardUsage.RemainingCount);Assert.AreEqual(0,notices);Assert.AreEqual(100,player.CurrentHp);Assert.AreEqual(100,enemy.CurrentHp);Assert.AreEqual(0,battle.LogicalFrame);
        }

        [TestCase(0, false)][TestCase(1, false)][TestCase(1, true)]
        public void 戦闘の空キュー案内は未使用の山札または手札がある場合だけカスタム選択へ誘導する(int count, bool drawHand)
        {
            var root=new GameObject("EmptyBattleCards",typeof(RectTransform));
            var card=Create("sword",CardSeries.Sword);
            var deck=new Deck(Enumerable.Range(0,count).Select(_=>card).ToList());
            var player=new PlayerCharacter(100,new Olca.Core.Domain.Vector2Int(0,0));
            var battle=new BattleSystem(player,new List<Enemy>{new Enemy("e","e",50,ElementType.None,new Olca.Core.Domain.Vector2Int(4,0))},deck);
            try {
                if(drawHand){battle.CustomScreen.Open(new List<Card>(),new MockRandomProvider());battle.CustomScreen.Close();}
                var view=root.AddComponent<Olca.Presentation.Battle.BattleView>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                typeof(Olca.Presentation.Battle.BattleView).GetField("battleSystem",flags).SetValue(view,battle);
                var refresh=typeof(Olca.Presentation.Battle.BattleView).GetMethod("RefreshNextCard",flags);
                var remaining=deck.RemainingCount;var hand=battle.CustomScreen.CurrentHand.ToArray();var frame=battle.LogicalFrame;
                refresh.Invoke(view,null);
                var label=root.GetComponentsInChildren<Text>(true).Single(x=>x.name=="NextBattleCardLabel");
                battle.CustomGauge.SetGaugeMs(CustomGaugeSystem.MAX_GAUGE_MS - 1);
                refresh.Invoke(view,null);
                if (count == 0)
                    Assert.AreEqual("カードを使い切りました\n固有攻撃・移動で戦う", label.text);
                else
                    Assert.AreEqual("カードなし / 固有攻撃・移動\nゲージ満タンでカード選択", label.text);
                battle.CustomGauge.SetGaugeMs(CustomGaugeSystem.MAX_GAUGE_MS);
                refresh.Invoke(view,null);
                if (count == 0)
                    Assert.AreEqual("カードを使い切りました\n固有攻撃・移動で戦う", label.text);
                else
                    Assert.AreEqual("カードなし  /  カスタムでセンタク", label.text);
                // 空の表示確認でドローや使用・時間進行を起こさない。山札0でも手札はまだ使える。
                Assert.AreEqual(remaining,deck.RemainingCount);CollectionAssert.AreEqual(hand,battle.CustomScreen.CurrentHand);
                Assert.AreEqual(0,battle.CardUsage.RemainingCount);Assert.AreEqual(frame,battle.LogicalFrame);Assert.AreEqual(100,player.CurrentHp);
                if(drawHand){Assert.AreEqual(0,remaining);Assert.AreEqual(1,hand.Length);}
                battle.CardUsage.EnqueueCards(new List<Card>{card});refresh.Invoke(view,null);StringAssert.Contains("ノコリ 1 マイ",label.text);
            } finally {Object.DestroyImmediate(root);}
        }

        [TestCase(1440f)][TestCase(1920f)][TestCase(3840f)]
        public void 通常戦闘424の次カード表示はキューを変えず閉鎖時に消える(float width)
        {
            var root=new GameObject("NextCardFixture",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,1080);
            var first=Create("sword",CardSeries.Sword);var second=Create("shot",CardSeries.Canon);
            var player=new PlayerCharacter(100,new Olca.Core.Domain.Vector2Int(0,0));
            var battle=new BattleSystem(player,new List<Enemy>{new Enemy("e","e",50,ElementType.None,new Olca.Core.Domain.Vector2Int(4,0))},new Deck(new List<Card>{first,second}));
            try {
                var view=root.AddComponent<Olca.Presentation.Battle.BattleView>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                typeof(Olca.Presentation.Battle.BattleView).GetField("battleSystem",flags).SetValue(view,battle);
                var refresh=typeof(Olca.Presentation.Battle.BattleView).GetMethod("RefreshNextCard",flags);
                battle.CardUsage.EnqueueCards(new List<Card>{first,second});refresh.Invoke(view,null);
                var label=root.GetComponentsInChildren<Text>(true).Single(x=>x.name=="NextBattleCardLabel");
                StringAssert.Contains("ノコリ 2 マイ",label.text);StringAssert.Contains(CustomDisplay.Katakana(CustomDisplay.CardDisplayName(first)),label.text);
                Assert.AreSame(first,battle.CardUsage.CurrentCard);Assert.AreEqual(2,battle.CardUsage.RemainingCount);Assert.IsFalse(label.raycastTarget);Assert.AreSame(Resources.Load<Font>("OlcaUI/MenuText"),label.font);
                Assert.LessOrEqual(((RectTransform)label.transform.parent).rect.width,width);
                battle.CardUsage.EnqueueCards(new List<Card>{second});refresh.Invoke(view,null);StringAssert.Contains("ノコリ 1 マイ",label.text);StringAssert.Contains(CustomDisplay.Katakana(CustomDisplay.CardDisplayName(second)),label.text);
                view.SetCustomInspectionHidden(true);refresh.Invoke(view,null);Assert.IsFalse(label.transform.parent.gameObject.activeSelf);
                view.SetCustomInspectionHidden(false);battle.CardUsage.EnqueueCards(new List<Card>());refresh.Invoke(view,null);StringAssert.Contains("カードなし",label.text);
                view.ReleaseSessionPresentation();Assert.IsFalse(label.transform.parent.gameObject.activeSelf);
            }finally{Object.DestroyImmediate(root);}
        }

        [Test]
        public void 再オープン直後は前回非零コストと確定無効を演出完了前に同期する()
        {
            var root=new GameObject("ReopenCostSync",typeof(RectTransform));CustomScreenView view=null;
            try {
                var previous=new Card("previous","前回",7,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.None,1,"");
                var next=new Card("next","次回",3,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.None,1,"");
                var model=new CustomScreenSystem(new Deck(new List<Card>{previous,next}));model.Open(new Card[0],new MockRandomProvider(0));Assert.IsTrue(model.TrySelectCard(previous));
                view=root.AddComponent<CustomScreenView>();view.enabled=false;
                var flags=BindingFlags.Instance|BindingFlags.NonPublic;var type=typeof(CustomScreenView);
                var cost=root.AddComponent<Text>();type.GetField("customScreen",flags).SetValue(view,model);type.GetField("costDisplay",flags).SetValue(view,cost);
                var buttonObject=new GameObject("Confirm",typeof(RectTransform),typeof(Button));buttonObject.transform.SetParent(root.transform);var button=buttonObject.GetComponent<Button>();type.GetField("confirmButton",flags).SetValue(view,button);
                type.GetField("cursor",flags).SetValue(view,new CustomScreenCursor());type.GetMethod("UpdateCostDisplay",flags).Invoke(view,null);Assert.AreEqual("コスト: 7 / 10",cost.text);
                model.Confirm();model.CompleteClose();button.interactable=false;
                model.OnScreenOpened+=hand=>type.GetMethod("OnScreenOpened",flags).Invoke(view,new object[]{hand});model.Open(new Card[0],new MockRandomProvider(0));
                Assert.IsEmpty(model.SelectedCards);Assert.IsTrue((bool)type.GetField("handAnimating",flags).GetValue(view));
                Assert.AreEqual("コスト: 0 / 10",cost.text);Assert.AreEqual(Color.white,cost.color);Assert.AreEqual(model.CanConfirm(),button.interactable);Assert.IsTrue(button.interactable);
                view.OnCardClicked(next);Assert.AreEqual("コスト: 3 / 10",cost.text);CollectionAssert.AreEqual(new[]{next},model.SelectedCards);
                model.Confirm();Assert.IsTrue(model.IsConfirming);CollectionAssert.AreEqual(new[]{next},model.AvailableCards);Assert.IsEmpty(model.SelectedCards);
            } finally {
                // 無効Viewの入口を直接試したため、通常の終了契約で自分の停止所有とCTSだけを返す。
                try {if(view!=null)view.ReleaseSessionPresentation();}
                finally {Object.DestroyImmediate(root);}
            }
        }

        [TestCase(false)][TestCase(true)] public void 再挑戦帰還HPは入場前個体と計画成長を示し終了時HPを採用しない(bool blocked)
        {
            var root=new GameObject("RetryPreview140",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);try{var view=root.AddComponent<ClearReturnView>();view.Initialize(Resources.Load<Font>("OlcaUI/MenuText"),null,null,null,null);var actor=new PlayerCharacter(120);actor.SetHp(60);var entry=OutsidePlayerSaveData.Capture(actor);var flow=new ClearReturnData{RunId=System.Guid.NewGuid().ToString("N"),Stage=ClearReturnStage.Awarded,NewLevel=2,ReturnedMaxHp=125,ReturnedAttack=11,Settings=new ClearReturnSettings(),OutsideRetry=new OutsideRetryReturnData{EntryLevel=1,Entry=entry}};var profile=new ClearReturnProfile{Level=1,Flow=flow.Copy()};view.Render(profile,flow,blocked,blocked?"ホゾン シッパイ":null);var label=root.GetComponentsInChildren<Text>().Single(t=>t.name=="ReturnStats");StringAssert.Contains("65/125",label.text);StringAssert.Contains("ニュウジョウマエ",label.text);Assert.AreEqual(60,flow.OutsideRetry.Entry.Player.Hp);}finally{Object.DestroyImmediate(root);}
        }
        [TestCase(false)][TestCase(true)] public void 初回帰還HPの表示は未保存のprofile旧levelでなく結果計画の新levelを使う(bool blocked)
        {
            var root=new GameObject("ArrivalPreview139",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);try{var view=root.AddComponent<ClearReturnView>();view.Initialize(Resources.Load<Font>("OlcaUI/MenuText"),null,null,null,null);var entry=OutsidePlayerSaveData.Capture(new PlayerCharacter(100));var end=entry.Player.Copy();end.Hp=37;var flow=new ClearReturnData{RunId=System.Guid.NewGuid().ToString("N"),Stage=ClearReturnStage.Awarded,NewLevel=2,ReturnedMaxHp=105,ReturnedAttack=11,Settings=new ClearReturnSettings(),OutsideEnd=new OutsideClearEndData{EntryLevel=1,Entry=entry,End=end}};var profile=new ClearReturnProfile{Level=1,Flow=flow.Copy()};profile.Flow.Stage=ClearReturnStage.Choosing;view.Render(profile,flow,blocked,blocked?"ホゾン シッパイ":null);var label=root.GetComponentsInChildren<Text>().Single(t=>t.name=="ReturnStats");StringAssert.Contains("42/105",label.text);Assert.AreEqual(1,profile.Level);Assert.AreEqual(37,flow.OutsideEnd.End.Hp);}finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,false)][TestCase(1662.77f,1247.08f,false)][TestCase(2199.64f,942.70f,false)]
        [TestCase(1920f,1080f,true)][TestCase(1662.77f,1247.08f,true)][TestCase(2199.64f,942.70f,true)]
        public void 結果の見出しは常設操作と重ならず費用本文を明色で読める(float width,float height,bool awarded)
        {
            var root=new GameObject("ResultReading138",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,height);
            try{
                var font=Resources.Load<Font>("OlcaUI/MenuText");var factory=new Olca.Presentation.Management.GameplayPanelFactory(root.transform,font,null);var chrome=factory.Chrome();chrome.Collection.gameObject.SetActive(true);
                var host=new GameObject("ResultView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();int confirmed=0;
                view.Initialize(font,_=>{},()=>confirmed++,()=>{},()=>{});view.ConfigureMenuNavigation(()=>new[]{chrome.NewGame,chrome.Collection});
                var flow=new ClearReturnData{RunId="reading",Stage=awarded?ClearReturnStage.Awarded:ClearReturnStage.Choosing,Candidates=new[]{new ReturnCardData{Id="a",Name="カード"}},Selected=new[]{0},ExperienceAward=100,ReturnedMaxHp=105,ReturnedAttack=11,Terms=new DepartureTermsData{Cost=new DepartureCostData{Currency=10},ReturnSettings=new ClearReturnSettings()}};
                var profile=new ClearReturnProfile{Flow=flow,Level=2,Experience=awarded?100:0};var before=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(profile);
                Rect Area(RectTransform r){var a=new Vector3[4];r.GetWorldCorners(a);return Rect.MinMaxRect(a.Min(v=>v.x),a.Min(v=>v.y),a.Max(v=>v.x),a.Max(v=>v.y));}
                for(int repeat=0;repeat<2;repeat++){
                    view.Render(profile,flow,false,null);typeof(ClearReturnView).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Canvas.ForceUpdateCanvases();
                    var title=host.GetComponentsInChildren<Text>().Single(x=>x.name=="Title");foreach(var extra in new[]{chrome.NewGame,chrome.Collection})Assert.IsFalse(Area(title.rectTransform).Overlaps(Area((RectTransform)extra.transform)),extra.name);
                    using(var generated=new TextGenerator()){generated.Populate(title.text,title.GetGenerationSettings(title.rectTransform.rect.size));Assert.GreaterOrEqual(generated.characterCountVisible,title.text.Length);}
                    var body=host.transform.Find("ReturnContents/ReturnBody").GetComponent<Image>();Assert.AreSame(Resources.Load<Sprite>("OlcaUI/description"),body.sprite);Assert.IsFalse(body.raycastTarget);
                    var label=host.GetComponentsInChildren<Text>().Single(x=>x.name==(awarded?"AwardTokens":"SelectionRules"));Assert.Greater(label.color.grayscale,.8f);Assert.AreSame(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),label.font);
                    if(awarded){Assert.GreaterOrEqual(label.rectTransform.rect.width,580);using(var generated=new TextGenerator()){generated.Populate(label.text,label.GetGenerationSettings(label.rectTransform.rect.size));Assert.GreaterOrEqual(generated.characterCountVisible,label.text.Length);}}
                }
                CollectionAssert.AreEqual(before,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(profile));Assert.AreEqual(0,confirmed);
            }finally{Object.DestroyImmediate(root);}
        }

        [TestCase(1920f,true)][TestCase(1920f,false)][TestCase(1662.77f,true)][TestCase(1662.77f,false)][TestCase(2199.64f,true)][TestCase(2199.64f,false)]
        public void 入口の攻略編成は既存可否と区別表示を保ち旧入口callbackを拒否する(float width,bool editable)
        {
            var root=new GameObject("PrepareEntrance",typeof(RectTransform));try{((RectTransform)root.transform).sizeDelta=new Vector2(width,1080);var view=root.AddComponent<ClearReturnView>();view.Initialize(Resources.Load<Font>("OlcaUI/MenuText"),null,null,null,null);int opened=0;
                void Draw(){view.RenderDungeonSelection(new[]{"イキサキ"},new[]{true},0,_=>{},()=>{},()=>{},false,null,()=>{},departureDeck:ClearReturnView.FormatDepartureDeckDisplay("スターター",20),prepareDepartureDeck:()=>opened++,departureDeckEditable:editable);}
                Draw();var button=root.GetComponentsInChildren<Button>().Single(b=>b.name=="PrepareDungeonDeck");Assert.AreEqual(editable,button.interactable);StringAssert.Contains(editable?"20枚":"帰還後",button.GetComponentInChildren<Text>().text);button.onClick.Invoke();Assert.AreEqual(editable?1:0,opened);var old=button.onClick;Draw();old.Invoke();Assert.AreEqual(editable?1:0,opened);
                var help=root.GetComponentsInChildren<Text>().Single(x=>x.name=="DungeonSelectionHelp");Assert.LessOrEqual(help.rectTransform.anchoredPosition.x+help.rectTransform.rect.width/2,((RectTransform)root.GetComponentsInChildren<Button>().Single(b=>b.name=="PrepareDungeonDeck").transform).anchoredPosition.x-170);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(false)][TestCase(true)] public void 入口からの攻略保存デッキは戻る先を明示し旧閉鎖を再実行しない(bool pending)
        {
            var root=new GameObject("PrepareDeckBack",typeof(RectTransform));try{var view=root.AddComponent<ClearReturnView>();view.Initialize(Resources.Load<Font>("OlcaUI/MenuText"),null,null,null,null);int closed=0;void Draw(){view.RenderSavedDeckMenu(new ClearReturnProfile(),null,pending,()=>{},_=>{},_=>{},_=>{},_=>{},()=>closed++,()=>{},closeLabel:"出撃先へ戻る");}Draw();var b=root.GetComponentsInChildren<Button>().Single(x=>x.name=="CloseSavedDeckMenu");Assert.AreEqual(!pending,b.interactable);StringAssert.Contains("出撃先",b.GetComponentInChildren<Text>().text);var old=b.onClick;Draw();old.Invoke();Assert.AreEqual(0,closed);root.GetComponentsInChildren<Button>().Single(x=>x.name=="CloseSavedDeckMenu").onClick.Invoke();Assert.AreEqual(pending?0:1,closed);}finally{Object.DestroyImmediate(root);}
        }

        [TestCase(1920f,1)][TestCase(1920f,5)][TestCase(1920f,7)]
        [TestCase(1662.77f,1)][TestCase(1662.77f,5)][TestCase(1662.77f,7)]
        [TestCase(2199.64f,1)][TestCase(2199.64f,5)][TestCase(2199.64f,7)]
        public void 入口の攻略デッキと操作案内は行や確定ボタンと重ならず既存処理を保つ(float width,int count)
        {
            var root=new GameObject("EntranceDeck",typeof(RectTransform));try{
                ((RectTransform)root.transform).sizeDelta=new Vector2(width,1080);var v=root.AddComponent<ClearReturnView>();v.Initialize(Resources.Load<Font>("OlcaUI/MenuText"),null,null,null,null);int starts=0,backs=0;
                string deck=ClearReturnView.FormatDepartureDeckDisplay("スターター",20);var names=Enumerable.Range(0,count).Select(i=>"イキサキ"+i).ToArray();
                v.RenderDungeonSelection(names,Enumerable.Repeat(true,count).ToArray(),0,_=>{},()=>starts++,()=>backs++,false,null,()=>{},styleName:"キホン",descriptions:Enumerable.Repeat("テキゾクセイとチケイ",count).ToArray(),departureDeck:deck);
                var all=root.GetComponentsInChildren<Text>();var summary=all.Single(x=>x.name=="OutsideDepartureDeck");var guide=all.Single(x=>x.name=="OutsideDepartureGuide");StringAssert.Contains("スターター / 20枚",summary.text);StringAssert.Contains("30枚とは別",summary.text);bool pad=Olca.Unity.InputGuideActivity.Current==Olca.Unity.InputGuideDevice.Gamepad;StringAssert.Contains(pad?Olca.Unity.UnityInputProvider.GamepadBindingLabel(Olca.Unity.UnityInputProvider.ActiveGamepadProfile.Bindings[("gamepad","menu","Decide")]):"Enter",guide.text);StringAssert.Contains(pad?Olca.Unity.UnityInputProvider.GamepadBindingLabel(Olca.Unity.UnityInputProvider.ActiveGamepadProfile.Bindings[("gamepad","menu","Cancel")]):"Esc",guide.text);Assert.Greater(summary.color.r,.8f);Assert.Greater(guide.color.r,.8f);
                var button=root.GetComponentsInChildren<Button>().Single(x=>x.name=="ConfirmDungeonSelection");StringAssert.Contains("費用",button.GetComponentInChildren<Text>().text);Assert.IsTrue(button.interactable);
                foreach(var label in new[]{summary,guide}){using(var g=new TextGenerator()){g.Populate(label.text,label.GetGenerationSettings(label.rectTransform.rect.size));Assert.GreaterOrEqual(g.characterCountVisible,label.text.Length,label.name);}}
                Assert.Greater(summary.rectTransform.anchoredPosition.y-35,guide.rectTransform.anchoredPosition.y+20);Assert.Greater(guide.rectTransform.anchoredPosition.y-20,((RectTransform)button.transform).anchoredPosition.y+37.5f);
                button.onClick.Invoke();root.GetComponentsInChildren<Button>().Single(x=>x.name=="CancelDungeonSelection").onClick.Invoke();Assert.AreEqual(1,starts);Assert.AreEqual(1,backs);
                v.RenderDungeonSelection(names,Enumerable.Repeat(true,count).ToArray(),0,_=>{},()=>{},()=>{},false,null,()=>{});Assert.IsFalse(root.GetComponentsInChildren<Text>().Any(x=>x.name=="OutsideDepartureDeck"||x.name=="OutsideDepartureGuide"));StringAssert.Contains("出撃",root.GetComponentsInChildren<Button>().Single(x=>x.name=="ConfirmDungeonSelection").GetComponentInChildren<Text>().text);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(6)][TestCase(20)][TestCase(30)] public void 攻略デッキ表示は実枚数を20枚へ偽装しない(int count)
        {string s=ClearReturnView.FormatDepartureDeckDisplay("なまえ",count,"定義が未解決です");StringAssert.Contains("なまえ / "+count+"枚",s);StringAssert.Contains("使用不可",s);}

        [TestCase(false)][TestCase(true)] public void 費用結果表示は保存失敗の未確定と既存単独表示を区別する(bool blocked)
        {
            var root=new GameObject("CostPending137",typeof(RectTransform));try{((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);var view=root.AddComponent<ClearReturnView>();view.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),null,null,null,null);var profile=new ClearReturnProfile{Flow=new ClearReturnData{RunId="cost-ui",Stage=ClearReturnStage.Choosing}};var flow=new ClearReturnData{RunId="cost-ui",Stage=ClearReturnStage.Awarded,Outcome=RunReturnOutcome.Cleared,ExperienceAward=100,NewLevel=2,ReturnedMaxHp=105,ReturnedAttack=11,Terms=new DepartureTermsData{DungeonId="test",DefinitionKey="display-only",Cost=new DepartureCostData{Currency=10},ReturnSettings=new ClearReturnSettings()}};view.Render(profile,flow,blocked,blocked?"ホゾンシッパイ":null);var title=root.GetComponentsInChildren<Text>().Single(t=>t.name=="Title").text;var summary=root.GetComponentsInChildren<Text>().Single(t=>t.name=="AwardSummary").text;Assert.AreEqual(blocked,title.Contains("未確定"));Assert.AreEqual(blocked,summary.Contains("未確定"));StringAssert.Contains("費用",root.GetComponentsInChildren<Text>().Single(t=>t.name=="AwardTokens").text);}finally{Object.DestroyImmediate(root);}
        }

        [TestCase(true,30)] [TestCase(false,20)] public void 探索編成だけ30枚上限と案内を使いDungeon20枚を保つ(bool exploration,int required)
        {
            var root=new GameObject("DeckSizeFixture",typeof(RectTransform));try{var view=root.AddComponent<ClearReturnView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});if(exploration)view.ConfigureExplorationDeckLibrary();var card=new Card("count-fixture","検証",0,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.None,0,"");var row=new OwnedCardCount{Id=card.Id,Name=card.Name,Count=40,Rarity=card.Rarity};var profile=new ClearReturnProfile{Owned=new[]{row}};
                void Render(int count)=>view.RenderOwnedDeparture(profile,new[]{card},Enumerable.Repeat(card,count).ToArray(),null,true,(_,__)=>{},()=>{},_=>{},()=>{},false,save:exploration?(System.Action)(()=>{}):null,deckName:"検証",rename:_=>{});
                Render(required-1);Assert.IsTrue(root.GetComponentsInChildren<Button>().Single(b=>b.name=="AddDepartureCard_0").IsInteractable());Render(required);Assert.IsFalse(root.GetComponentsInChildren<Button>().Single(b=>b.name=="AddDepartureCard_0").IsInteractable());StringAssert.Contains(required.ToString(),root.GetComponentsInChildren<Text>().Single(t=>t.name=="DepartureDraftCount").text);if(exploration)StringAssert.Contains("30",root.GetComponentsInChildren<Text>().Single(t=>t.name=="DepartureValidation").text);
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        [TestCase(true,false,false,false,"新規編成","未保存")]
        [TestCase(false,true,false,false,"使用中を編集","保存済み")]
        [TestCase(false,true,true,false,"使用中を編集","未保存")]
        [TestCase(false,false,false,false,"保存デッキを編集","保存済み")]
        [TestCase(false,false,true,false,"保存デッキを編集","未保存")]
        [TestCase(false,true,true,true,"使用中を編集","保存の再試行")]
        public void 探索編成の状態案内だけを更新し編成や保存callbackを変更しない(bool isNew,bool selected,bool dirty,bool pending,string kind,string state)
        {
            var root=new GameObject("ExplorationDeckState",typeof(RectTransform));try{
                var view=root.AddComponent<ClearReturnView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),null,null,null,null);view.ConfigureExplorationDeckLibrary();var profile=new ClearReturnProfile();byte[] before=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(profile);int saved=0;
                view.RenderOwnedDeparture(profile,new Card[0],new Card[0],"30マイヒツヨウ",false,(_,__)=>{},null,_=>{},()=>{},false,save:()=>saved++,deckName:"テスト",rename:_=>{});
                view.SetExplorationDeckEditingState(isNew,selected,dirty,pending);var label=root.GetComponentsInChildren<Text>().Single(x=>x.name=="ExplorationDeckEditingState");StringAssert.Contains(kind,label.text);StringAssert.Contains(state,label.text);StringAssert.Contains("使用",root.GetComponentsInChildren<Text>().Single(x=>x.name=="DepartureRules").text);
                CollectionAssert.AreEqual(before,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(profile));Assert.AreEqual(0,saved);Assert.IsFalse(root.GetComponentsInChildren<Button>().Single(x=>x.name=="SaveNamedDeck").IsInteractable());
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        [TestCase(false,true,4,0,29,true,false,"編成0枚")]
        [TestCase(false,true,4,4,29,false,true,"所持4枚まで")]
        [TestCase(false,true,4,3,30,false,true,"デッキ30枚まで")]
        [TestCase(false,true,4,3,29,true,true,null)]
        [TestCase(true,true,4,3,29,false,false,"保存の再試行待ち")]
        [TestCase(false,false,4,3,29,false,true,"定義未解決")]
        [TestCase(false,false,4,0,29,false,false,"編成0枚")]
        [TestCase(false,true,0,0,0,false,false,"所持0枚まで")]
        [TestCase(false,true,4,4,30,false,true,"所持4枚まで")]
        public void 探索増減の無効理由は既存のButton可否と一致し編成や保存を変更しない(bool pending,bool defined,int owned,int count,int total,bool canAdd,bool canRemove,string reason)
        {
            var root=new GameObject("ExplorationChangeReason",typeof(RectTransform));try{
                var view=root.AddComponent<ClearReturnView>();view.Initialize(Resources.Load<Font>("OlcaUI/MenuText"),null,null,null,null);view.ConfigureExplorationDeckLibrary();var card=new Card("guide-reason","テスト",0,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.None,10,"");var other=new Card("other","ベツ",0,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.None,10,"");var profile=new ClearReturnProfile{Owned=new[]{new OwnedCardCount{Id=card.Id,Name=card.Name,Count=owned,Rarity=card.Rarity}}};var draft=Enumerable.Repeat(card,count).Concat(Enumerable.Repeat(other,total-count)).ToArray();byte[] before=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(profile);int changed=0,saved=0;
                view.RenderOwnedDeparture(profile,new[]{defined?card:null},draft,"ケンショウ",false,(_,delta)=>changed+=delta,null,_=>{},()=>{},false,save:()=>saved++,deckName:"テスト",rename:_=>{},pending:pending,retrySave:()=>{});
                Assert.AreEqual(canAdd,root.GetComponentsInChildren<Button>().Single(b=>b.name=="AddDepartureCard_0").IsInteractable());Assert.AreEqual(canRemove,root.GetComponentsInChildren<Button>().Single(b=>b.name=="RemoveDepartureCard_0").IsInteractable());var text=root.GetComponentsInChildren<Text>().Single(t=>t.name=="DeparturePerformance_0");if(reason==null){StringAssert.DoesNotContain("＋",text.text);StringAssert.DoesNotContain("−",text.text);}else StringAssert.Contains(reason,text.text);
                using(var generated=new TextGenerator()){Assert.IsTrue(generated.Populate(text.text,text.GetGenerationSettings(text.rectTransform.rect.size)));Assert.GreaterOrEqual(generated.characterCountVisible,text.text.Length);}
                CollectionAssert.AreEqual(before,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(profile));Assert.AreEqual(0,changed);Assert.AreEqual(0,saved);
            }finally{Object.DestroyImmediate(root);}
        }
        [Test] public void 探索増減案内はmenuの現在割当を使い入力欄と保存再試行中を区別する()
        {
            var bindings=new Dictionary<(string,string,string),string>{{("gamepad","menu","Decide"),"North"},{("gamepad","menu","Cancel"),"West"}};var profile=new InputBindingProfile(bindings,bindings.Keys);
            string pad=ClearReturnView.ExplorationDeckGuideText(profile,true);StringAssert.Contains(Olca.Unity.UnityInputProvider.GamepadBindingLabel("North"),pad);StringAssert.Contains(Olca.Unity.UnityInputProvider.GamepadBindingLabel("West"),pad);StringAssert.Contains("選んで",pad);StringAssert.Contains("1枚ずつ",pad);var keyboard=ClearReturnView.ExplorationDeckGuideText(profile,false);StringAssert.Contains("Enter",keyboard);StringAssert.Contains("Esc",keyboard);
            StringAssert.DoesNotContain("決定",ClearReturnView.ExplorationDeckGuideText(profile,false,true));StringAssert.DoesNotContain("戻る",ClearReturnView.ExplorationDeckGuideText(profile,true,false,true));
        }
        [TestCase(1920f,1080f)][TestCase(1662.77f,1247.08f)][TestCase(2199.64f,942.70f)]
        public void 探索編成の三行案内と状態は実メニューフォントで欠けず画面内に収まる(float width,float height)
        {
            var root=new GameObject("ExplorationStateViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);try{
                var host=new GameObject("ExplorationStateView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();view.Initialize(Resources.Load<Font>("OlcaUI/MenuText"),null,null,null,null);view.ConfigureExplorationDeckLibrary();
                view.RenderOwnedDeparture(new ClearReturnProfile(),new Card[0],new Card[0],null,false,(_,__)=>{},null,_=>{},()=>{},false,save:()=>{},deckName:"テスト",rename:_=>{});view.SetExplorationDeckEditingState(false,true,true,false);
                foreach(string name in new[]{"DepartureRules","ExplorationDeckEditingState","DepartureValidation","ExplorationDeckOperationGuide"}){
                    var label=host.GetComponentsInChildren<Text>().Single(t=>t.name==name);RequireInside(viewport,label.rectTransform);using(var generated=new TextGenerator()){Assert.IsTrue(generated.Populate(label.text,label.GetGenerationSettings(label.rectTransform.rect.size)));Assert.GreaterOrEqual(generated.characterCountVisible,label.text.Length,name);}
                }
                StringAssert.Contains("使用",host.GetComponentsInChildren<Text>().Single(t=>t.name=="DepartureRules").text);
                var profile=new ClearReturnProfile{SavedDecks=new[]{new SavedDepartureDeck{Id="active",Name="テスト",Cards=new SavedDeckCard[30]}},EquippedDeckId="active"};view.RenderSavedDeckMenu(profile,null,false,()=>{},_=>{},null,_=>{},_=>{},()=>{},()=>{});var help=host.GetComponentsInChildren<Text>().Single(t=>t.name=="SavedDeckHelp");
                using(var generated=new TextGenerator()){var settings=help.GetGenerationSettings(help.rectTransform.rect.size);Assert.IsTrue(generated.Populate(help.text,settings));Assert.GreaterOrEqual(generated.characterCountVisible,help.text.Length);foreach(var line in help.text.Split('\n'))Assert.Less(generated.GetPreferredWidth(line,settings),help.rectTransform.rect.width-160,"Playerの丸めと全文入口用の余裕を残す");}
                Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(b=>b.name=="SavedDeckHelpDetails"));
            }finally{Object.DestroyImmediate(root);}
        }
        [Test] public void 探索一覧は使用中を名前でも明示し保存と切替の違いだけを案内する()
        {
            var root=new GameObject("ExplorationUsageLabel",typeof(RectTransform));try{
                var view=root.AddComponent<ClearReturnView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),null,null,null,null);view.ConfigureExplorationDeckLibrary();var profile=new ClearReturnProfile{EquippedDeckId="active",SavedDecks=new[]{new SavedDepartureDeck{Id="active",Name="なまえ",Cards=new SavedDeckCard[30]},new SavedDepartureDeck{Id="other",Name="別",Cards=new SavedDeckCard[30]}}};byte[] before=Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(profile);int calls=0;
                view.RenderSavedDeckMenu(profile,null,false,()=>calls++,_=>calls++,null,_=>calls++,_=>calls++,()=>calls++,()=>calls++);
                StringAssert.Contains("使用中",root.GetComponentsInChildren<Text>().Single(x=>x.name=="SavedDeckRow_active").text);StringAssert.DoesNotContain("使用中",root.GetComponentsInChildren<Text>().Single(x=>x.name=="SavedDeckRow_other").text);StringAssert.Contains("切り替え",root.GetComponentsInChildren<Text>().Single(x=>x.name=="SavedDeckHelp").text);Assert.IsFalse(root.GetComponentsInChildren<Button>().Single(x=>x.name=="DeleteDeck_active").IsInteractable());CollectionAssert.AreEqual(before,Olca.Core.Logic.Dungeon.PortableCheckpointJson.Serialize(profile));Assert.AreEqual(0,calls);
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        [Test] public void 探索使用中は使用ボタンに表示し削除を無効化して旧20枚の選択も拒否する()
        {
            var root=new GameObject("SelectedDeckFixture",typeof(RectTransform));try{var view=root.AddComponent<ClearReturnView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});view.ConfigureExplorationDeckLibrary();var profile=new ClearReturnProfile{EquippedDeckId="active",SavedDecks=new[]{new SavedDepartureDeck{Id="active",Name="使用中",Cards=new SavedDeckCard[30]},new SavedDepartureDeck{Id="legacy",Name="旧20",Cards=new SavedDeckCard[20]}}};int calls=0;view.RenderSavedDeckMenu(profile,null,false,()=>{},_=>{},null,_=>calls++,_=>calls++,()=>{},()=>{});Assert.IsFalse(root.GetComponentsInChildren<Button>().Single(b=>b.name=="DeleteDeck_active").IsInteractable());Assert.IsFalse(root.GetComponentsInChildren<Button>().Single(b=>b.name=="EquipDeck_active").IsInteractable());Assert.IsFalse(root.GetComponentsInChildren<Button>().Single(b=>b.name=="EquipDeck_legacy").IsInteractable());Assert.AreEqual(0,calls);
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        [Test]
        public void メニュー書体を使っても常設通貨の数字とゲームプレイ用書体を変更しない()
        {
            var root=new GameObject("MenuFontBoundary",typeof(RectTransform));
            try{
                var original=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");Assert.IsNotNull(original);
                var factory=new Olca.Presentation.Management.GameplayPanelFactory(root.transform,original,null);var chrome=factory.Chrome();
                Assert.AreSame(original,factory.GameplayFont);Assert.AreSame(original,chrome.Currency.font);
                Assert.AreEqual(1f,chrome.Currency.lineSpacing);Assert.AreEqual(26,chrome.Currency.fontSize);
                Assert.AreSame(Resources.Load<Font>("OlcaUI/MenuText"),chrome.Pause.GetComponentInChildren<Text>().font);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)]
        public void メニュー書体の所持見出しと取引注記は単行を欠けず表示する(int screen)
        {
            var root=new GameObject("MenuFontAnnotations",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);
            try{
                var host=new GameObject("MenuFontView",typeof(RectTransform));host.transform.SetParent(root.transform,false);
                var view=host.AddComponent<ClearReturnView>();var font=Resources.Load<Font>("OlcaUI/MenuText");Assert.IsNotNull(font);
                view.Initialize(font,_=>{},()=>{},()=>{},()=>{});
                var card=new Olca.Application.Battle.SimpleCardFactory().CreateById("sword");
                var profile=new ClearReturnProfile{Owned=new[]{new OwnedCardCount{Id=card.Id,Name=card.Name,Count=4}}};
                System.Action no=()=>{};string[] names;
                void Readable(Text label){using(var generated=new TextGenerator()){
                    Assert.IsTrue(generated.Populate(label.text,label.GetGenerationSettings(label.rectTransform.rect.size)),label.name);
                    Assert.GreaterOrEqual(generated.characterCountVisible,label.text.Length,label.name);
                }}
                if(screen==4){
                    foreach(int count in new[]{3,4}){
                        var styles=Enumerable.Range(0,count).Select(i=>"スタイル"+i).ToArray();
                        view.RenderStyleSelection(styles,Enumerable.Repeat(true,count).ToArray(),1,_=>{},no,no,false,null,no,current:0);
                        foreach(var label in host.GetComponentsInChildren<Text>().Where(t=>t.name.StartsWith("StyleCurrent")||t.name.StartsWith("StyleCandidate")))Readable(label);
                    }
                    Assert.AreEqual(4,profile.Owned[0].Count);return;
                }
                if(screen==0){
                    view.Render(profile,new ClearReturnData{Stage=ClearReturnStage.Returned,Outcome=RunReturnOutcome.Cleared},false,null);
                    names=new[]{"OwnedTitle"};
                }else if(screen==1){
                    view.RenderVisitRemoval("カードのサクジョ",new[]{card.Name},new[]{false},1,0,false,true,_=>{},no,no,no,new[]{card},new[]{false});
                    names=new[]{"RemovalOrigin_0","RemovalCost_0","RemovalPower_0","ConfirmVisitRemovalLabel"};
                }else if(screen==3){
                    var options=Enumerable.Range(0,5).Select(i=>new DungeonVisitOption("probe"+i,1,card)).ToArray();
                    view.RenderDungeonVisit("ショップ",options.Select(o=>o.Label).ToArray(),Enumerable.Repeat(true,5).ToArray(),0,false,true,_=>{},no,no,no,no,details:options,purchased:new bool[5],balance:100);
                    names=new[]{"VisitPrice_0","VisitState_0","VisitDescription_0"};
                }else{
                    profile.ExchangeStock=new ExchangeStockData{RoundId="probe",Offers=new[]{new ExchangeOfferData{Id="probe",CardId=card.Id,Name=card.Name,Price=1,Limit=ExchangeLimit.Unlimited}}};
                    view.RenderTokenExchange(profile,"probe",false,null,_=>{},no,no,no,no);
                    names=new[]{"ExchangeCardColumn","ExchangePriceColumn","ExchangeStateColumn","ExchangeOfferOwned_probe","ExchangeOfferLimit_probe"};
                }
                foreach(var name in names){
                    var label=host.GetComponentsInChildren<Text>().Single(t=>t.name==name);
                    Readable(label);
                    if(screen>=1&&screen<=3){
                        string buttonName=screen==1?(name=="ConfirmVisitRemovalLabel"?"ConfirmVisitRemoval":"RemovalCard_0"):screen==2?"ExchangeOffer_probe":"VisitOption_0";
                        var row=host.GetComponentsInChildren<Button>().Single(b=>b.name==buttonName);
                        var tint=row.GetComponent<Image>().color;
                        float Luma(Color c){float Linear(float x)=>x<=.04045f?x/12.92f:Mathf.Pow((x+.055f)/1.055f,2.4f);return .2126f*Linear(c.r)+.7152f*Linear(c.g)+.0722f*Linear(c.b);}
                        foreach(var state in new[]{row.colors.normalColor,row.colors.selectedColor,row.colors.pressedColor,row.colors.disabledColor}){
                            float text=Luma(label.color),background=Luma(tint*state);
                            Assert.GreaterOrEqual((Mathf.Max(text,background)+.05f)/(Mathf.Min(text,background)+.05f),4.5f,name);
                        }
                    }
                }
                Assert.AreEqual(4,profile.Owned[0].Count);
            }finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void メニュー書体の短い編成行はカード名と性能を全文表示し不要な全文入口を作らない()
        {
            var root=new GameObject("MenuFontRows",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);
            try{
                var host=new GameObject("MenuFontView",typeof(RectTransform));host.transform.SetParent(root.transform,false);
                var view=host.AddComponent<ClearReturnView>();var font=Resources.Load<Font>("OlcaUI/MenuText");Assert.IsNotNull(font);
                view.Initialize(font,_=>{},()=>{},()=>{},()=>{});
                var card=new Olca.Application.Battle.SimpleCardFactory().CreateById("sword");
                var profile=new ClearReturnProfile{Owned=new[]{new OwnedCardCount{Id=card.Id,Name=card.Name,Count=4}}};
                view.RenderOwnedDeparture(profile,new[]{card},new[]{card},null,true,(_,__)=>{},()=>{},_=>{},()=>{},false);
                foreach(var name in new[]{"DepartureCard_0","DeparturePerformance_0","DepartureCandidateHeading","DepartureCountHeading","DepartureOwnedHeading"}){
                    var label=host.GetComponentsInChildren<Text>().Single(t=>t.name==name);
                    using(var generated=new TextGenerator()){
                        Assert.IsTrue(generated.Populate(label.text,label.GetGenerationSettings(label.rectTransform.rect.size)),name);
                        Assert.GreaterOrEqual(generated.characterCountVisible,label.text.Length,name);
                    }
                }
                Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(b=>b.name=="DepartureRow_0Details"));
                Assert.AreEqual(4,profile.Owned[0].Count);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f)][TestCase(1662.77f,1247.08f)]
        public void 詳細の短文と空説明は上端を保ち長文へ再拡張して末尾まで読める(float width,float height)
        {
            var root=new GameObject("AdaptiveDetailViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("AdaptiveDetailView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();v.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});
                var card=new Card("adaptive","テスト",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,"みじかい説明");v.RenderCollection(new[]{"テスト"},new CollectionRecipeRow[0],false,null,()=>{},()=>{},cardDetails:new[]{card});host.GetComponentsInChildren<Button>().Single(b=>b.name=="CardCollectionTab").onClick.Invoke();host.GetComponentsInChildren<Button>().Single(b=>b.name=="CollectionCardDetails_0").onClick.Invoke();
                void Fit(){Canvas.ForceUpdateCanvases();typeof(ClearReturnView).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(v,null);Canvas.ForceUpdateCanvases();}
                Fit();var body=host.GetComponentsInChildren<Text>().Single(t=>t.name=="ReadonlyCardPerformance");var scroll=host.GetComponentInChildren<ScrollRect>();var close=host.GetComponentsInChildren<Button>().Single(b=>b.name=="CloseReadonlyCardDetails");float top=scroll.viewport.offsetMax.y;var footer=((RectTransform)close.transform).anchoredPosition;
                body.text="";Fit();float empty=scroll.viewport.rect.height;Assert.Less(empty,200);Assert.AreEqual(top,scroll.viewport.offsetMax.y);Assert.AreEqual(footer,((RectTransform)close.transform).anchoredPosition);
                string longText=string.Concat(Enumerable.Repeat("ながい説明とセイノウ・",300))+"オワリ";body.text=longText;Fit();Assert.Greater(scroll.viewport.rect.height,empty);Assert.Greater(scroll.content.rect.height,scroll.viewport.rect.height);Assert.GreaterOrEqual(scroll.content.rect.height,body.preferredHeight);Assert.AreEqual(longText,body.text);scroll.verticalNormalizedPosition=0;Fit();Assert.Less(scroll.verticalNormalizedPosition,.01f);
                body.text="みじかい説明";Fit();Assert.Less(scroll.viewport.rect.height,200);Assert.AreEqual(top,scroll.viewport.offsetMax.y);Assert.AreEqual(footer,((RectTransform)close.transform).anchoredPosition);close.onClick.Invoke();Assert.IsFalse(v.HasMenuModal);
            }finally{Object.DestroyImmediate(root);}
        }

        [Test]
        public void 使用順の番号と枚数は同一IDの別カードを区別し追加表示が入力領域を変えない()
        {
            var root=new GameObject("Hierarchy",typeof(RectTransform));root.SetActive(false);
            try{
                var flags=BindingFlags.Instance|BindingFlags.NonPublic;var view=root.AddComponent<CustomScreenView>();
                var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/HandCardViewPrefab.prefab");var font=prefab.GetComponentInChildren<Text>(true).font;
                RectTransform Rect(string name,Transform parent,Vector2 position,Vector2 size){var obj=new GameObject(name,typeof(RectTransform));obj.transform.SetParent(parent,false);var rect=(RectTransform)obj.transform;rect.localPosition=position;rect.sizeDelta=size;return rect;}
                var bg=Rect("BgCustom",root.transform,new Vector2(580,0),new Vector2(1280,1000));bg.gameObject.AddComponent<Image>();
                var container=Rect("Hand",root.transform,new Vector2(480,-50),new Vector2(700,300));typeof(CustomScreenView).GetField("handCardContainer",flags).SetValue(view,container);
                var area=Rect("Details",root.transform,new Vector2(480,250),new Vector2(700,300));var art=Rect("Art",area,Vector2.zero,new Vector2(300,300)).gameObject.AddComponent<Image>();typeof(CustomScreenView).GetField("selectedCardImage",flags).SetValue(view,art);
                var desc=Rect("Description",area,Vector2.zero,new Vector2(380,270)).gameObject.AddComponent<Text>();desc.font=font;typeof(CustomScreenView).GetField("selectedCardDescription",flags).SetValue(view,desc);
                var cost=Rect("Cost",root.transform,new Vector2(480,-250),new Vector2(400,56)).gameObject.AddComponent<Text>();cost.font=font;typeof(CustomScreenView).GetField("costDisplay",flags).SetValue(view,cost);
                var indicator=Rect("SelectionIndicator",root.transform,new Vector2(480,-300),new Vector2(800,50));for(int i=0;i<5;i++)Rect("Slot"+i,indicator,new Vector2(-150+75*i,0),new Vector2(50,50)).gameObject.AddComponent<Image>();
                var markers=new Transform[10];for(int i=0;i<10;i++)markers[i]=Rect("Marker"+i,container,new Vector2(-250+125*(i%5),75-150*(i/5)),Vector2.zero);typeof(CustomScreenView).GetField("cardPositionMarkers",flags).SetValue(view,markers);
                var factory=new Olca.Application.Battle.SimpleCardFactory();var model=new CustomScreenSystem(new Deck(Enumerable.Range(0,5).Select(_=>factory.CreateById("sword")).ToList()));model.Open(new Card[0],new MockRandomProvider(0));typeof(CustomScreenView).GetField("customScreen",flags).SetValue(view,model);
                var input=model.CurrentHand.ToArray();typeof(CustomScreenView).GetField("inputHand",flags).SetValue(view,input.ToList());var hands=(List<HandCardView>)typeof(CustomScreenView).GetField("handCardViews",flags).GetValue(view);foreach(var card in input){var obj=Object.Instantiate(prefab,container);var hand=obj.GetComponent<HandCardView>();hand.Initialize(card,view);hands.Add(hand);}
                var update=typeof(CustomScreenView).GetMethod("UpdateSelectedCardDisplay",flags);
                int recordedCost=0;
                for(int count=0;count<=5;count++){
                    if(count>0)Assert.IsTrue(model.TrySelectCard(input[count-1]));recordedCost=model.GetTotalUsedCost();update.Invoke(view,null);
                    Assert.AreEqual("テフダ　5マイ",root.transform.Find("HandHeading").GetComponent<Text>().text);Assert.AreEqual(recordedCost,model.GetTotalUsedCost());
                    Assert.AreEqual($"シヨウジュン　{count} / 5",root.transform.Find("SelectionHeading").GetComponent<Text>().text);
                    for(int i=0;i<5;i++){var badge=hands[i].transform.Find("SelectionOrder").GetComponent<Text>();Assert.AreEqual(i<count?(i+1).ToString():"",badge.text);Assert.AreEqual(i<count,badge.gameObject.activeSelf);Assert.AreEqual(new Vector2(100,100),((RectTransform)hands[i].transform).sizeDelta);}
                }
                view.ApplyNarrowLayout(1);Assert.AreEqual(28,indicator.Find("Slot0/QueueOrder").GetComponent<Text>().fontSize);Assert.AreEqual(34,hands[0].transform.Find("SelectionOrder").GetComponent<Text>().fontSize);view.ApplyNarrowLayout(0);Assert.AreEqual(24,hands[0].transform.Find("SelectionOrder").GetComponent<Text>().fontSize);
                Assert.AreEqual(new Vector2(800,50),indicator.sizeDelta);Assert.IsTrue(indicator.GetComponent<Image>().raycastTarget);
                foreach(var graphic in root.GetComponentsInChildren<Graphic>(true).Where(g=>new[]{"FocusHeading","HandHeading","SelectionHeading","SelectionHint","CustomReadingSurface","HandSurface","SelectionOrder","QueueOrder"}.Contains(g.name))){Assert.IsFalse(graphic.raycastTarget,graphic.name);if(graphic is Text text)Assert.AreSame(font,text.font);}
                Assert.AreEqual(5,model.SelectedCards.Count);Assert.AreEqual(recordedCost,model.GetTotalUsedCost());
                var modeObject=Rect("CustomizeMode",root.transform,Vector2.zero,Vector2.one).gameObject;
                var mode=modeObject.AddComponent<Olca.Presentation.CustomScreen.CustomizeMode.CustomizeModeView>();typeof(CustomScreenView).GetField("customizeModeView",flags).SetValue(view,mode);
                mode.Enter();view.ApplyNarrowLayout(0);
                Assert.AreEqual("ケッカ",root.transform.Find("FocusHeading").GetComponent<Text>().text);Assert.AreEqual("ソザイ　0 / 2",root.transform.Find("SelectionHeading").GetComponent<Text>().text);
                Assert.IsFalse(cost.gameObject.activeSelf);Assert.IsFalse(indicator.gameObject.activeSelf);Assert.IsFalse(root.transform.Find("SelectionHint").gameObject.activeSelf);
                Assert.AreEqual(5,model.SelectedCards.Count);Assert.AreEqual(recordedCost,model.GetTotalUsedCost());
                mode.Exit();view.ApplyNarrowLayout(0);Assert.IsTrue(cost.gameObject.activeSelf);Assert.IsTrue(indicator.gameObject.activeSelf);Assert.AreEqual("フォーカス",root.transform.Find("FocusHeading").GetComponent<Text>().text);Assert.AreEqual("シヨウジュン　5 / 5",root.transform.Find("SelectionHeading").GetComponent<Text>().text);
                model.Close();view.ApplyNarrowLayout(0);Assert.IsFalse(root.transform.Find("CustomReadingSurface").gameObject.activeSelf);Assert.IsFalse(root.transform.Find("FocusHeading").gameObject.activeSelf);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1440f)][TestCase(1920f)][TestCase(2560f)]
        public void カスタムの外周は左半画面に収まり閉じたHUDと開閉途中のリサイズを保つ(float width)
        {
            var root=new GameObject("BattleViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,1080);
            try{
                var panel=new GameObject("CustomScreenContainer",typeof(RectTransform));panel.transform.SetParent(root.transform,false);var rect=(RectTransform)panel.transform;
                rect.anchorMin=rect.anchorMax=new Vector2(0,.5f);rect.pivot=new Vector2(0,.5f);rect.sizeDelta=new Vector2(960,1080);
                var background=new GameObject("BgCustom",typeof(RectTransform));background.transform.SetParent(panel.transform,false);var bg=(RectTransform)background.transform;bg.anchorMin=bg.anchorMax=new Vector2(0,.5f);bg.anchoredPosition=new Vector2(580,0);bg.sizeDelta=new Vector2(1280,1080);
                var view=root.AddComponent<Olca.Presentation.Battle.BattleView>();var type=view.GetType();var flags=BindingFlags.Instance|BindingFlags.NonPublic;type.GetField("customScreenContainer",flags).SetValue(view,rect);
                var set=type.GetMethod("SetCustomSlide",flags);var late=type.GetMethod("LateUpdate",flags);var corners=new Vector3[4];
                foreach(float x in new[]{0f,-450f,50f}){
                    set.Invoke(view,new object[]{x});viewport.sizeDelta=new Vector2(1440,1080);late.Invoke(view,null);Assert.AreEqual(rect.localScale.x,rect.localScale.y);Assert.Greater(rect.localScale.x,0);
                    Assert.AreEqual(x*rect.localScale.x,rect.anchoredPosition.x,.01f);
                    if(x==0){bg.GetWorldCorners(corners);Assert.AreEqual(viewport.rect.center.x,corners.Max(c=>viewport.InverseTransformPoint(c).x),.1f);Assert.AreEqual(viewport.rect.xMin,viewport.InverseTransformPoint(rect.position).x,.1f);}
                    viewport.sizeDelta=new Vector2(width,1080);late.Invoke(view,null);if(x==0){bg.GetWorldCorners(corners);Assert.LessOrEqual(corners.Max(c=>viewport.InverseTransformPoint(c).x),viewport.rect.center.x+.1f);}
                }
                set.Invoke(view,new object[]{-900f});Assert.AreEqual(Vector3.one,rect.localScale);Assert.AreEqual(-900,rect.anchoredPosition.x);
            }finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void 狭いカスタムは本文と操作を縦配置し標準比率では元の文字と素材へ戻す()
        {
            var root=new GameObject("NarrowCustom",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(960,1080);
            var texture=new Texture2D(1281,927);var sprite=Sprite.Create(texture,new Rect(0,0,1281,927),new Vector2(.5f,.5f),100);Sprite sliced=null;
            try{
                RectTransform Rect(string name,Transform parent,Vector2 pos,Vector2 size){var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);var r=(RectTransform)go.transform;r.anchoredPosition=pos;r.sizeDelta=size;return r;}
                var bg=Rect("BgCustom",root.transform,new Vector2(100,0),new Vector2(1280,1000));var image=bg.gameObject.AddComponent<Image>();image.sprite=sprite;
                var area=Rect("SelectedCardDisplayArea",root.transform,new Vector2(0,250),new Vector2(700,300));var art=Rect("SelectedCardImage",area,new Vector2(-210,0),new Vector2(280,280)).gameObject.AddComponent<Image>();
                var description=Rect("SelectedCardDescription",area,new Vector2(150,-5),new Vector2(380,270)).gameObject.AddComponent<Text>();description.fontSize=28;
                var button=Rect("ConfirmButton",root.transform,new Vector2(0,-400),new Vector2(300,100)).gameObject.AddComponent<Button>();var label=Rect("Text",button.transform,Vector2.zero,new Vector2(280,90)).gameObject.AddComponent<Text>();label.fontSize=30;label.resizeTextForBestFit=true;label.resizeTextMinSize=20;label.resizeTextMaxSize=30;
                var view=root.AddComponent<CustomScreenView>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;var type=view.GetType();type.GetField("selectedCardImage",flags).SetValue(view,art);type.GetField("selectedCardDescription",flags).SetValue(view,description);type.GetField("confirmButton",flags).SetValue(view,button);var status=Rect("TransformationStatus",root.transform,new Vector2(350,-80),new Vector2(650,80)).gameObject.AddComponent<Text>();status.rectTransform.anchorMin=status.rectTransform.anchorMax=new Vector2(0,1);status.fontSize=26;type.GetField("transformationStatus",flags).SetValue(view,status);type.GetMethod("EnsureCardDescriptionScroll",flags).Invoke(view,null);
                view.ApplyNarrowLayout(1);var scroll=root.GetComponentInChildren<ScrollRect>();sliced=image.sprite;
                Assert.AreEqual(40,description.fontSize);Assert.IsFalse(description.resizeTextForBestFit);Assert.AreEqual(40,label.fontSize);Assert.IsFalse(label.resizeTextForBestFit);
                Assert.AreEqual(new Vector2(460,650),scroll.viewport.rect.size);Assert.AreEqual(new Vector2(280,280),art.rectTransform.rect.size);Assert.AreEqual(1640,bg.rect.height);var statusCorners=new Vector3[4];status.rectTransform.GetWorldCorners(statusCorners);Assert.GreaterOrEqual(statusCorners.Min(c=>root.transform.InverseTransformPoint(c).x),((RectTransform)root.transform).rect.xMin);Assert.LessOrEqual(statusCorners.Max(c=>root.transform.InverseTransformPoint(c).x),((RectTransform)root.transform).rect.xMax);
                Assert.AreSame(texture,sliced.texture);Assert.AreNotSame(sprite,sliced);Assert.AreEqual(new Vector4(0,120,0,160),sliced.border);
                view.ApplyNarrowLayout(0);Assert.AreSame(sprite,image.sprite);Assert.AreEqual(Image.Type.Simple,image.type);Assert.AreEqual(1000,bg.rect.height);Assert.AreEqual(28,description.fontSize);Assert.AreEqual(30,label.fontSize);Assert.IsTrue(label.resizeTextForBestFit);Assert.AreEqual(30,label.resizeTextMaxSize);Assert.AreEqual(new Vector2(380,270),scroll.viewport.rect.size);Assert.AreEqual(new Vector2(0,-400),((RectTransform)button.transform).anchoredPosition);
                // EditModeでは実行時ライフサイクルを明示し、所有Spriteの解放を同じ期待値で確認する。
                type.GetMethod("OnDestroy",flags).Invoke(view,null);Object.DestroyImmediate(view);Assert.IsTrue(sliced==null);Assert.IsNotNull(sprite);
            }finally{Object.DestroyImmediate(root);Object.DestroyImmediate(sprite);Object.DestroyImmediate(texture);}
        }
        [Test]
        public void 狭い手札十枚は五列二段と正方形を保ち再生成した文字キャッシュを保持しない()
        {
            var root=new GameObject("NarrowHand",typeof(RectTransform));
            try{
                var view=root.AddComponent<CustomScreenView>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;var type=view.GetType();
                var cards=new GameObject("Hand",typeof(RectTransform));cards.transform.SetParent(root.transform,false);((RectTransform)cards.transform).anchoredPosition=new Vector2(0,-50);
                type.GetField("handCardContainer",flags).SetValue(view,cards.transform);var markers=new Transform[10];var hands=(List<HandCardView>)type.GetField("handCardViews",flags).GetValue(view);
                for(int i=0;i<10;i++){var marker=new GameObject("Marker"+i,typeof(RectTransform));marker.transform.SetParent(cards.transform,false);((RectTransform)marker.transform).anchoredPosition=new Vector2(-275+(i%5)*160,75-(i/5)*150);markers[i]=marker.transform;var hand=new GameObject("Hand"+i,typeof(RectTransform));hand.transform.SetParent(cards.transform,false);((RectTransform)hand.transform).sizeDelta=new Vector2(100,100);hands.Add(hand.AddComponent<HandCardView>());}
                type.GetField("cardPositionMarkers",flags).SetValue(view,markers);
                for(int repeat=0;repeat<5;repeat++){
                    foreach(var hand in hands){var old=hand.transform.Find("CostText");if(old!=null)Object.DestroyImmediate(old.gameObject);var go=new GameObject("CostText",typeof(RectTransform),typeof(Text));go.transform.SetParent(hand.transform,false);var rect=(RectTransform)go.transform;rect.pivot=new Vector2(.5f,0);rect.anchoredPosition=new Vector2(0,-50);rect.sizeDelta=new Vector2(100,30);go.GetComponent<Text>().fontSize=30;}
                    view.ApplyNarrowLayout(1);var layout=type.GetField("narrowLayout",flags).GetValue(view);var cache=(System.Collections.IDictionary)layout.GetType().GetField("fonts",flags).GetValue(layout);Assert.AreEqual(10,cache.Count);
                    Assert.AreEqual(5,hands.Select(h=>((RectTransform)h.transform).anchoredPosition.x).Distinct().Count());Assert.AreEqual(2,hands.Select(h=>((RectTransform)h.transform).anchoredPosition.y).Distinct().Count());Assert.AreEqual(-115,((RectTransform)hands[5].transform).anchoredPosition.y);
                    foreach(var hand in hands){Assert.AreEqual(new Vector2(100,100),((RectTransform)hand.transform).rect.size);Assert.AreEqual(40,hand.GetComponentInChildren<Text>().fontSize);Assert.GreaterOrEqual(hand.GetComponentInChildren<Text>().rectTransform.rect.height,hand.GetComponentInChildren<Text>().fontSize);}
                }
                view.ApplyNarrowLayout(0);Assert.AreEqual(new Vector2(0,-50),((RectTransform)cards.transform).anchoredPosition);Assert.AreEqual(-75,((RectTransform)hands[5].transform).anchoredPosition.y);Assert.AreEqual(30,hands[0].GetComponentInChildren<Text>().fontSize);
            }finally{Object.DestroyImmediate(root);}
        }
        private static void RequireInside(RectTransform viewport,RectTransform control)
        {
            var corners=new Vector3[4];control.GetWorldCorners(corners);
            foreach(var point in corners){var local=viewport.InverseTransformPoint(point);Assert.That(local.x,Is.InRange(viewport.rect.xMin-.1f,viewport.rect.xMax+.1f),control.name);Assert.That(local.y,Is.InRange(viewport.rect.yMin-.1f,viewport.rect.yMax+.1f),control.name);}
        }
        private static void RequireReadingEnd(ScrollRect scroll,Text body)
        {
            Assert.GreaterOrEqual(scroll.content.rect.height,body.preferredHeight);
            scroll.verticalNormalizedPosition=0;
            if(scroll.content.rect.height>scroll.viewport.rect.height+.1f)Assert.AreEqual(0,scroll.verticalNormalizedPosition,.01f);
            else{
                // 全文が収まる時のnormalized値は0/1を規定せず、読める範囲そのものを確認する。
                Assert.LessOrEqual(body.preferredHeight,scroll.viewport.rect.height+.1f);
                RequireInside(scroll.viewport,scroll.content);
            }
        }
        [TestCase(1920f,1080f,false)][TestCase(1662.77f,1247.08f,false)][TestCase(2199.64f,942.70f,false)]
        [TestCase(1920f,1080f,true)][TestCase(1662.77f,1247.08f,true)][TestCase(2199.64f,942.70f,true)]
        public void 詳細を開いてリサイズしても見出しと戻るが欠けず帰還と編成へ復帰する(float width,float height,bool departure)
        {
            var root=new GameObject("DetailsViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(1920,1080);
            try{
                var host=new GameObject("DetailsView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");view.Initialize(font,_=>{},()=>{},()=>{},()=>{});var card=new Card("details","テスト",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,"テスト");var owned=new OwnedCardCount{Id=card.Id,Name=card.Name,Count=1};var profile=new ClearReturnProfile{Owned=new[]{owned}};view.ConfigureMenuNavigation(()=>new Button[0],_=>card);
                for(int repeat=0;repeat<2;repeat++){
                    if(departure)view.RenderOwnedDeparture(profile,new[]{card},new[]{card},null,true,(_,__)=>{},()=>{},_=>{},()=>{},false);else view.Render(profile,new ClearReturnData{Stage=ClearReturnStage.Returned},false,null);
                    host.GetComponentsInChildren<Button>().Single(b=>b.name==(departure?"DepartureDetails_0":"OwnedCardDetails_0")).onClick.Invoke();Assert.IsTrue(view.HasMenuModal);
                    viewport.sizeDelta=new Vector2(width,height);typeof(ClearReturnView).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Canvas.ForceUpdateCanvases();
                    var title=host.GetComponentsInChildren<Text>().Single(t=>t.name=="ReadonlyCardTitle");var close=host.GetComponentsInChildren<Button>().Single(b=>b.name=="CloseReadonlyCardDetails");RequireInside(viewport,title.rectTransform);RequireInside(viewport,(RectTransform)close.transform);Assert.AreSame(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),title.font);
                    var scroll=host.GetComponentsInChildren<ScrollRect>().Single();Assert.IsFalse(scroll.horizontal);Assert.IsTrue(scroll.vertical);Assert.AreEqual(ScrollRect.MovementType.Clamped,scroll.movementType);Assert.Greater(title.transform.position.y-title.rectTransform.rect.height/2,scroll.viewport.position.y+scroll.viewport.rect.height/2);Assert.Greater(scroll.viewport.position.y-scroll.viewport.rect.height/2,close.transform.position.y+((RectTransform)close.transform).rect.height/2);
                    if(width==1920){Assert.AreEqual(450,viewport.InverseTransformPoint(title.transform.position).y,.1);Assert.AreEqual(-440,viewport.InverseTransformPoint(close.transform.position).y,.1);}
                    close.onClick.Invoke();Assert.IsFalse(view.HasMenuModal);Assert.AreEqual(1,profile.Owned.Single().Count);Assert.IsTrue(host.transform.Find(departure?"DepartureContents":"ReturnContents").gameObject.activeSelf);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void 長い詳細は開いたまま幅を狭めても全文の高さとスクロール位置を更新する()
        {
            var root=new GameObject("LongDetailsViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(1920,1080);
            try{
                var host=new GameObject("LongDetailsView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});
                var card=new Card("long-details","テスト",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,string.Concat(Enumerable.Repeat("LONG DETAILS WITH MULTIPLE EFFECTS AND TUNING ",200)));view.Render(new ClearReturnProfile(),new ClearReturnData{Stage=ClearReturnStage.Returned},false,null);typeof(ClearReturnView).GetMethod("OpenCardDetails",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{card,null});Canvas.ForceUpdateCanvases();
                var scroll=host.GetComponentInChildren<ScrollRect>();var body=scroll.content.GetComponent<Text>();float original=scroll.content.rect.height;Assert.Greater(original,scroll.viewport.rect.height);scroll.verticalNormalizedPosition=.25f;var update=typeof(ClearReturnView).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic);update.Invoke(view,null);float position=scroll.verticalNormalizedPosition;
                viewport.sizeDelta=new Vector2(1662.77f,1247.08f);update.Invoke(view,null);Canvas.ForceUpdateCanvases();Assert.Greater(body.preferredHeight,original);Assert.GreaterOrEqual(scroll.content.rect.height,body.preferredHeight);Assert.AreEqual(position,scroll.verticalNormalizedPosition,.01f);
                scroll.verticalNormalizedPosition=0;Assert.AreEqual(0,scroll.verticalNormalizedPosition,.01f);Assert.GreaterOrEqual(scroll.content.rect.height,body.preferredHeight);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1f)][TestCase(.4f)][TestCase(0f)]
        public void 詳細のCanvas倍率切替は先頭中間末尾の読取位置を保つ(float position)
        {
            var canvasRoot=new GameObject("ScaledDetailsCanvas",typeof(RectTransform),typeof(Canvas));var canvas=canvasRoot.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.scaleFactor=1;
            try{
                var root=new GameObject("ScaledDetailsViewport",typeof(RectTransform));root.transform.SetParent(canvasRoot.transform,false);((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);
                var host=new GameObject("ScaledDetailsView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});
                var card=new Card("scaled-details","テスト",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,string.Concat(Enumerable.Repeat("リサイズしてもヨミトリイチをホジします。",200)));view.Render(new ClearReturnProfile(),new ClearReturnData{Stage=ClearReturnStage.Returned},false,null);typeof(ClearReturnView).GetMethod("OpenCardDetails",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{card,null});
                var update=typeof(ClearReturnView).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic);var scroll=host.GetComponentInChildren<ScrollRect>();Canvas.ForceUpdateCanvases();update.Invoke(view,null);scroll.verticalNormalizedPosition=position;update.Invoke(view,null);
                foreach(float scale in new[]{2f,.8660254f,1f}){canvas.scaleFactor=scale;Canvas.ForceUpdateCanvases();update.Invoke(view,null);Canvas.ForceUpdateCanvases();update.Invoke(view,null);Assert.AreEqual(position,scroll.verticalNormalizedPosition,.01f,"倍率 "+scale);Assert.Greater(scroll.content.rect.height,scroll.viewport.rect.height);}
            }finally{Object.DestroyImmediate(canvasRoot);}
        }
        [TestCase(1f)][TestCase(.4f)][TestCase(0f)]
        public void 詳細が一時的に全文表示へ収まっても再拡大時に読取位置を保つ(float position)
        {
            var root=new GameObject("TransientFitViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(1920,1080);
            try{
                var host=new GameObject("TransientFitView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});view.Render(new ClearReturnProfile(),new ClearReturnData{Stage=ClearReturnStage.Returned},false,null);
                string value=string.Concat(Enumerable.Repeat("ながいなまえ",600))+"オワリシルシ";typeof(ClearReturnView).GetMethod("OpenReadonlyText",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{"テスト",value,null,null});
                var update=typeof(ClearReturnView).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic);var scroll=host.GetComponentInChildren<ScrollRect>();Canvas.ForceUpdateCanvases();update.Invoke(view,null);Assert.Greater(scroll.content.rect.height,scroll.viewport.rect.height);scroll.verticalNormalizedPosition=position;update.Invoke(view,null);
                viewport.sizeDelta=new Vector2(6000,2160);Canvas.ForceUpdateCanvases();update.Invoke(view,null);Canvas.ForceUpdateCanvases();update.Invoke(view,null);Assert.LessOrEqual(scroll.content.rect.height,scroll.viewport.rect.height+.1f,"中間では全文が収まる条件");
                viewport.sizeDelta=new Vector2(1920,1080);Canvas.ForceUpdateCanvases();update.Invoke(view,null);Canvas.ForceUpdateCanvases();update.Invoke(view,null);Assert.Greater(scroll.content.rect.height,scroll.viewport.rect.height);Assert.AreEqual(position,scroll.verticalNormalizedPosition,.01f);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,0,false)] [TestCase(1662.77f,1247.08f,0,false)] [TestCase(2199.64f,942.70f,0,false)]
        [TestCase(1920f,1080f,0,true)] [TestCase(1662.77f,1247.08f,0,true)] [TestCase(2199.64f,942.70f,0,true)]
        [TestCase(1920f,1080f,1,false)] [TestCase(1662.77f,1247.08f,1,false)] [TestCase(2199.64f,942.70f,1,false)]
        [TestCase(1920f,1080f,1,true)] [TestCase(1662.77f,1247.08f,1,true)] [TestCase(2199.64f,942.70f,1,true)]
        [TestCase(1920f,1080f,2,false)] [TestCase(1662.77f,1247.08f,2,false)] [TestCase(2199.64f,942.70f,2,false)]
        [TestCase(1920f,1080f,2,true)] [TestCase(1662.77f,1247.08f,2,true)] [TestCase(2199.64f,942.70f,2,true)]
        public void 出撃先スタイル交換は保存待ちも含め端切れせず取消とページ操作を維持する(float width,float height,int mode,bool blocked)
        {
            var root=new GameObject("SelectionViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("SelectionView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");view.Initialize(font,_=>{},()=>{},()=>{},()=>{});int cancels=0,choices=0;var names=Enumerable.Range(0,7).Select(n=>"テスト "+n).ToArray();var unlocked=Enumerable.Range(0,7).Select(n=>n<6).ToArray();var profile=new ClearReturnProfile{Tokens=100,Revision=7,ExchangeStock=new ExchangeStockData{RoundId="round",Offers=Enumerable.Range(0,7).Select(n=>new ExchangeOfferData{Id="offer"+n,CardId="card"+n,Name="テスト "+n,Price=3,OverflowTokens=1,Limit=ExchangeLimit.Unlimited}).ToArray()}};
                void Render(){if(mode==0)view.RenderDungeonSelection(names,unlocked,0,_=>choices++,()=>{},()=>cancels++,blocked,blocked?"ホゾンをカクニンしてください。":null,()=>{},()=>{},"キホン",()=>{},new bool[7],Enumerable.Repeat("カイホウをカクニン",7).ToArray());else if(mode==1)view.RenderStyleSelection(names,unlocked,0,_=>choices++,()=>{},()=>cancels++,blocked,blocked?"ホゾンをカクニンしてください。":null,()=>{});else view.RenderTokenExchange(profile,"offer0",blocked,blocked?"ホゾンをカクニンしてください。":null,_=>choices++,()=>{},()=>cancels++,()=>{},()=>{});}
                string prefix=mode==0?"Dungeon":mode==1?"Style":"Exchange";
                for(int repeat=0;repeat<2;repeat++){
                    Render();foreach(var button in host.GetComponentsInChildren<Button>())RequireInside(viewport,(RectTransform)button.transform);RequireSeparateButtons(host);
                    string titleName=mode==0?"DungeonSelectionTitle":mode==1?"StyleSelectionTitle":"ExchangeTitle";var title=host.GetComponentsInChildren<Text>().Single(t=>t.name==titleName);RequireInside(viewport,title.rectTransform);Assert.AreSame(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),title.font);if(width==1920)Assert.AreEqual(Vector3.one,host.transform.GetChild(0).localScale);
                    string cancelName=mode==0?"CancelDungeonSelection":mode==1?"CancelStyleSelection":"CancelTokenExchange";var cancel=host.GetComponentsInChildren<Button>().Single(t=>t.name==cancelName);Assert.AreEqual(!blocked,cancel.interactable);
                    if(!blocked){var choose=host.GetComponentsInChildren<Button>().Single(t=>t.name==(mode==2?"ExchangeOffer_offer1":prefix+"Choice_1"));choose.onClick.Invoke();cancel.onClick.Invoke();host.GetComponentsInChildren<Button>().Single(t=>t.name=="Next"+prefix+"Page").onClick.Invoke();Assert.IsTrue(host.GetComponentsInChildren<Button>().Any(t=>t.name==(mode==2?"ExchangeOffer_offer6":prefix+"Choice_6")));if(mode==2)Assert.AreEqual("2/2",host.GetComponentsInChildren<Text>().Single(t=>t.name=="ExchangePage").text);host.GetComponentsInChildren<Button>().Single(t=>t.name=="Previous"+prefix+"Page").onClick.Invoke();}
                    if(mode==2){var counter=host.GetComponentsInChildren<Text>().Single(t=>t.name=="ExchangePage");Assert.AreEqual("1/2",counter.text);RequireInside(viewport,counter.rectTransform);Assert.IsFalse(counter.raycastTarget);}
                    Assert.AreEqual(100,profile.Tokens);Assert.AreEqual(7,profile.Revision);Assert.IsTrue(profile.ExchangeStock.Offers.All(o=>o.Purchased==0));
                }
                Assert.AreEqual(blocked?0:2,cancels);Assert.AreEqual(blocked?0:2,choices);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,0)] [TestCase(1662.77f,1247.08f,0)] [TestCase(2199.64f,942.70f,0)]
        [TestCase(1920f,1080f,1)] [TestCase(1662.77f,1247.08f,1)] [TestCase(2199.64f,942.70f,1)]
        [TestCase(1920f,1080f,2)] [TestCase(1662.77f,1247.08f,2)] [TestCase(2199.64f,942.70f,2)]
        public void 長い一覧名は画面の指定フォントで全文を保ち枠内余白と元の入力領域を維持する(float width,float height,int mode)
        {
            var root=new GameObject("LongChoiceCanvas",typeof(RectTransform),typeof(Canvas));root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("LongChoiceView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();
                var font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");Assert.IsNotNull(font);view.Initialize(font,_=>{},()=>{},()=>{},()=>{});
                string name=string.Concat(Enumerable.Repeat("ながいテストめいしょう",mode==2?15:8));int chosen=-1;
                if(mode==0)view.RenderDungeonSelection(new[]{name,name},new[]{true,true},0,i=>chosen=i,()=>{},()=>{},false,null,()=>{},cleared:new[]{false,false});
                else if(mode==1)view.RenderStyleSelection(new[]{name+" / None",name+" / None"},new[]{true,true},0,i=>chosen=i,()=>{},()=>{},false,null,()=>{});
                else view.RenderTokenExchange(new ClearReturnProfile{Tokens=100,ExchangeStock=new ExchangeStockData{Offers=new[]{new ExchangeOfferData{Id="long",CardId="fixture",Name=name,Level=ExceedLevel.Lv1,Price=3,OverflowTokens=1,Limit=ExchangeLimit.Unlimited}}}},null,false,null,_=>chosen=0,()=>{},()=>{},()=>{},()=>{});
                Canvas.ForceUpdateCanvases();var button=host.GetComponentsInChildren<Button>().First(b=>b.name.StartsWith(mode==0?"DungeonChoice_":mode==1?"StyleChoice_":"ExchangeOffer_"));var label=button.GetComponentInChildren<Text>();var rect=(RectTransform)button.transform;
                Assert.AreEqual(mode==2?1730:1450,rect.rect.width);Assert.AreEqual(mode==2?76:78,rect.rect.height);RequireInside(viewport,rect);RequireInside(rect,label.rectTransform);
                Assert.Less(label.rectTransform.rect.width,rect.rect.width);Assert.Less(label.rectTransform.rect.height,rect.rect.height);Assert.AreSame(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),label.font);Assert.IsFalse(label.raycastTarget);
                if(mode==2){StringAssert.Contains(name.Substring(0,36)+"…",label.text);StringAssert.EndsWith("★",label.text);}else StringAssert.Contains(name,label.text);Assert.AreEqual(label.text.Length,label.cachedTextGenerator.characterCountVisible,"内側余白で表示文字を欠落させない");
                button.onClick.Invoke();Assert.GreaterOrEqual(chosen,0);RequireSeparateButtons(host);
                if(mode==2){
                    // 商品一覧は名前を省略表示し、選択後の既存の読取専用詳細で原文全体を保つ。
                    view.RenderTokenExchange(new ClearReturnProfile{Tokens=100,ExchangeStock=new ExchangeStockData{Offers=new[]{new ExchangeOfferData{Id="long",CardId="fixture",Name=name,Level=ExceedLevel.Lv1,Price=3,OverflowTokens=1,Limit=ExchangeLimit.Unlimited}}}},"long",false,null,_=>{},()=>Assert.Fail("閲覧で交換しない"),()=>{},()=>{},()=>{});Canvas.ForceUpdateCanvases();host.GetComponentsInChildren<Button>().Single(b=>b.name=="ExchangeConfirmationDetails").onClick.Invoke();StringAssert.Contains(name,host.GetComponentsInChildren<Text>().Single(t=>t.name=="ReadonlyCardPerformance").text);host.GetComponentsInChildren<Button>().Single(b=>b.name=="CloseReadonlyCardDetails").onClick.Invoke();RequireSeparateButtons(host);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,0)] [TestCase(1662.77f,1247.08f,0)] [TestCase(2199.64f,942.70f,0)]
        [TestCase(1920f,1080f,1)] [TestCase(1662.77f,1247.08f,1)] [TestCase(2199.64f,942.70f,1)]
        [TestCase(1920f,1080f,2)] [TestCase(1662.77f,1247.08f,2)] [TestCase(2199.64f,942.70f,2)]
        [TestCase(1920f,1080f,3)] [TestCase(1662.77f,1247.08f,3)] [TestCase(2199.64f,942.70f,3)]
        [TestCase(1920f,1080f,4)] [TestCase(1662.77f,1247.08f,4)] [TestCase(2199.64f,942.70f,4)]
        [TestCase(1920f,1080f,5)] [TestCase(1662.77f,1247.08f,5)] [TestCase(2199.64f,942.70f,5)]
        public void 長い説明条件エラーは保存や選択をせず全文を読み再表示後の古い操作を拒否する(float width,float height,int mode)
        {
            var root=new GameObject("OverflowTextCanvas",typeof(RectTransform),typeof(Canvas));root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(1920,1080);
            try{
                var host=new GameObject("OverflowTextView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();
                var font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");view.Initialize(font,_=>{},()=>{},()=>{},()=>{});
                string condition=string.Concat(Enumerable.Repeat("ながいダンジョンをクリア / ",35))+"サイゴのジョウケン";
                string error=string.Join("\n",Enumerable.Range(0,40).Select(n=>"ホゾンにシッパイしました。ケンショウヨウのセツメイ "+n))+"\nサイゴのエラー";int calls=0;System.Action no=()=>calls++;
                void Render(){if(mode==2||mode==5)view.RenderStyleSelection(new[]{"キホン",condition},new[]{true,false},0,_=>no(),no,no,mode==2,mode==2?error:null,no);else if(mode==3)view.RenderTokenExchange(new ClearReturnProfile(),null,true,error,_=>no(),no,no,no,no);else view.RenderDungeonSelection(new[]{"テスト","テスト"},new[]{true,false},0,_=>no(),no,no,mode==1,mode==1?error:null,no,styleName:mode==0?condition:"キホン",unlockConditions:new[]{"",condition});}
                Render();string name=mode==0||mode==1?"DungeonSelectionHelpDetails":mode==2?"StyleSelectionHelpDetails":mode==3?"ExchangeBalanceDetails":mode==4?"DungeonChoice_1Details":"StyleChoice_1Details";
                var trigger=host.GetComponentsInChildren<Button>().Single(b=>b.name==name);RequireInside(viewport,(RectTransform)trigger.transform);Assert.IsTrue(trigger.interactable);
                if(mode>=4)Assert.IsFalse(trigger.transform.parent.GetComponent<Button>().interactable);
                var staleOpen=trigger.onClick;trigger.onClick.Invoke();Assert.IsTrue(view.HasMenuModal);Assert.AreEqual(0,calls);
                var scroll=host.GetComponentInChildren<ScrollRect>();var body=scroll.content.GetComponent<Text>();Assert.AreSame(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),body.font);Assert.IsFalse(body.supportRichText);Assert.IsNull(body.GetComponent<CardAttackPropertyIcons>());
                StringAssert.Contains(mode>=1&&mode<=3?"サイゴのエラー":"サイゴのジョウケン",body.text);
                viewport.sizeDelta=new Vector2(width,height);typeof(ClearReturnView).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Canvas.ForceUpdateCanvases();Assert.GreaterOrEqual(scroll.content.rect.height,body.preferredHeight);
                if(mode>=1&&mode<=3)Assert.Greater(scroll.content.rect.height,scroll.viewport.rect.height);
                RequireReadingEnd(scroll,body);
                var close=host.GetComponentsInChildren<Button>().Single(b=>b.name=="CloseReadonlyCardDetails");RequireInside(viewport,(RectTransform)close.transform);var staleClose=close.onClick;close.onClick.Invoke();Assert.IsFalse(view.HasMenuModal);Assert.AreEqual(0,calls);
                trigger.onClick.Invoke();Assert.IsTrue(view.HasMenuModal);Render();Assert.IsFalse(view.HasMenuModal);Assert.DoesNotThrow(()=>staleClose.Invoke());Assert.DoesNotThrow(()=>staleOpen.Invoke());Assert.IsFalse(view.HasMenuModal);Assert.AreEqual(0,calls);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f)] [TestCase(1662.77f,1247.08f)] [TestCase(2199.64f,942.70f)]
        public void 一行に収まる長めの説明も右上の補助操作と重ならず全文を保つ(float width,float height)
        {
            var root=new GameObject("HelpOverlapCanvas",typeof(RectTransform),typeof(Canvas));root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;((RectTransform)root.transform).sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("HelpOverlapView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();view.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});
                view.RenderDungeonSelection(new[]{"テスト"},new[]{true},0,_=>{},()=>{},()=>{},false,null,()=>{},styleName:string.Concat(Enumerable.Repeat("ながい",20)));
                var auxiliary=new GameObject("ExistingAuxiliary",typeof(RectTransform));auxiliary.transform.SetParent(root.transform,false);var ar=(RectTransform)auxiliary.transform;ar.anchorMin=ar.anchorMax=Vector2.one;ar.anchoredPosition=new Vector2(-310,-160);ar.sizeDelta=new Vector2(300,60);Canvas.ForceUpdateCanvases();
                Rect Bounds(RectTransform rect){var c=new Vector3[4];rect.GetWorldCorners(c);return Rect.MinMaxRect(c.Min(x=>x.x),c.Min(x=>x.y),c.Max(x=>x.x),c.Max(x=>x.y));}
                var label=host.GetComponentsInChildren<Text>().Single(t=>t.name=="DungeonSelectionHelp");Assert.IsFalse(Bounds(label.rectTransform).Overlaps(Bounds(ar)));Assert.AreEqual(label.text.Length,label.cachedTextGenerator.characterCountVisible);
                foreach(var button in host.GetComponentsInChildren<Button>().Where(b=>b.name.EndsWith("Details")))Assert.IsFalse(Bounds((RectTransform)button.transform).Overlaps(Bounds(ar)));
            }finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void 全文入口が消えた後は外部保存でなく画面の既定選択へ戻る()
        {
            var root=new GameObject("RemovedDetailsFocus",typeof(RectTransform),typeof(Canvas));root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);GameObject events=null;
            if(UnityEngine.EventSystems.EventSystem.current==null)events=new GameObject("FocusEvents",typeof(UnityEngine.EventSystems.EventSystem));
            try{
                var host=new GameObject("RemovedDetailsView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});
                var outside=new GameObject("ExternalSave",typeof(RectTransform),typeof(Button));outside.transform.SetParent(root.transform,false);((RectTransform)outside.transform).anchoredPosition=new Vector2(-700,450);view.ConfigureMenuNavigation(()=>new[]{outside.GetComponent<Button>()});int calls=0;
                view.RenderStyleSelection(new[]{"キホン"},new[]{true},0,_=>calls++,()=>calls++,()=>calls++,true,string.Join("\n",Enumerable.Repeat("ホゾンエラー",40)),()=>calls++);
                host.GetComponentsInChildren<Button>().Single(b=>b.name=="StyleSelectionHelpDetails").onClick.Invoke();host.GetComponentsInChildren<Button>().Single(b=>b.name=="CloseReadonlyCardDetails").onClick.Invoke();
                view.RenderStyleSelection(new[]{"キホン"},new[]{true},0,_=>calls++,()=>calls++,()=>calls++,false,null,()=>calls++);
                var menu=(Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(view);Assert.AreEqual("StyleChoice_0",menu.FocusName);Assert.AreEqual(0,calls);
            }finally{Object.DestroyImmediate(root);if(events!=null)Object.DestroyImmediate(events);}
        }
        [TestCase(1920f,1080f,false)] [TestCase(1662.77f,1247.08f,false)] [TestCase(2199.64f,942.70f,false)]
        [TestCase(1920f,1080f,true)] [TestCase(1662.77f,1247.08f,true)] [TestCase(2199.64f,942.70f,true)]
        public void デッキ削除確認は長い対象名と警告を分離し取消後の古い操作を拒否する(float width,float height,bool longName)
        {
            var root=new GameObject("DeleteNameCanvas",typeof(RectTransform),typeof(Canvas));root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("DeleteNameView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();view.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});
                string name=longName?string.Concat(Enumerable.Repeat("ながいなまえ",120))+"サイゴのナマエ":"テスト";var p=new ClearReturnProfile{SavedDecks=new[]{new SavedDepartureDeck{Id="target",Name=name}}};int deletes=0;System.Action no=()=>{};
                void Render()=>view.RenderSavedDeckMenu(p,null,false,no,_=>{},_=>{},_=>{},_=>{},no,no,deleting:"target",confirmDelete:()=>deletes++);
                Render();Canvas.ForceUpdateCanvases();var warning=host.GetComponentsInChildren<Text>().Single(t=>t.name=="DeleteDeckWarning");Assert.AreEqual(warning.text.Length,warning.cachedTextGenerator.characterCountVisible);StringAssert.Contains("このデッキを",warning.text);RequireInside(viewport,warning.rectTransform);
                var body=host.GetComponentsInChildren<Text>().Single(t=>t.name=="DeleteDeckName");Assert.AreEqual(name,body.text);Assert.IsFalse(body.supportRichText);var scroll=host.GetComponentInChildren<ScrollRect>();Assert.AreEqual(longName,scroll!=null);if(scroll!=null){Assert.GreaterOrEqual(scroll.content.rect.height,body.preferredHeight);scroll.verticalNormalizedPosition=0;Assert.AreEqual(0,scroll.verticalNormalizedPosition,.01f);RequireInside(viewport,scroll.viewport);}
                var confirm=host.GetComponentsInChildren<Button>().Single(b=>b.name=="ConfirmDeleteDeck");var cancel=host.GetComponentsInChildren<Button>().Single(b=>b.name=="CancelDeleteDeck");RequireInside(viewport,(RectTransform)confirm.transform);RequireInside(viewport,(RectTransform)cancel.transform);var oldConfirm=confirm.onClick;var oldCancel=cancel.onClick;cancel.onClick.Invoke();Assert.AreEqual(0,deletes);Assert.AreEqual(name,p.SavedDecks.Single().Name);Assert.IsFalse(view.HasMenuModal);var current=host.transform.GetChild(0);oldConfirm.Invoke();oldCancel.Invoke();Assert.AreSame(current,host.transform.GetChild(0));Assert.AreEqual(0,deletes);
                Render();var pending=host.GetComponentsInChildren<Button>().Single(b=>b.name=="ConfirmDeleteDeck").onClick;view.RenderStyleSelection(new[]{"キホン"},new[]{true},0,_=>{},no,no,false,null,no);pending.Invoke();Assert.AreEqual(0,deletes);Assert.IsNull(host.GetComponentInChildren<ScrollRect>());
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,false,false)] [TestCase(1662.77f,1247.08f,false,false)] [TestCase(2199.64f,942.70f,false,false)]
        [TestCase(1920f,1080f,true,false)] [TestCase(1662.77f,1247.08f,true,false)] [TestCase(2199.64f,942.70f,true,false)]
        [TestCase(1920f,1080f,false,true)] [TestCase(1662.77f,1247.08f,false,true)] [TestCase(2199.64f,942.70f,false,true)]
        [TestCase(1920f,1080f,true,true)] [TestCase(1662.77f,1247.08f,true,true)] [TestCase(2199.64f,942.70f,true,true)]
        public void 保存デッキの長文エラーは比率変更後も全文を読め保存操作を起こさない(float width,float height,bool pending,bool empty)
        {
            var root=new GameObject("SavedErrorCanvas",typeof(RectTransform),typeof(Canvas));root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(1920,1080);
            try{
                var host=new GameObject("SavedErrorView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();var font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");view.Initialize(font,_=>{},()=>{},()=>{},()=>{});
                var auxiliary=new System.Collections.Generic.List<Button>();
                foreach(bool leftSide in new[]{true,false}){var o=new GameObject(leftSide?"ExistingNewGame":"ExistingCollection",typeof(RectTransform),typeof(Button));o.transform.SetParent(root.transform,false);var ar=(RectTransform)o.transform;ar.anchorMin=ar.anchorMax=new Vector2(leftSide?0:1,1);ar.anchoredPosition=new Vector2(leftSide?580:-310,-85);ar.sizeDelta=new Vector2(leftSide?280:300,60);auxiliary.Add(o.GetComponent<Button>());}view.ConfigureMenuNavigation(()=>auxiliary);
                var p=new ClearReturnProfile{SavedDecks=empty?new SavedDepartureDeck[0]:new[]{new SavedDepartureDeck{Id="fixture",Name="テスト"}}};int calls=0;System.Action no=()=>calls++;
                string error=string.Join("\n",Enumerable.Repeat("ホゾンエラーのながいセツメイ",40))+"\nサイゴのエラー";
                void Render(string message)=>view.RenderSavedDeckMenu(p,message,pending,no,_=>no(),_=>no(),_=>no(),_=>no(),no,no,reload:no);
                Render(error);var trigger=host.GetComponentsInChildren<Button>().Single(b=>b.name=="SavedDeckErrorDetails");var staleOpen=trigger.onClick;trigger.onClick.Invoke();Assert.IsTrue(view.HasMenuModal);
                var scroll=host.GetComponentInChildren<ScrollRect>();var body=scroll.content.GetComponent<Text>();StringAssert.EndsWith("サイゴのエラー",body.text);Assert.AreSame(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),body.font);Assert.IsFalse(body.supportRichText);Assert.IsNull(body.GetComponent<CardAttackPropertyIcons>());
                viewport.sizeDelta=new Vector2(width,height);typeof(ClearReturnView).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Canvas.ForceUpdateCanvases();Assert.GreaterOrEqual(scroll.content.rect.height,body.preferredHeight);scroll.verticalNormalizedPosition=0;Assert.AreEqual(0,scroll.verticalNormalizedPosition,.01f);
                var close=host.GetComponentsInChildren<Button>().Single(b=>b.name=="CloseReadonlyCardDetails");RequireInside(viewport,(RectTransform)close.transform);var staleClose=close.onClick;close.onClick.Invoke();RequireInside(viewport,(RectTransform)trigger.transform);
                var title=host.GetComponentsInChildren<Text>().Single(t=>t.name=="SavedDeckTitle");RequireInside(viewport,title.rectTransform);Assert.AreEqual(title.text.Length,title.cachedTextGenerator.characterCountVisible);Assert.AreEqual(36,title.fontSize);Assert.IsFalse(title.resizeTextForBestFit);
                var titlePoints=title.cachedTextGenerator.verts.Select(v=>viewport.InverseTransformPoint(title.rectTransform.TransformPoint(v.position/title.pixelsPerUnit))).ToArray();
                foreach(var button in auxiliary){var corners=new Vector3[4];((RectTransform)button.transform).GetWorldCorners(corners);var points=corners.Select(viewport.InverseTransformPoint).ToArray();Assert.IsTrue(titlePoints.Max(v=>v.x)<points.Min(v=>v.x)||titlePoints.Min(v=>v.x)>points.Max(v=>v.x),"タイトルと既存補助操作の描画非重複");}
                var hint=host.GetComponentsInChildren<Text>().SingleOrDefault(t=>t.name=="SavedDeckEmpty");Assert.AreEqual(empty,hint!=null);if(hint!=null){StringAssert.Contains("まだありません",hint.text);Assert.AreEqual(hint.text.Length,hint.cachedTextGenerator.characterCountVisible);RequireInside(viewport,hint.rectTransform);}
                Render(null);Canvas.ForceUpdateCanvases();var help=host.GetComponentsInChildren<Text>().Single(t=>t.name=="SavedDeckHelp");Assert.AreEqual(help.text.Length,help.cachedTextGenerator.characterCountVisible);RequireInside(viewport,help.rectTransform);var drawnRight=help.cachedTextGenerator.verts.Max(v=>viewport.InverseTransformPoint(help.rectTransform.TransformPoint(v.position/help.pixelsPerUnit)).x);Assert.LessOrEqual(drawnRight,viewport.rect.xMax-400,"空白のRectでなく描画文字が右上操作を避ける");staleOpen.Invoke();staleClose.Invoke();Assert.IsFalse(view.HasMenuModal);Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(b=>b.name=="SavedDeckErrorDetails"));Assert.AreEqual(0,calls);Assert.AreEqual(empty?0:1,p.SavedDecks.Length);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(.3333333f)] [TestCase(2f)]
        public void 保存デッキの説明は起動時倍率によらず比率変更後も補助操作へ重ならない(float scale)
        {
            var root=new GameObject("SavedHelpScaleCanvas",typeof(RectTransform),typeof(Canvas));var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.scaleFactor=scale;var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(1920,1080);
            try{
                var host=new GameObject("SavedHelpScaleView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();view.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});
                view.RenderSavedDeckMenu(new ClearReturnProfile(),null,false,()=>{},_=>{},_=>{},_=>{},_=>{},()=>{},()=>{});
                viewport.sizeDelta=new Vector2(1662.77f,1247.08f);canvas.scaleFactor=.8660254f;typeof(ClearReturnView).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Canvas.ForceUpdateCanvases();
                var help=host.GetComponentsInChildren<Text>().Single(t=>t.name=="SavedDeckHelp");Assert.AreEqual(help.text.Length,help.cachedTextGenerator.characterCountVisible);var drawnRight=help.cachedTextGenerator.verts.Max(v=>viewport.InverseTransformPoint(help.rectTransform.TransformPoint(v.position/help.pixelsPerUnit)).x);Assert.Less(drawnRight,viewport.rect.xMax-460,"右上装備操作の左端より手前へ描画する");Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(b=>b.name=="SavedDeckHelpDetails"));
            }finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void 空の保存デッキは消えた行から新規へ戻り有効な操作と再試行の優先を保つ()
        {
            var root=new GameObject("SavedFocusCanvas",typeof(RectTransform),typeof(Canvas));root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);GameObject events=null;if(UnityEngine.EventSystems.EventSystem.current==null){events=new GameObject("SavedEvents",typeof(UnityEngine.EventSystems.EventSystem));var es=events.GetComponent<UnityEngine.EventSystems.EventSystem>();typeof(UnityEngine.EventSystems.EventSystem).GetMethod("OnEnable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(es,null);UnityEngine.EventSystems.EventSystem.current=es;}
            try{
                var host=new GameObject("SavedFocusView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});int calls=0;System.Action no=()=>calls++;
                var outside=new GameObject("ExternalSavedAction",typeof(RectTransform),typeof(Button));outside.transform.SetParent(root.transform,false);view.ConfigureMenuNavigation(()=>new[]{outside.GetComponent<Button>()});
                void Render(bool empty,bool pending=false,string error=null)=>view.RenderSavedDeckMenu(new ClearReturnProfile{SavedDecks=empty?new SavedDepartureDeck[0]:new[]{new SavedDepartureDeck{Id="fixture",Name="テスト"}}},error,pending,no,_=>no(),_=>no(),_=>no(),_=>no(),no,no,reload:no);
                string Focus()=>((Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(view)).FocusName;
                Render(false);host.GetComponentsInChildren<Button>().Single(b=>b.name=="EditDeck_fixture").Select();Render(true);Assert.AreEqual("NewSavedDeck",Focus());
                host.GetComponentsInChildren<Button>().Single(b=>b.name=="ReloadSavedDecks").Select();Assert.AreEqual("ReloadSavedDecks",UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject?.name,"再表示前の選択状態");Render(true);Assert.AreEqual("ReloadSavedDecks",Focus());outside.GetComponent<Button>().Select();Render(true);Assert.AreEqual("ExternalSavedAction",Focus());
                Render(true,true,string.Join("\n",Enumerable.Repeat("ホゾンエラー",40)));Assert.AreEqual("RetrySavedDeckSave",Focus());host.GetComponentsInChildren<Button>().Single(b=>b.name=="SavedDeckErrorDetails").onClick.Invoke();host.GetComponentsInChildren<Button>().Single(b=>b.name=="CloseReadonlyCardDetails").onClick.Invoke();Render(true);Assert.AreEqual("NewSavedDeck",Focus());Assert.AreEqual(0,calls);
            }finally{Object.DestroyImmediate(root);if(events!=null){typeof(UnityEngine.EventSystems.EventSystem).GetMethod("OnDisable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(events.GetComponent<UnityEngine.EventSystems.EventSystem>(),null);Object.DestroyImmediate(events);}}
        }
        [TestCase(1920f,1080f,false)] [TestCase(1662.77f,1247.08f,false)] [TestCase(2199.64f,942.70f,false)]
        [TestCase(1920f,1080f,true)] [TestCase(1662.77f,1247.08f,true)] [TestCase(2199.64f,942.70f,true)]
        public void 長い保存デッキ名は業務操作せず全文を読み閉じた後の操作を拒否する(float width,float height,bool pending)
        {
            var root=new GameObject("SavedNameCanvas",typeof(RectTransform),typeof(Canvas));root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("SavedNameView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();var font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");v.Initialize(font,_=>{},()=>{},()=>{},()=>{});int calls=0;System.Action no=()=>calls++;var name=string.Concat(Enumerable.Repeat("ながいデッキのなまえ",50))+"サイゴのナマエ";var p=new ClearReturnProfile{SavedDecks=new[]{new SavedDepartureDeck{Id="long",Name=name},new SavedDepartureDeck{Id="short",Name="テスト"}}};
                void Render()=>v.RenderSavedDeckMenu(p,null,pending,no,_=>no(),_=>no(),_=>no(),_=>no(),no,no);
                Render();var trigger=host.GetComponentsInChildren<Button>().Single(b=>b.name=="SavedDeckName_longDetails");Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(b=>b.name=="SavedDeckName_shortDetails"));RequireSeparateButtons(host);RequireInside(viewport,(RectTransform)trigger.transform);var staleOpen=trigger.onClick;trigger.onClick.Invoke();
                var scroll=host.GetComponentInChildren<ScrollRect>();var body=scroll.content.GetComponent<Text>();StringAssert.Contains(name,body.text);Assert.AreSame(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),body.font);Assert.IsFalse(body.supportRichText);Assert.GreaterOrEqual(scroll.content.rect.height,body.preferredHeight);RequireReadingEnd(scroll,body);
                var close=host.GetComponentsInChildren<Button>().Single(b=>b.name=="CloseReadonlyCardDetails");var staleClose=close.onClick;close.onClick.Invoke();Render();staleOpen.Invoke();staleClose.Invoke();Assert.IsFalse(v.HasMenuModal);Assert.AreEqual(0,calls);Assert.AreEqual(name,p.SavedDecks[0].Name);
            }finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void 保存デッキのページ端は反対のページ操作へ戻り古い操作を再実行しない()
        {
            var root=new GameObject("SavedPageCanvas",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);
            try{
                var v=root.AddComponent<ClearReturnView>();v.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});int calls=0;System.Action no=()=>calls++;v.RenderSavedDeckMenu(new ClearReturnProfile{SavedDecks=Enumerable.Range(0,11).Select(i=>new SavedDepartureDeck{Id="d"+i,Name=i==0?string.Concat(Enumerable.Repeat("ながいなまえ",60)):"テスト "+i}).ToArray()},null,false,no,_=>no(),_=>no(),_=>no(),_=>no(),no,no);
                Button Find(string name)=>root.GetComponentsInChildren<Button>().Single(b=>b.name==name);string Focus()=>((Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v)).FocusName;string Page()=>root.GetComponentsInChildren<Text>().Single(t=>t.name=="SavedDeckPage").text;
                var modalPage=Find("NextSavedDeckPage").onClick;Find("SavedDeckName_d0Details").onClick.Invoke();modalPage.Invoke();Assert.IsTrue(v.HasMenuModal);Assert.AreEqual("1/3",Page());Find("CloseReadonlyCardDetails").onClick.Invoke();
                for(int repeat=0;repeat<2;repeat++){
                    var stale=Find("NextSavedDeckPage").onClick;stale.Invoke();Assert.AreEqual("2/3",Page());Assert.AreEqual("NextSavedDeckPage",Focus());stale.Invoke();Assert.AreEqual("2/3",Page());Find("NextSavedDeckPage").onClick.Invoke();Assert.AreEqual("3/3",Page());Assert.AreEqual("PreviousSavedDeckPage",Focus());Find("PreviousSavedDeckPage").onClick.Invoke();Assert.AreEqual("2/3",Page());Find("PreviousSavedDeckPage").onClick.Invoke();Assert.AreEqual("1/3",Page());Assert.AreEqual("NextSavedDeckPage",Focus());
                }
                Assert.AreEqual(0,calls);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,false)] [TestCase(1662.77f,1247.08f,false)] [TestCase(2199.64f,942.70f,false)]
        [TestCase(1920f,1080f,true)] [TestCase(1662.77f,1247.08f,true)] [TestCase(2199.64f,942.70f,true)]
        public void 長いデッキ名の入力は記号を保持し取消再表示後の古い操作を拒否する(float width,float height,bool pending)
        {
            var root=new GameObject("NameEditCanvas",typeof(RectTransform),typeof(Canvas));root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("NameEditView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();var font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");v.Initialize(font,_=>{},()=>{},()=>{},()=>{});string original="<b>"+string.Concat(Enumerable.Repeat("ながいデッキのなまえ",25))+"サイゴ</b>",draft=original;int renamed=0,actions=0;System.Action no=()=>actions++;
                var extras=new System.Collections.Generic.List<Button>();foreach(bool left in new[]{true,false}){var o=new GameObject("Toolbar",typeof(RectTransform),typeof(Button));o.transform.SetParent(root.transform,false);var ar=(RectTransform)o.transform;ar.anchorMin=ar.anchorMax=new Vector2(left?0:1,1);ar.anchoredPosition=new Vector2(left?580:-310,-85);ar.sizeDelta=new Vector2(left?280:300,60);extras.Add(o.GetComponent<Button>());}v.ConfigureMenuNavigation(()=>extras);
                void Render(bool discard)=>v.RenderOwnedDeparture(new ClearReturnProfile(),new Card[0],new Card[0],null,true,(_,__)=>no(),no,_=>no(),no,discard,save:no,deckName:draft,rename:value=>{draft=value;renamed++;},pending:pending,retrySave:no);
                Render(false);Canvas.ForceUpdateCanvases();var input=host.GetComponentInChildren<InputField>();Assert.AreEqual(original,input.text);Assert.IsFalse(input.textComponent.supportRichText);Assert.AreSame(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),input.textComponent.font);Assert.IsNotNull(input.GetComponent<RectMask2D>());RequireInside(viewport,(RectTransform)input.transform);RequireInside((RectTransform)input.transform,input.textComponent.rectTransform);
                var title=host.GetComponentsInChildren<Text>().Single(t=>t.name=="DepartureTitle");Assert.AreEqual(title.text.Length,title.cachedTextGenerator.characterCountVisible);RequireInside(viewport,title.rectTransform);
                var oldName=input.onValueChanged;var oldSave=host.GetComponentsInChildren<Button>().Single(b=>b.name=="SaveNamedDeck").onClick;oldName.Invoke("<b>ひらがなABC</b>");Assert.AreEqual(pending?original:"<b>ひらがなABC</b>",draft);Assert.AreEqual(pending?0:1,renamed);
                Render(true);var oldResume=host.GetComponentsInChildren<Button>().Single(b=>b.name=="KeepEditingDeparture").onClick;oldName.Invoke("フルイナマエ");oldSave.Invoke();Assert.AreEqual(pending?0:1,renamed);Assert.AreEqual(0,actions);
                draft=original;Render(false);oldName.Invoke("フルイナマエ");oldSave.Invoke();oldResume.Invoke();Assert.AreEqual(original,draft);Assert.AreEqual(original,host.GetComponentInChildren<InputField>().text);Assert.AreEqual(0,actions);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f)] [TestCase(1662.77f,1247.08f)] [TestCase(2199.64f,942.70f)]
        public void デッキ名の文字境界と入力確定と旧名の段階削除を同じ上限で扱う(float width,float height)
        {
            var root=new GameObject("NameLimitCanvas",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("NameLimitView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();v.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});
                string name=new string('ヴ',16),draft=name;int calls=0;System.Action no=()=>{};void Render(string original=null)=>v.RenderOwnedDeparture(new ClearReturnProfile(),new Card[0],new Card[0],null,true,(_,__)=>{},no,_=>{},no,false,save:()=>calls++,deckName:draft,rename:x=>draft=x,persistedDeckName:original);
                Render();var input=host.GetComponentInChildren<InputField>();var save=host.GetComponentsInChildren<Button>().Single(b=>b.name=="SaveNamedDeck");Assert.IsTrue(v.CanUseDeckName(name));input.text=name+"ヴ";Assert.AreEqual(name,input.text);Assert.AreEqual(name,draft);input.onEndEdit.Invoke(name+"ヴ");Assert.AreEqual(name,input.text);
                string composed=string.Concat(Enumerable.Repeat("か\u3099",8));input.selectionAnchorPosition=0;input.selectionFocusPosition=input.text.Length;
                var append=typeof(SavedDeckNameInputField).GetMethod("Append",BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{typeof(string)},null);append.Invoke(input,new object[]{composed});input.onEndEdit.Invoke(composed);Assert.AreEqual(composed,draft);Assert.AreEqual(composed,input.text);input.selectionAnchorPosition=0;input.selectionFocusPosition=input.text.Length;append.Invoke(input,new object[]{string.Concat(Enumerable.Repeat("か\u3099",17))});Assert.AreEqual(composed,input.text);Assert.AreEqual(composed,draft);
                input.selectionAnchorPosition=0;input.selectionFocusPosition=input.text.Length;var appendChar=typeof(SavedDeckNameInputField).GetMethod("Append",BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{typeof(char)},null);appendChar.Invoke(input,new object[]{'\uD83D'});append.Invoke(input,new object[]{"A"});appendChar.Invoke(input,new object[]{'\uDE00'});Assert.AreEqual("A",input.text);input.text=composed;
                input.text="B";input.onEndEdit.Invoke("B");((SavedDeckNameInputField)input).FocusStarted?.Invoke();input.text="C";
                var canceled=typeof(InputField).GetField("m_WasCanceled",BindingFlags.Instance|BindingFlags.NonPublic);canceled.SetValue(input,true);input.onEndEdit.Invoke("B");canceled.SetValue(input,false);Assert.AreEqual("B",draft);Assert.AreEqual("B",input.text);
                save.onClick.Invoke();Assert.AreEqual(1,calls);
                string legacy=new string('ヴ',40);draft=legacy;Render(legacy);input=host.GetComponentInChildren<InputField>();save=host.GetComponentsInChildren<Button>().Single(b=>b.name=="SaveNamedDeck");Assert.AreEqual(legacy,input.text);Assert.IsTrue(save.interactable);save.onClick.Invoke();Assert.AreEqual(2,calls);
                input.text=new string('ヴ',39);Assert.AreEqual(39,draft.Length);Assert.IsFalse(save.interactable);save.onClick.Invoke();Assert.AreEqual(2,calls);input.onEndEdit.Invoke(legacy);Assert.AreEqual(legacy,draft);Assert.IsTrue(save.interactable);input.text=new string('ヴ',39);var oldEnd=input.onEndEdit;
                draft=legacy;Render(legacy);oldEnd.Invoke("フルイ");Assert.AreEqual(legacy,draft);Assert.AreEqual(legacy,host.GetComponentInChildren<InputField>().text);RequireInside((RectTransform)root.transform,(RectTransform)host.GetComponentInChildren<InputField>().transform);
                string literal="<b>なまえ</b>";var profile=new ClearReturnProfile{SavedDecks=new[]{new SavedDepartureDeck{Id="literal",Name=literal}}};v.RenderSavedDeckMenu(profile,null,false,no,_=>{},_=>{},_=>{},_=>{},no,no);var row=host.GetComponentsInChildren<Text>().Single(t=>t.name=="SavedDeckRow_literal");Assert.IsFalse(row.supportRichText);StringAssert.Contains(literal,row.text);Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(b=>b.name=="SavedDeckName_literalDetails"));
            }finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void 名前変更callback未指定でも入力と破棄確認の寿命を保つ()
        {
            var root=new GameObject("NullableRename",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);
            try{var v=root.AddComponent<ClearReturnView>();v.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});int calls=0;System.Action no=()=>calls++;void Render(bool discard)=>v.RenderOwnedDeparture(new ClearReturnProfile(),new Card[0],new Card[0],null,true,(_,__)=>{},no,_=>no(),no,discard,save:no,deckName:"テスト");Render(false);Assert.DoesNotThrow(()=>root.GetComponentInChildren<InputField>().text="なまえ");Render(true);var stale=root.GetComponentsInChildren<Button>().Single(b=>b.name=="DiscardDepartureDraft").onClick;Render(false);stale.Invoke();Assert.AreEqual(0,calls);}finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,false)] [TestCase(1662.77f,1247.08f,false)] [TestCase(2199.64f,942.70f,false)]
        [TestCase(1920f,1080f,true)] [TestCase(1662.77f,1247.08f,true)] [TestCase(2199.64f,942.70f,true)]
        public void 長い編成エラーと未解決カード行を業務操作せず読みボタン領域を分離する(float width,float height,bool pending)
        {
            var root=new GameObject("DraftBoundaryCanvas",typeof(RectTransform),typeof(Canvas));root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("DraftBoundaryView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();v.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});
                string name=string.Concat(Enumerable.Repeat("ながいカードのなまえ",40))+"サイゴのナマエ",error=string.Join("\n",Enumerable.Repeat("ながいヘンセイエラー",40))+"\nサイゴのエラー";var card=new Card("known",name,1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,"テスト");var profile=new ClearReturnProfile{Owned=new[]{new OwnedCardCount{Id="known",Name=name,Count=2},new OwnedCardCount{Id="unknown",Name=name,Count=2},new OwnedCardCount{Id="short",Name="テスト",Count=1}}};int calls=0;System.Action no=()=>calls++;
                void Render()=>v.RenderOwnedDeparture(profile,new[]{card,null,card},new[]{card},error,false,(_,__)=>no(),no,_=>no(),no,false,save:no,deckName:"テスト",rename:_=>no(),pending:pending,retrySave:no);
                Render();Canvas.ForceUpdateCanvases();RequireSeparateButtons(host);Assert.IsFalse(host.GetComponentsInChildren<Button>().Single(b=>b.name=="DepartureDetails_1").interactable);Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(b=>b.name=="DepartureRow_2Details"));
                var row=host.GetComponentsInChildren<Text>().Single(t=>t.name=="DepartureCard_2");var details=host.GetComponentsInChildren<Button>().Single(b=>b.name=="DepartureDetails_2");var corners=new Vector3[4];row.rectTransform.GetWorldCorners(corners);var right=corners.Max(p=>p.x);((RectTransform)details.transform).GetWorldCorners(corners);Assert.Less(right,corners.Min(p=>p.x));
                foreach(string triggerName in new[]{"DepartureValidationDetails","DepartureRow_0Details","DepartureRow_1Details"}){
                    var trigger=host.GetComponentsInChildren<Button>().Single(b=>b.name==triggerName);RequireInside(viewport,(RectTransform)trigger.transform);var oldOpen=trigger.onClick;trigger.onClick.Invoke();var scroll=host.GetComponentInChildren<ScrollRect>();var body=scroll.content.GetComponent<Text>();StringAssert.Contains(triggerName=="DepartureValidationDetails"?"サイゴのエラー":"サイゴのナマエ",body.text);if(triggerName=="DepartureRow_1Details")StringAssert.Contains("定義未解決",body.text);Assert.IsNull(body.GetComponent<CardAttackPropertyIcons>());Assert.GreaterOrEqual(scroll.content.rect.height,body.preferredHeight);scroll.verticalNormalizedPosition=0;
                    var close=host.GetComponentsInChildren<Button>().Single(b=>b.name=="CloseReadonlyCardDetails");var oldClose=close.onClick;close.onClick.Invoke();Render();oldOpen.Invoke();oldClose.Invoke();Assert.IsFalse(v.HasMenuModal);Assert.AreEqual(0,calls);
                }
                if(pending){var menu=(Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v);Assert.AreEqual("RetrySavedDeckSave",menu.FocusName);}Assert.AreEqual(2,profile.Owned[0].Count);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,false)] [TestCase(1662.77f,1247.08f,false)] [TestCase(2199.64f,942.70f,false)]
        [TestCase(1920f,1080f,true)] [TestCase(1662.77f,1247.08f,true)] [TestCase(2199.64f,942.70f,true)]
        public void 編成のページ端と取消確認の焦点を保ち全文の背面や古い操作を拒否する(float width,float height,bool named)
        {
            var root=new GameObject("DraftSwitchCanvas",typeof(RectTransform),typeof(Canvas));root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;((RectTransform)root.transform).sizeDelta=new Vector2(width,height);GameObject events=null;
            if(UnityEngine.EventSystems.EventSystem.current==null){events=new GameObject("DraftSwitchEvents",typeof(UnityEngine.EventSystems.EventSystem));var es=events.GetComponent<UnityEngine.EventSystems.EventSystem>();typeof(UnityEngine.EventSystems.EventSystem).GetMethod("OnEnable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(es,null);UnityEngine.EventSystems.EventSystem.current=es;}
            try{
                var host=new GameObject("DraftSwitchView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();v.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});int calls=0;System.Action no=()=>calls++;string name=string.Concat(Enumerable.Repeat("ながいなまえ",60));var owned=Enumerable.Range(0,13).Select(i=>new OwnedCardCount{Id="c"+i,Name=name,Count=2}).ToArray();var cards=owned.Select(o=>new Card(o.Id,o.Name,1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,"テスト")).ToArray();
                void Render(bool discard)=>v.RenderOwnedDeparture(new ClearReturnProfile{Owned=owned},cards,new[]{cards[0]},string.Join("\n",Enumerable.Repeat("エラー",40)),true,(_,__)=>no(),no,d=>{if(d)no();else Render(true);},()=>Render(false),discard,save:named?no:null,deckName:"テスト",rename:_=>no());
                Button Find(string n)=>host.GetComponentsInChildren<Button>().Single(b=>b.name==n);void Press(string n){var b=Find(n);b.Select();b.onClick.Invoke();}string Page()=>host.GetComponentsInChildren<Text>().Single(t=>t.name=="DeparturePage").text;string Focus()=>v.HasMenuModal?UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject.name:((Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v)).FocusName;
                Render(false);
                for(int repeat=0;repeat<2;repeat++){
                    var oldPage=Find("NextDeparturePage").onClick;var oldInfo=Find("DepartureRow_0Details").onClick;Press("DepartureRow_0Details");oldPage.Invoke();oldInfo.Invoke();Assert.IsTrue(v.HasMenuModal);Assert.AreEqual("1/3",Page());var oldClose=Find("CloseReadonlyCardDetails").onClick;Press("CloseReadonlyCardDetails");Assert.AreEqual("DepartureRow_0Details",Focus());
                    Press("CloseOwnedDeparture");Assert.IsNotNull(host.GetComponentInChildren<Olca.Presentation.Management.ConfirmationDialog>().transform.Find("DepartureDiscardContents"));oldPage.Invoke();oldInfo.Invoke();oldClose.Invoke();Assert.IsTrue(v.HasMenuModal);Assert.AreEqual("KeepEditingDeparture",Focus());Press("KeepEditingDeparture");Assert.AreEqual("CloseOwnedDeparture",Focus());Assert.AreEqual("1/3",Page());
                    Press("NextDeparturePage");Assert.AreEqual("NextDeparturePage",Focus());Press("NextDeparturePage");Assert.AreEqual("3/3",Page());Assert.AreEqual("PreviousDeparturePage",Focus());oldPage.Invoke();Assert.AreEqual("3/3",Page());Press("PreviousDeparturePage");Press("PreviousDeparturePage");Assert.AreEqual("1/3",Page());Assert.AreEqual("NextDeparturePage",Focus());Assert.AreEqual(0,calls);
                }
            }finally{Object.DestroyImmediate(root);if(events!=null){typeof(UnityEngine.EventSystems.EventSystem).GetMethod("OnDisable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(events.GetComponent<UnityEngine.EventSystems.EventSystem>(),null);Object.DestroyImmediate(events);}}
        }
        [Test]
        public void 保存待ちの編成ページ閲覧は再試行の焦点を保ちページ範囲を越えない()
        {
            var root=new GameObject("PendingDraftPages",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);
            try{var v=root.AddComponent<ClearReturnView>();v.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});int calls=0;System.Action no=()=>calls++;var owned=Enumerable.Range(0,7).Select(i=>new OwnedCardCount{Id="c"+i,Name="テスト",Count=1}).ToArray();void Render()=>v.RenderOwnedDeparture(new ClearReturnProfile{Owned=owned},new Card[7],new Card[0],null,false,(_,__)=>no(),no,_=>no(),Render,false,save:no,pending:true,retrySave:no);Render();Button Find(string n)=>root.GetComponentsInChildren<Button>().Single(b=>b.name==n);string Page()=>root.GetComponentsInChildren<Text>().Single(t=>t.name=="DeparturePage").text;
                Find("PreviousDeparturePage").onClick.Invoke();Assert.AreEqual("1/2",Page());Find("NextDeparturePage").onClick.Invoke();Assert.AreEqual("2/2",Page());Find("NextDeparturePage").onClick.Invoke();Assert.AreEqual("2/2",Page());var menu=(Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v);Assert.AreEqual("RetrySavedDeckSave",menu.FocusName);Assert.AreEqual(0,calls);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,false)] [TestCase(1662.77f,1247.08f,false)] [TestCase(2199.64f,942.70f,false)]
        [TestCase(1920f,1080f,true)] [TestCase(1662.77f,1247.08f,true)] [TestCase(2199.64f,942.70f,true)]
        public void 編成の定義欠損と保存待ち復帰は失効した操作から安全な既定へ戻る(float width,float height,bool named)
        {
            var root=new GameObject("DraftRecoveryCanvas",typeof(RectTransform),typeof(Canvas));root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;((RectTransform)root.transform).sizeDelta=new Vector2(width,height);GameObject events=null;if(UnityEngine.EventSystems.EventSystem.current==null){events=new GameObject("RecoveryEvents",typeof(UnityEngine.EventSystems.EventSystem));var es=events.GetComponent<UnityEngine.EventSystems.EventSystem>();typeof(UnityEngine.EventSystems.EventSystem).GetMethod("OnEnable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(es,null);UnityEngine.EventSystems.EventSystem.current=es;}
            try{
                var host=new GameObject("DraftRecoveryView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();v.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});int calls=0;System.Action no=()=>calls++;string name=string.Concat(Enumerable.Repeat("ながいなまえ",60));var owned=new OwnedCardCount{Id="c",Name=name,Count=2};var card=new Card(owned.Id,owned.Name,1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,"テスト");
                void Render(int mode)=>v.RenderOwnedDeparture(new ClearReturnProfile{Owned=mode==3?new OwnedCardCount[0]:new[]{owned}},mode==3?new Card[0]:new[]{mode==2?null:card},mode==3?new Card[0]:new[]{card},"ヘンセイをカクニン",false,(_,__)=>no(),no,_=>no(),no,false,save:named?no:null,deckName:named?"テスト":null,pending:mode==1,retrySave:no,draftKeys:mode==3?new string[0]:new[]{OwnedDefinition.Key(owned)});
                Button Find(string n)=>host.GetComponentsInChildren<Button>().Single(b=>b.name==n);string Focus()=>((Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v)).FocusName;
                Render(0);var oldDetail=Find("DepartureDetails_0").onClick;Find("DepartureDetails_0").Select();Render(2);Assert.IsFalse(Find("DepartureDetails_0").interactable);Assert.IsTrue(Find("RemoveDepartureCard_0").interactable);Assert.AreEqual(named?"SaveNamedDeck":"DepartureRow_0Details",Focus());oldDetail.Invoke();Assert.IsFalse(v.HasMenuModal);
                Render(1);Assert.AreEqual("RetrySavedDeckSave",Focus());var oldRetry=Find("RetrySavedDeckSave").onClick;Render(0);Assert.AreEqual(named?"SaveNamedDeck":"DepartureDetails_0",Focus());oldRetry.Invoke();Assert.AreEqual(0,calls);
                Render(3);Assert.IsNotNull(host.GetComponentsInChildren<Text>().Single(t=>t.name=="NoDepartureOwned"));Assert.AreEqual(named?"SaveNamedDeck":"CloseOwnedDeparture",Focus());Find("CloseOwnedDeparture").Select();Render(0);Assert.AreEqual("CloseOwnedDeparture",Focus());Assert.AreEqual(2,owned.Count);Assert.AreEqual(0,calls);
            }finally{Object.DestroyImmediate(root);if(events!=null){typeof(UnityEngine.EventSystems.EventSystem).GetMethod("OnDisable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(events.GetComponent<UnityEngine.EventSystems.EventSystem>(),null);Object.DestroyImmediate(events);}}
        }
        [Test]
        public void 短い未解決行だけなら戻るを選び解決済み行があれば最初の詳細を選ぶ()
        {
            var root=new GameObject("ShortDefinitionRecovery",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);
            try{foreach(bool known in new[]{false,true}){var host=new GameObject("FreshRecoveryView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();v.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});var owned=new[]{new OwnedCardCount{Id="a",Name="テスト",Count=2},new OwnedCardCount{Id="b",Name="テスト",Count=2}};var card=new Card("b","テスト",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,"テスト");v.RenderOwnedDeparture(new ClearReturnProfile{Owned=owned},new[]{null,known?card:null},new Card[0],"ミカイケツ",false,(_,__)=>{},()=>{},_=>{},()=>{},false);var menu=(Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v);Assert.AreEqual(known?"DepartureDetails_1":"CloseOwnedDeparture",menu.FocusName);Object.DestroyImmediate(host);}}finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,0)] [TestCase(1662.77f,1247.08f,0)] [TestCase(2199.64f,942.70f,0)]
        [TestCase(1920f,1080f,1)] [TestCase(1662.77f,1247.08f,1)] [TestCase(2199.64f,942.70f,1)]
        [TestCase(1920f,1080f,2)] [TestCase(1662.77f,1247.08f,2)] [TestCase(2199.64f,942.70f,2)]
        public void 全文中の更新と他画面復帰で旧入力が旧データや画面を復元しない(float width,float height,int mode)
        {
            var root=new GameObject("ReadonlyRefreshCanvas",typeof(RectTransform),typeof(Canvas));root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("ReadonlyRefreshView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();v.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});int calls=0;System.Action no=()=>calls++;Card Card(bool updated)=>new Card("fixture",updated?"アタラシイカード":"フルイカード",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,updated?2:1,"テスト");CollectionRecipeRow Recipe(Card card)=>(CollectionRecipeRow)System.Activator.CreateInstance(typeof(CollectionRecipeRow),BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{"テストレシピ",card,"レシピのテストジョウホウ"},null);
                void Render(bool updated){var card=Card(updated);if(mode==1){v.ConfigureMenuNavigation(()=>new Button[0],_=>card);v.Render(new ClearReturnProfile{Owned=new[]{new OwnedCardCount{Id=card.Id,Name=card.Name,Count=1}}},new ClearReturnData{Stage=ClearReturnStage.Returned},false,null,true);}else v.RenderCollection(Enumerable.Repeat(card.Name,5).ToArray(),new[]{Recipe(card)},false,null,no,no,cardDetails:Enumerable.Repeat(card,5).ToArray());}
                Button Find(string n)=>host.GetComponentsInChildren<Button>().Single(b=>b.name==n);void Other()=>v.RenderStyleSelection(new[]{"キホン"},new[]{true},0,_=>no(),no,no,false,null,no);
                Render(false);
                if(mode==2){Find("RecipeCollectionTab").onClick.Invoke();Find("RecipeDetails_0").onClick.Invoke();var oldBack=Find("CloseRecipeDetails").onClick;var oldCancel=(System.Action)typeof(ClearReturnView).GetField("menuBack",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v);Other();oldBack.Invoke();oldCancel.Invoke();Assert.IsNotNull(host.transform.Find("StyleSelectionContents"));Assert.IsFalse(v.HasMenuModal);Assert.AreEqual(0,calls);return;}
                string name=mode==0?"CollectionCardDetails_0":"OwnedCardDetails_0";var oldDetail=Find(name).onClick;var oldPage=mode==0?Find("NextCollectionPage").onClick:null;var oldClose=mode==0?Find("CloseCardCollection").onClick:null;oldDetail.Invoke();Assert.IsTrue(v.HasMenuModal);oldPage?.Invoke();oldClose?.Invoke();Assert.IsTrue(v.HasMenuModal);Assert.AreEqual(0,calls);
                var staleModalClose=Find("CloseReadonlyCardDetails").onClick;Render(true);Assert.IsFalse(v.HasMenuModal);oldDetail.Invoke();oldPage?.Invoke();oldClose?.Invoke();staleModalClose.Invoke();Assert.IsFalse(v.HasMenuModal);Assert.AreEqual(0,calls);
                for(int repeat=0;repeat<3;repeat++){Find(name).onClick.Invoke();Find("CloseReadonlyCardDetails").onClick.Invoke();Assert.IsFalse(v.HasMenuModal);}if(mode==0){((System.Action)typeof(ClearReturnView).GetField("menuBack",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v)).Invoke();Assert.AreEqual(1,calls);calls=0;}
                Find(name).onClick.Invoke();var body=host.GetComponentsInChildren<Text>().Single(t=>t.name=="ReadonlyCardPerformance");StringAssert.Contains("アタラシイカード",body.text);StringAssert.DoesNotContain("フルイカード",body.text);RequireInside(viewport,(RectTransform)Find("CloseReadonlyCardDetails").transform);var hiddenClose=Find("CloseReadonlyCardDetails").onClick;host.SetActive(false);hiddenClose.Invoke();Assert.IsTrue(v.HasMenuModal);Other();hiddenClose.Invoke();oldDetail.Invoke();Assert.IsFalse(v.HasMenuModal);Assert.IsNotNull(host.transform.Find("StyleSelectionContents"));Assert.AreEqual(0,calls);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,false)] [TestCase(1662.77f,1247.08f,false)] [TestCase(2199.64f,942.70f,false)]
        [TestCase(1920f,1080f,true)] [TestCase(1662.77f,1247.08f,true)] [TestCase(2199.64f,942.70f,true)]
        public void 図鑑のタブ詳細と再試行はリサイズと反復復帰でも画面内に収まる(float width,float height,bool pending)
        {
            var root=new GameObject("CollectionViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(1920,1080);
            try{
                var host=new GameObject("CollectionView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();var font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");v.Initialize(font,_=>{},()=>{},()=>{},()=>{});int calls=0;var card=new Card("fixture","テスト",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,"テスト");var recipe=(CollectionRecipeRow)System.Activator.CreateInstance(typeof(CollectionRecipeRow),BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{"テストレシピ",card,"レシピのテストジョウホウ"},null);
                Button Find(string n)=>host.GetComponentsInChildren<Button>().Single(b=>b.name==n);void Fit(){typeof(ClearReturnView).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(v,null);Canvas.ForceUpdateCanvases();foreach(var b in host.GetComponentsInChildren<Button>())RequireInside(viewport,(RectTransform)b.transform);}
                for(int repeat=0;repeat<2;repeat++){
                    v.RenderCollection(Enumerable.Repeat("テスト",5).ToArray(),new[]{recipe},pending,pending?"ホゾンをカクニン":null,()=>calls++,()=>calls++,cardDetails:Enumerable.Repeat(card,5).ToArray());viewport.sizeDelta=new Vector2(width,height);Fit();Find("CardCollectionTab").onClick.Invoke();Fit();var oldTab=Find("CardCollectionTab").onClick;Find("CollectionCardDetails_0").onClick.Invoke();oldTab.Invoke();Assert.IsTrue(v.HasMenuModal);Fit();Find("CloseReadonlyCardDetails").onClick.Invoke();Fit();Find("RecipeCollectionTab").onClick.Invoke();Fit();Find("RecipeDetails_0").onClick.Invoke();Fit();foreach(var text in host.GetComponentsInChildren<Text>()){Assert.AreSame(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),text.font);RequireInside(viewport,text.rectTransform);}Find("CloseRecipeDetails").onClick.Invoke();Fit();oldTab.Invoke();Assert.IsNotNull(host.transform.Find("CardCollectionContents"));Assert.AreEqual(0,calls);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,false,false)] [TestCase(1662.77f,1247.08f,false,false)] [TestCase(2199.64f,942.70f,false,false)]
        [TestCase(1920f,1080f,true,false)] [TestCase(1662.77f,1247.08f,true,false)] [TestCase(2199.64f,942.70f,true,false)]
        [TestCase(1920f,1080f,false,true)] [TestCase(1662.77f,1247.08f,false,true)] [TestCase(2199.64f,942.70f,false,true)]
        [TestCase(1920f,1080f,true,true)] [TestCase(1662.77f,1247.08f,true,true)] [TestCase(2199.64f,942.70f,true,true)]
        public void 図鑑の長い行は全文へ戻れページ端は反対側の有効操作へ復帰する(float width,float height,bool recipes,bool pending)
        {
            var root=new GameObject("CollectionLongViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("CollectionLongView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();v.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});int calls=0;string value="ながいナマエ "+string.Concat(Enumerable.Repeat("テストのナマエ・",60))+"オワリ";var card=new Card("fixture",value,1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,"テスト");var row=(CollectionRecipeRow)System.Activator.CreateInstance(typeof(CollectionRecipeRow),BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{value,card,"テストのセイノウ"},null);
                Button Find(string n)=>host.GetComponentsInChildren<Button>().Single(b=>b.name==n);string Focus()=>((Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v)).FocusName;
                for(int repeat=0;repeat<2;repeat++){
                    v.RenderCollection(Enumerable.Repeat(value,9).ToArray(),Enumerable.Repeat(row,9).ToArray(),pending,null,()=>calls++,()=>calls++,cardDetails:Enumerable.Repeat(card,9).ToArray());Find(recipes?"RecipeCollectionTab":"CardCollectionTab").onClick.Invoke();Canvas.ForceUpdateCanvases();var info=Find("CollectionRow_0Details");RequireInside(viewport,(RectTransform)info.transform);var label=host.GetComponentsInChildren<Text>().Single(x=>x.name=="CollectionRow_0");Assert.Less(label.rectTransform.rect.width,1300);var next=Find("NextCollectionPage").onClick;info.onClick.Invoke();next.Invoke();Assert.IsTrue(v.HasMenuModal);Assert.AreEqual("1/3",host.GetComponentsInChildren<Text>().Single(x=>x.name=="CollectionPage").text);var text=host.GetComponentsInChildren<Text>().Single(x=>x.name=="ReadonlyCardPerformance");Assert.AreEqual(value,text.text);var scroll=host.GetComponentInChildren<ScrollRect>();Assert.GreaterOrEqual(scroll.content.rect.height,text.preferredHeight);scroll.verticalNormalizedPosition=0;Find("CloseReadonlyCardDetails").onClick.Invoke();Assert.AreEqual("CollectionRow_0Details",Focus());Find("NextCollectionPage").onClick.Invoke();Assert.AreEqual("NextCollectionPage",Focus());next.Invoke();Assert.AreEqual("2/3",host.GetComponentsInChildren<Text>().Single(x=>x.name=="CollectionPage").text);Find("NextCollectionPage").onClick.Invoke();Assert.AreEqual("PreviousCollectionPage",Focus());info.onClick.Invoke();Assert.IsFalse(v.HasMenuModal);Find("PreviousCollectionPage").onClick.Invoke();Assert.AreEqual("PreviousCollectionPage",Focus());Find("PreviousCollectionPage").onClick.Invoke();Assert.AreEqual("NextCollectionPage",Focus());var oldTab=Find("RecipeCollectionTab").onClick;v.RenderStyleSelection(new[]{"キホン"},new[]{true},0,_=>calls++,()=>calls++,()=>calls++,false,null,()=>calls++);next.Invoke();oldTab.Invoke();info.onClick.Invoke();Assert.IsNotNull(host.transform.Find("StyleSelectionContents"));Assert.IsFalse(v.HasMenuModal);Assert.AreEqual(0,calls);
                }
                v.RenderCollection(new[]{"みじかい"},new CollectionRecipeRow[0],false,null,()=>calls++,()=>calls++);Find("CardCollectionTab").onClick.Invoke();Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(b=>b.name.StartsWith("CollectionRow_")&&b.name.EndsWith("Details")));Assert.AreEqual(1300,host.GetComponentsInChildren<Text>().Single(x=>x.name=="CollectionRow_0").rectTransform.sizeDelta.x);Assert.AreEqual(0,calls);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,false,false)] [TestCase(1662.77f,1247.08f,false,false)] [TestCase(2199.64f,942.70f,false,false)]
        [TestCase(1920f,1080f,true,false)] [TestCase(1662.77f,1247.08f,true,false)] [TestCase(2199.64f,942.70f,true,false)]
        [TestCase(1920f,1080f,false,true)] [TestCase(1662.77f,1247.08f,false,true)] [TestCase(2199.64f,942.70f,false,true)]
        [TestCase(1920f,1080f,true,true)] [TestCase(1662.77f,1247.08f,true,true)] [TestCase(2199.64f,942.70f,true,true)]
        public void 図鑑メッセージとレシピ性能の長文は閲覧だけで全文へ戻れる(float width,float height,bool performance,bool pending)
        {
            var root=new GameObject("CollectionMessageViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("CollectionMessageView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();v.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});int calls=0;string value="ながいジョウホウ "+string.Concat(Enumerable.Repeat("テストのセツメイ・",performance?220:110))+"オワリ";var card=new Card("fixture","テスト",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,"テスト");CollectionRecipeRow Recipe(string text)=>(CollectionRecipeRow)System.Activator.CreateInstance(typeof(CollectionRecipeRow),BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{"テストレシピ",card,text},null);
                Button Find(string n)=>host.GetComponentsInChildren<Button>().Single(b=>b.name==n);void Render(string text){v.RenderCollection(Enumerable.Repeat("テスト",5).ToArray(),new[]{Recipe(text)},pending,text,()=>calls++,()=>calls++,cardDetails:Enumerable.Repeat(card,5).ToArray());Find("CardCollectionTab").onClick.Invoke();}
                for(int repeat=0;repeat<2;repeat++){
                    Render(value);if(performance){Find("RecipeCollectionTab").onClick.Invoke();Find("RecipeDetails_0").onClick.Invoke();}var preview=host.GetComponentsInChildren<Text>().Single(t=>t.name==(performance?"RecipePerformance":"CollectionStatus"));Assert.Greater(preview.preferredHeight,preview.rectTransform.rect.height,"全文入口の検証は実際に溢れる本文で行う");string name=performance?"RecipePerformanceDetails":"CollectionStatusDetails";var entry=Find(name);var oldEntry=entry.onClick;RequireInside(viewport,(RectTransform)entry.transform);var backing=Find(performance?"CloseRecipeDetails":"RecipeCollectionTab").onClick;var retry=performance?null:Find("RetryCardCollection").onClick;entry.onClick.Invoke();backing.Invoke();retry?.Invoke();Assert.IsTrue(v.HasMenuModal);Assert.AreEqual(0,calls);var text=host.GetComponentsInChildren<Text>().Single(x=>x.name=="ReadonlyCardPerformance");Assert.AreEqual(value,text.text);Assert.IsFalse(text.supportRichText);var scroll=host.GetComponentInChildren<ScrollRect>();Assert.GreaterOrEqual(scroll.content.rect.height,text.preferredHeight);scroll.verticalNormalizedPosition=0;var oldClose=Find("CloseReadonlyCardDetails").onClick;oldClose.Invoke();Assert.AreEqual(name,((Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v)).FocusName);entry.onClick.Invoke();Render("みじかい");oldEntry.Invoke();oldClose.Invoke();Assert.IsFalse(v.HasMenuModal);Assert.AreEqual(0,calls);v.RenderStyleSelection(new[]{"キホン"},new[]{true},0,_=>calls++,()=>calls++,()=>calls++,false,null,()=>calls++);oldEntry.Invoke();backing.Invoke();Assert.IsNotNull(host.transform.Find("StyleSelectionContents"));Assert.IsFalse(v.HasMenuModal);Assert.AreEqual(0,calls);
                }
                Render("みじかい");Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(b=>b.name=="CollectionStatusDetails"));Assert.AreEqual(1700,host.GetComponentsInChildren<Text>().Single(x=>x.name=="CollectionStatus").rectTransform.sizeDelta.x);Find("RecipeCollectionTab").onClick.Invoke();Find("RecipeDetails_0").onClick.Invoke();Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(b=>b.name=="RecipePerformanceDetails"));Assert.AreEqual(1600,host.GetComponentsInChildren<Text>().Single(x=>x.name=="RecipePerformance").rectTransform.sizeDelta.x);Assert.AreEqual(0,calls);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,false)] [TestCase(1662.77f,1247.08f,false)] [TestCase(2199.64f,942.70f,false)]
        [TestCase(1920f,1080f,true)] [TestCase(1662.77f,1247.08f,true)] [TestCase(2199.64f,942.70f,true)]
        public void 空と未公開のレシピは情報を漏らさず詳細から同じページタブへ戻る(float width,float height,bool pending)
        {
            var root=new GameObject("CollectionEmptyViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("CollectionEmptyView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();v.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});int calls=0;var card=new Card("fixture","ヒミツのケッカ",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,"ヒミツのセイノウ");var defs=Enumerable.Range(0,9).Select(i=>new CollectionRecipe("fixture"+i,new[]{"a","b"},card.Id,resultCard:card)).ToArray();var hidden=CollectionDisplay.RecipeRows(new ClearReturnProfile(),defs,new[]{card});var revealed=CollectionDisplay.RecipeRows(new ClearReturnProfile{RevealedRecipes=defs.Select(d=>d.Id).ToArray()},defs,new[]{card});Assert.IsTrue(hidden.All(r=>r.Result==null&&r.Performance==null));
                Button Find(string n)=>host.GetComponentsInChildren<Button>().Single(b=>b.name==n);string Focus()=>((Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v)).FocusName;string Page()=>host.GetComponentsInChildren<Text>().Single(t=>t.name=="CollectionPage").text;void Render(CollectionRecipeRow[] rows)=>v.RenderCollection(new[]{"テスト"},rows,pending,null,()=>calls++,()=>calls++);void Hidden(){Assert.IsFalse(host.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("ヒミツ")));Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(b=>b.name.StartsWith("RecipeDetails_")||b.name.StartsWith("RecipePerformance")));}
                for(int repeat=0;repeat<2;repeat++){
                    Render(new CollectionRecipeRow[0]);Find("RecipeCollectionTab").onClick.Invoke();Render(new CollectionRecipeRow[0]);Assert.AreEqual("RecipeCollectionTab",Focus());var empty=host.GetComponentsInChildren<Text>().Single(t=>t.name=="CollectionEmpty");Assert.AreEqual("レシピはありません。",empty.text);RequireInside(viewport,empty.rectTransform);Assert.AreEqual("1/1",Page());Assert.IsFalse(Find("NextCollectionPage").IsInteractable());Hidden();Render(hidden);Assert.AreEqual("RecipeCollectionTab",Focus());Assert.IsFalse(host.GetComponentsInChildren<Text>().Any(t=>t.name=="CollectionEmpty"));Hidden();Find("NextCollectionPage").onClick.Invoke();Find("NextCollectionPage").onClick.Invoke();Assert.AreEqual("3/3",Page());Hidden();Find("CardCollectionTab").onClick.Invoke();Assert.AreEqual("CardCollectionTab",Focus());Find("RecipeCollectionTab").onClick.Invoke();Assert.AreEqual("1/3",Page());Render(revealed);Assert.IsTrue(host.GetComponentsInChildren<Text>().Where(t=>t.name.StartsWith("CollectionRow_")).All(t=>t.text.StartsWith("公開済み：")));Find("NextCollectionPage").onClick.Invoke();var oldNext=Find("NextCollectionPage").onClick;Find("NextCollectionPage").onClick.Invoke();var oldDetail=Find("RecipeDetails_8").onClick;oldDetail.Invoke();var oldBack=Find("CloseRecipeDetails").onClick;oldNext.Invoke();Assert.IsNotNull(host.transform.Find("RecipeResultDetails"));oldBack.Invoke();Assert.AreEqual("3/3",Page());Assert.AreEqual("RecipeDetails_8",Focus());Find("RecipeDetails_8").onClick.Invoke();Render(hidden);oldDetail.Invoke();oldBack.Invoke();Assert.IsNull(host.transform.Find("RecipeResultDetails"));Assert.AreEqual("RecipeCollectionTab",Focus());Assert.AreEqual("3/3",Page());Hidden();Assert.AreEqual(0,calls);
                }
                Render(new CollectionRecipeRow[0]);Assert.AreEqual("1/1",Page());Assert.AreEqual("RecipeCollectionTab",Focus());Hidden();Assert.AreEqual(0,calls);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,false)] [TestCase(1662.77f,1247.08f,false)] [TestCase(2199.64f,942.70f,false)]
        [TestCase(1920f,1080f,true)] [TestCase(1662.77f,1247.08f,true)] [TestCase(2199.64f,942.70f,true)]
        public void 公開済みの定義未特定レシピは理由だけを表示して性能を推測しない(float width,float height,bool pending)
        {
            var root=new GameObject("CollectionMissingViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("CollectionMissingView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();v.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});int calls=0;string name=string.Concat(Enumerable.Repeat("きろくのながいナマエ・",50))+"オワリ";var card=new Card("legacy-result",name,1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,999,"ヒミツのセイノウ");var defs=Enumerable.Range(0,9).Select(i=>new CollectionRecipe("legacy"+i,new[]{"a","b"},card.Id)).ToArray();var profile=new ClearReturnProfile{RevealedRecipes=defs.Select(d=>d.Id).ToArray(),DiscoveredCards=new[]{new DiscoveredCard{Id=card.Id,Name=name,Level=ExceedLevel.Normal,Rarity=CardRarity.Normal}}};var rows=CollectionDisplay.RecipeRows(profile,defs,new[]{card});Assert.IsTrue(rows.All(r=>r.Result==null&&r.Performance==null));Assert.AreEqual(name,profile.DiscoveredCards.Single().Name);Assert.IsTrue(rows.All(r=>r.Text.Contains(name)&&r.Text.EndsWith("結果の詳細定義は未特定です。")));
                Button Find(string n)=>host.GetComponentsInChildren<Button>().Single(b=>b.name==n);void Render(CollectionRecipeRow[] data)=>v.RenderCollection(new[]{"テスト"},data,pending,null,()=>calls++,()=>calls++);void NoPerformance(){Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(b=>b.name.StartsWith("RecipeDetails_")));Assert.IsFalse(host.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("999")||t.text.Contains("ヒミツのセイノウ")||t.text.Contains(CollectionDisplay.PerformanceText(card))));}
                for(int repeat=0;repeat<2;repeat++){
                    Render(rows);Find("RecipeCollectionTab").onClick.Invoke();NoPerformance();var entry=Find("CollectionRow_0Details");RequireInside(viewport,(RectTransform)entry.transform);var oldPage=Find("NextCollectionPage").onClick;entry.onClick.Invoke();oldPage.Invoke();Assert.IsTrue(v.HasMenuModal);var body=host.GetComponentsInChildren<Text>().Single(t=>t.name=="ReadonlyCardPerformance");StringAssert.Contains(name,body.text);StringAssert.EndsWith("結果の詳細定義は未特定です。",body.text);var scroll=host.GetComponentInChildren<ScrollRect>();Assert.GreaterOrEqual(scroll.content.rect.height,body.preferredHeight);scroll.verticalNormalizedPosition=0;Find("CloseReadonlyCardDetails").onClick.Invoke();Assert.AreEqual("CollectionRow_0Details",((Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v)).FocusName);Find("NextCollectionPage").onClick.Invoke();Find("NextCollectionPage").onClick.Invoke();Find("CollectionRow_8Details").onClick.Invoke();Find("CloseReadonlyCardDetails").onClick.Invoke();Assert.AreEqual("3/3",host.GetComponentsInChildren<Text>().Single(t=>t.name=="CollectionPage").text);NoPerformance();var known=CollectionDisplay.RecipeRows(profile,new[]{new CollectionRecipe("legacy0",new[]{"a","b"},card.Id,resultCard:card)},new[]{card});Render(known);Find("RecipeDetails_0").onClick.Invoke();var oldBack=Find("CloseRecipeDetails").onClick;Render(rows);oldBack.Invoke();NoPerformance();Assert.IsFalse(v.HasMenuModal);Assert.AreEqual(0,calls);Render(CollectionDisplay.RecipeRows(new ClearReturnProfile(),defs,new[]{card}));NoPerformance();Assert.IsFalse(host.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("未特定")||t.text.Contains(name)));
                }
                Assert.AreEqual(9,profile.RevealedRecipes.Length);Assert.AreEqual(name,profile.DiscoveredCards.Single().Name);Assert.IsTrue(CollectionDisplay.RecipeRows(profile,defs,new[]{card}).All(r=>r.Result==null&&r.Performance==null));Assert.AreEqual(0,calls);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,false,false)] [TestCase(1662.77f,1247.08f,false,false)] [TestCase(2199.64f,942.70f,false,false)]
        [TestCase(1920f,1080f,true,false)] [TestCase(1662.77f,1247.08f,true,false)] [TestCase(2199.64f,942.70f,true,false)]
        [TestCase(1920f,1080f,false,true)] [TestCase(1662.77f,1247.08f,false,true)] [TestCase(2199.64f,942.70f,false,true)]
        [TestCase(1920f,1080f,true,true)] [TestCase(1662.77f,1247.08f,true,true)] [TestCase(2199.64f,942.70f,true,true)]
        public void 図鑑件数更新は残る全文入口を保持し消えた入口と無効ページから安全に戻る(float width,float height,bool recipes,bool pending)
        {
            var root=new GameObject("CollectionCountViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("CollectionCountView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();v.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});int calls=0;string longName=string.Concat(Enumerable.Repeat("ながいナマエ・",65))+"オワリ";string tab=recipes?"RecipeCollectionTab":"CardCollectionTab";Button Find(string n)=>host.GetComponentsInChildren<Button>().Single(b=>b.name==n);string Focus()=>((Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v)).FocusName;string Page()=>host.GetComponentsInChildren<Text>().Single(t=>t.name=="CollectionPage").text;
                void Render(int count,bool shortName=false){var cards=Enumerable.Range(0,count).Select(i=>new Card("fixture"+i,"カード"+i+" コウシン"+count+(shortName?"":" "+longName),1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,"テスト")).ToArray();var rows=cards.Select(c=>(CollectionRecipeRow)System.Activator.CreateInstance(typeof(CollectionRecipeRow),BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{c.Name,c,"テスト"},null)).ToArray();v.RenderCollection(cards.Select(c=>c.Name).ToArray(),rows,pending,null,()=>calls++,()=>calls++,cardDetails:cards);}
                for(int repeat=0;repeat<2;repeat++){
                    Render(9);Find(tab).onClick.Invoke();Find("NextCollectionPage").onClick.Invoke();Find("NextCollectionPage").onClick.Invoke();var oldInfo=Find("CollectionRow_8Details").onClick;oldInfo.Invoke();Find("CloseReadonlyCardDetails").onClick.Invoke();oldInfo.Invoke();var oldClose=Find("CloseReadonlyCardDetails").onClick;Render(13);oldInfo.Invoke();oldClose.Invoke();Assert.IsFalse(v.HasMenuModal);Assert.AreEqual("3/4",Page());Assert.AreEqual("CollectionRow_8Details",Focus());RequireInside(viewport,(RectTransform)Find("CollectionRow_8Details").transform);var oldPage=Find("NextCollectionPage").onClick;Find("CollectionRow_8Details").onClick.Invoke();oldPage.Invoke();Assert.IsTrue(v.HasMenuModal);StringAssert.Contains("コウシン13",host.GetComponentsInChildren<Text>().Single(t=>t.name=="ReadonlyCardPerformance").text);Find("CloseReadonlyCardDetails").onClick.Invoke();Find("NextCollectionPage").onClick.Invoke();Find("CollectionRow_12Details").onClick.Invoke();Find("CloseReadonlyCardDetails").onClick.Invoke();Assert.AreEqual("CollectionRow_12Details",Focus());Find("CollectionRow_12Details").onClick.Invoke();Render(5);Assert.AreEqual("2/2",Page());Assert.AreEqual(tab,Focus());Assert.IsFalse(v.HasMenuModal);oldInfo.Invoke();oldPage.Invoke();Assert.AreEqual("2/2",Page());Find("CollectionRow_4Details").onClick.Invoke();Find("CloseReadonlyCardDetails").onClick.Invoke();Assert.AreEqual("CollectionRow_4Details",Focus());Render(5,true);Assert.AreEqual(tab,Focus());Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(b=>b.name=="CollectionRow_4Details"));Render(0);Assert.AreEqual("1/1",Page());Assert.AreEqual(tab,Focus());Assert.IsFalse(Find("NextCollectionPage").IsInteractable());Render(9);Find("NextCollectionPage").onClick.Invoke();Find("NextCollectionPage").onClick.Invoke();Assert.AreEqual("PreviousCollectionPage",Focus());Render(1);Assert.AreEqual("1/1",Page());Assert.AreEqual(tab,Focus());Find("CollectionRow_0Details").onClick.Invoke();Find("CloseReadonlyCardDetails").onClick.Invoke();Assert.AreEqual("CollectionRow_0Details",Focus());host.SetActive(false);Render(1);Assert.AreEqual(tab,Focus());Find("CollectionRow_0Details").onClick.Invoke();Find("CloseReadonlyCardDetails").onClick.Invoke();v.RenderStyleSelection(new[]{"キホン"},new[]{true},0,_=>calls++,()=>calls++,()=>calls++,false,null,()=>calls++);Render(1);Assert.AreEqual(tab,Focus());Assert.AreEqual(0,calls);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,false,false)] [TestCase(1662.77f,1247.08f,false,false)] [TestCase(2199.64f,942.70f,false,false)]
        [TestCase(1920f,1080f,true,false)] [TestCase(1662.77f,1247.08f,true,false)] [TestCase(2199.64f,942.70f,true,false)]
        [TestCase(1920f,1080f,false,true)] [TestCase(1662.77f,1247.08f,false,true)] [TestCase(2199.64f,942.70f,false,true)]
        [TestCase(1920f,1080f,true,true)] [TestCase(1662.77f,1247.08f,true,true)] [TestCase(2199.64f,942.70f,true,true)]
        public void 同名同ID別定義の図鑑は行と性能を正しく対応させ並替後の旧入力を拒否する(float width,float height,bool recipes,bool pending)
        {
            var root=new GameObject("CollectionIdentityViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("CollectionIdentityView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();v.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});int calls=0;string name=string.Concat(Enumerable.Repeat("おなじナマエ・",65))+"オワリ";var defs=Enumerable.Range(0,9).Select(i=>new Card(i<3?"shared":"fixture"+i,name,1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,11+i*17,"カクニンNo_"+i)).ToArray();var profile=new ClearReturnProfile{DiscoveredCards=defs.Where((c,i)=>i%3!=2).Select(c=>new DiscoveredCard{Id=c.Id,Name=c.Name,Level=c.ExceedLevel,Rarity=c.Rarity,DefinitionHash=CollectionDisplay.DefinitionHash(c)}).ToArray()};var materials=new[]{new Card("ma","ソザイA",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,""),new Card("mb","ソザイB",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,"")};Assert.AreEqual(defs[0].Id,defs[1].Id);Assert.AreEqual(defs[0].Name,defs[1].Name);Assert.AreNotEqual(CollectionDisplay.DefinitionHash(defs[0]),CollectionDisplay.DefinitionHash(defs[1]));
                Button Find(string n)=>host.GetComponentsInChildren<Button>().Single(b=>b.name==n);string Detail(int index)=>(recipes?"RecipeDetails_":"CollectionCardDetails_")+index;string Close()=>recipes?"CloseRecipeDetails":"CloseReadonlyCardDetails";Text Body()=>host.GetComponentsInChildren<Text>().Single(t=>t.name==(recipes?"RecipePerformance":"ReadonlyCardPerformance"));
                void Render(bool reverse){var catalog=(reverse?defs.Reverse():defs).ToArray();var cardRows=CollectionDisplay.CardRows(profile,catalog);var details=catalog.Select(c=>CollectionDisplay.IsKnown(profile,c,catalog)?c:null).ToArray();var recipeDefs=catalog.Select(c=>new CollectionRecipe("recipe-"+CollectionDisplay.DefinitionHash(c),new[]{"ma","mb"},c.Id,materialCards:materials,resultCard:c)).ToArray();var rows=CollectionDisplay.RecipeRows(profile,recipeDefs,catalog);v.RenderCollection(cardRows,rows,pending,null,()=>calls++,()=>calls++,cardDetails:details);}
                for(int repeat=0;repeat<2;repeat++){
                    Render(false);Find(recipes?"RecipeCollectionTab":"CardCollectionTab").onClick.Invoke();Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(b=>b.name==Detail(2)));Assert.IsFalse(host.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("カクニンNo_2")));var oldInfo=Find("CollectionRow_0Details").onClick;RequireInside(viewport,(RectTransform)Find("CollectionRow_0Details").transform);oldInfo.Invoke();var full=host.GetComponentsInChildren<Text>().Single(t=>t.name=="ReadonlyCardPerformance");StringAssert.Contains(name,full.text);Find("CloseReadonlyCardDetails").onClick.Invoke();var oldDetail=Find(Detail(0)).onClick;UnityEngine.UI.Button.ButtonClickedEvent oldClose=null;
                    foreach(int index in new[]{0,1,3}){Find(Detail(index)).onClick.Invoke();Assert.AreEqual(CollectionDisplay.PerformanceText(defs[index]),Body().text);StringAssert.Contains("カクニンNo_"+index,Body().text);if(index==0)oldClose=Find(Close()).onClick;Find(Close()).onClick.Invoke();Assert.AreEqual(Detail(index),((Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v)).FocusName);}
                    Render(true);oldInfo.Invoke();oldDetail.Invoke();oldClose.Invoke();Assert.IsFalse(v.HasMenuModal);Assert.IsNotNull(host.transform.Find("CardCollectionContents"));Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(b=>b.name==Detail(0)));Find(Detail(1)).onClick.Invoke();Assert.AreEqual(CollectionDisplay.PerformanceText(defs[7]),Body().text);Find(Close()).onClick.Invoke();Find("NextCollectionPage").onClick.Invoke();Find("NextCollectionPage").onClick.Invoke();var oldLast=Find(Detail(8)).onClick;oldLast.Invoke();Assert.AreEqual(CollectionDisplay.PerformanceText(defs[0]),Body().text);Find(Close()).onClick.Invoke();Render(false);oldLast.Invoke();Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(b=>b.name==Detail(8)));Assert.IsFalse(host.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("カクニンNo_8")));Assert.IsFalse(v.HasMenuModal);v.RenderStyleSelection(new[]{"キホン"},new[]{true},0,_=>calls++,()=>calls++,()=>calls++,false,null,()=>calls++);oldDetail.Invoke();oldClose.Invoke();oldInfo.Invoke();Assert.IsNotNull(host.transform.Find("StyleSelectionContents"));Assert.AreEqual(0,calls);
                }
                Assert.AreEqual(6,profile.DiscoveredCards.Length);Assert.IsTrue(profile.DiscoveredCards.All(d=>defs.Any(c=>CollectionDisplay.DefinitionHash(c)==d.DefinitionHash)));Assert.AreEqual(0,calls);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,false)] [TestCase(1662.77f,1247.08f,false)] [TestCase(2199.64f,942.70f,false)]
        [TestCase(1920f,1080f,true)] [TestCase(1662.77f,1247.08f,true)] [TestCase(2199.64f,942.70f,true)]
        public void 旧hash欠損と削除定義の同名記録は曖昧な性能入口を作らず全文と復帰を保つ(float width,float height,bool pending)
        {
            var root=new GameObject("CollectionLegacyViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("CollectionLegacyView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var v=host.AddComponent<ClearReturnView>();v.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});int calls=0;string name=string.Concat(Enumerable.Repeat("おなじきろくのナマエ・",55))+"オワリ";Card Card(int power,string mark)=>new Card("shared",name,1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,power,mark);var a=Card(17,"カクニンA");var b=Card(71,"ヒミツB");var c=Card(99,"ヒミツC");DiscoveredCard Record(Card card,bool legacy=false)=>new DiscoveredCard{Id=card.Id,Name=card.Name,Level=card.ExceedLevel,Rarity=card.Rarity,DefinitionHash=legacy?null:CollectionDisplay.DefinitionHash(card)};Button Find(string n)=>host.GetComponentsInChildren<Button>().Single(x=>x.name==n);var profiles=new List<ClearReturnProfile>();var beforeHashes=new List<string>();
                void Render(int mode){var catalog=mode==0?new[]{a}:mode==2?new[]{b}:new[]{a,b};var p=new ClearReturnProfile{DiscoveredCards=mode==3?new[]{Record(a),Record(c)}:new[]{Record(a,mode<=1)}};profiles.Add(p);beforeHashes.Add(string.Join("|",p.DiscoveredCards.Select(x=>x.DefinitionHash??"legacy")));var rows=CollectionDisplay.CardRows(p,catalog);var details=catalog.Select(card=>CollectionDisplay.IsKnown(p,card,catalog)?card:null).Concat(Enumerable.Repeat<Card>(null,rows.Length-catalog.Length)).ToArray();v.RenderCollection(rows,new CollectionRecipeRow[0],pending,null,()=>calls++,()=>calls++,cardDetails:details);}
                void Safe(){foreach(var label in host.GetComponentsInChildren<Text>())Assert.AreSame(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),label.font);Assert.IsFalse(host.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("ヒミツB")||t.text.Contains("ヒミツC")));Assert.AreEqual(0,calls);}void ReadOrphan(int index){var entry=Find("CollectionRow_"+index+"Details");RequireInside(viewport,(RectTransform)entry.transform);entry.onClick.Invoke();var body=host.GetComponentsInChildren<Text>().Single(t=>t.name=="ReadonlyCardPerformance");StringAssert.Contains(name,body.text);StringAssert.Contains("登録済み（詳細定義未特定）",body.text);StringAssert.DoesNotContain("威力",body.text);StringAssert.DoesNotContain("カクニンA",body.text);Safe();Find("CloseReadonlyCardDetails").onClick.Invoke();Assert.AreEqual(entry.name,((Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v)).FocusName);}
                for(int repeat=0;repeat<2;repeat++){
                    Render(0);Find("CardCollectionTab").onClick.Invoke();var oldDetail=Find("CollectionCardDetails_0").onClick;oldDetail.Invoke();var oldClose=Find("CloseReadonlyCardDetails").onClick;StringAssert.Contains("威力 17",host.GetComponentsInChildren<Text>().Single(t=>t.name=="ReadonlyCardPerformance").text);oldClose.Invoke();Render(1);oldDetail.Invoke();oldClose.Invoke();Assert.IsFalse(v.HasMenuModal);Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(x=>x.name.StartsWith("CollectionCardDetails_")));Safe();ReadOrphan(2);Render(2);Assert.IsFalse(host.GetComponentsInChildren<Button>().Any(x=>x.name.StartsWith("CollectionCardDetails_")));ReadOrphan(1);Render(3);Assert.AreEqual(1,host.GetComponentsInChildren<Button>().Count(x=>x.name.StartsWith("CollectionCardDetails_")));Safe();var oldInfo=Find("CollectionRow_2Details").onClick;ReadOrphan(2);Render(4);oldInfo.Invoke();Assert.IsFalse(v.HasMenuModal);Find("CollectionCardDetails_0").onClick.Invoke();var knownClose=Find("CloseReadonlyCardDetails").onClick;Render(2);oldDetail.Invoke();knownClose.Invoke();Assert.IsFalse(v.HasMenuModal);Assert.AreEqual("CardCollectionTab",((Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v)).FocusName);Safe();v.RenderStyleSelection(new[]{"キホン"},new[]{true},0,_=>calls++,()=>calls++,()=>calls++,false,null,()=>calls++);oldDetail.Invoke();oldInfo.Invoke();knownClose.Invoke();Assert.IsNotNull(host.transform.Find("StyleSelectionContents"));Safe();
                }
                for(int i=0;i<profiles.Count;i++){Assert.AreEqual(beforeHashes[i],string.Join("|",profiles[i].DiscoveredCards.Select(x=>x.DefinitionHash??"legacy")));Assert.IsTrue(profiles[i].DiscoveredCards.All(x=>x.Name==name));}Assert.AreEqual(0,calls);
            }finally{Object.DestroyImmediate(root);}
        }
        [Test] public void 交換商品のminiは保存済み定義hashで解決し同名別定義を代用しない()
        {
            var root=new GameObject("ExchangeArt",typeof(RectTransform),typeof(Canvas));((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);var texture=new Texture2D(2,2);var sprite=Sprite.Create(texture,new Rect(0,0,2,2),Vector2.one*.5f);
            try{var host=new GameObject("ExchangeView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});var card=new Card("fixture","テスト",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,"テスト");string hash=new string('a',64);view.ConfigureMenuNavigation(null,o=>o.DefinitionHash==hash?card:null,_=>sprite);var profile=new ClearReturnProfile{Tokens=100,ExchangeStock=new ExchangeStockData{Offers=new[]{new ExchangeOfferData{Id="match",CardId="fixture",Name="テスト",CardDefinitionHash=hash,Price=long.MaxValue,OverflowTokens=1,Limit=ExchangeLimit.Unlimited},new ExchangeOfferData{Id="other",CardId="fixture",Name="テスト",CardDefinitionHash=new string('b',64),Price=3,OverflowTokens=1,Limit=ExchangeLimit.Unlimited}}}};view.RenderTokenExchange(profile,null,false,null,_=>{},()=>{},()=>{},()=>{},()=>{});var image=host.GetComponentsInChildren<Image>().Single(i=>i.name=="ExchangeCardIcon_match");Assert.AreSame(sprite,image.sprite);Assert.IsTrue(image.preserveAspect);Assert.IsFalse(image.raycastTarget);Assert.IsFalse(host.GetComponentsInChildren<Image>().Any(i=>i.name=="ExchangeCardIcon_other"));Assert.AreEqual(100,profile.Tokens);Canvas.ForceUpdateCanvases();var price=host.GetComponentsInChildren<Text>().Single(t=>t.name=="ExchangeOfferPrice_match");StringAssert.Contains(long.MaxValue.ToString()+"\nトークン",price.text);Assert.AreEqual(price.text.Length,price.cachedTextGenerator.characterCountVisible,"型上限の価格も全桁を表示する");view.RenderTokenExchange(new ClearReturnProfile(),null,false,null,_=>{},()=>{},()=>{},()=>{},()=>{});StringAssert.Contains("拠点へ戻",host.GetComponentsInChildren<Text>().Single(t=>t.name=="ExchangeConfirmation").text);Assert.IsFalse(host.GetComponentsInChildren<Button>().Single(b=>b.name=="ConfirmTokenExchange").interactable);}
            finally{Object.DestroyImmediate(root);Object.DestroyImmediate(sprite);Object.DestroyImmediate(texture);}
        }
        [Test] public void スタイルの保存済みと変更候補はページ移動取消再表示でも混同しない()
        {
            var root=new GameObject("StyleState",typeof(RectTransform),typeof(Canvas));((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);
            try{var host=new GameObject("StyleView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});var names=Enumerable.Range(0,7).Select(i=>"テスト"+i).ToArray();var available=Enumerable.Range(0,7).Select(i=>i!=6).ToArray();int current=0,draft=0,choices=0,saves=0,cancels=0;
                Button B(string n)=>host.GetComponentsInChildren<Button>().Single(b=>b.name==n);Text T(string n)=>host.GetComponentsInChildren<Text>().Single(t=>t.name==n);
                void Render(){view.RenderStyleSelection(names,available,draft,i=>{choices++;draft=i;Render();},()=>saves++,()=>cancels++,false,null,()=>{},current);}Render();var old=B("StyleChoice_1");old.onClick.Invoke();StringAssert.Contains("テスト0",T("StyleSelectionSummary").text);StringAssert.Contains("テスト1",T("StyleSelectionSummary").text);Assert.AreEqual(0,current);Assert.AreEqual(0,saves);Assert.DoesNotThrow(()=>old.onClick.Invoke());Assert.AreEqual(1,choices);B("NextStylePage").onClick.Invoke();B("StyleChoice_6").onClick.Invoke();Assert.AreEqual(1,draft);StringAssert.Contains("テスト0",T("StyleCurrentValue").text);StringAssert.Contains("テスト1",T("StyleCandidateValue").text);B("CancelStyleSelection").onClick.Invoke();Assert.AreEqual(1,cancels);Assert.AreEqual(0,saves);view.RenderStyleSelection(names,available,0,_=>{},()=>{},()=>{},false,null,()=>{},0);StringAssert.Contains("テスト0",T("StyleCurrentValue").text);StringAssert.Contains("変更なし",T("StyleCandidateValue").text);view.RenderStyleSelection(new string[0],new bool[0],-1,_=>{},()=>saves++,()=>{},false,null,()=>{},-1);Assert.IsFalse(B("ConfirmStyleSelection").interactable);StringAssert.Contains("候補なし",T("StyleCandidateValue").text);Assert.IsTrue(host.GetComponentsInChildren<Text>().Any(t=>t.name=="NoDepartureStyles"));
            }finally{Object.DestroyImmediate(root);}
        }
        [Test] public void スタイル表示は登録名と解放条件を保ち定義済み属性だけを読みへ変換する()
        {
            var basic=DepartureStyleDefinition.Basic;string before=JsonUtility.ToJson(basic.Capture());
            Assert.AreEqual("通常状態 / 無属性（カムイなし）",ClearReturnView.FormatDepartureStyleName(basic));
            Assert.AreEqual(ClearReturnView.FormatDepartureStyleName(basic),ClearReturnView.FormatDepartureStyleChoice(basic));
            Assert.AreEqual("ツウジョウジョウタイ / ムゾクセイ（カムイなし）",Olca.Presentation.CustomScreen.CustomDisplay.Katakana(ClearReturnView.FormatDepartureStyleChoice(basic)));
            Assert.AreEqual(before,JsonUtility.ToJson(basic.Capture()));Assert.AreEqual("basic",basic.Id);Assert.AreEqual("基本 / 無属性",basic.Name);Assert.IsNull(basic.Attack);var elements=new[]{ElementType.None,ElementType.Fire,ElementType.Water,ElementType.Wind,ElementType.Earth};var labels=new[]{"ムゾクセイ","ヒ","ミズ","カゼ","ツチ"};
            for(int i=0;i<elements.Length;i++){var value=new DepartureStyleDefinition("display-"+i,"ほのおA / test", "route-x",new TransformationAttackDefinition(elements[i]));string display=ClearReturnView.FormatDepartureStyleChoice(value);StringAssert.Contains(value.Name,display);StringAssert.Contains("ゾクセイ "+labels[i],display);StringAssert.Contains("route-x",display);Assert.AreEqual("ほのおA / test",value.Name);Assert.AreEqual(elements[i],value.Attack.Element);}
        }
        [TestCase(0,true,0)][TestCase(7,true,1)][TestCase(-1,true,0)][TestCase(12,true,0)][TestCase(7,false,0)]
        public void 出撃頁438は有効な選択先だけを初期表示し無効と未解放は既定頁にする(int selected,bool available,int page)
        {
            var root=new GameObject("DeparturePage438",typeof(RectTransform));try{
                var view=root.AddComponent<ClearReturnView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});var names=Enumerable.Range(0,10).Select(i=>"行き先"+i).ToArray();var unlocked=Enumerable.Repeat(true,10).ToArray();if(selected>=0&&selected<10)unlocked[selected]=available;int chosen=0,confirmed=0;
                view.RenderDungeonSelection(names,unlocked,selected,_=>chosen++,()=>confirmed++,()=>{},false,null,()=>{});
                Assert.AreEqual((page+1)+"/2",root.GetComponentsInChildren<Text>().Single(t=>t.name=="DungeonPage").text);
                Assert.IsTrue(root.GetComponentsInChildren<Button>().Any(b=>b.name=="DungeonChoice_"+(page*5)));Assert.AreEqual(0,chosen);Assert.AreEqual(0,confirmed);
                Assert.AreEqual(selected>=0&&selected<10&&available,root.GetComponentsInChildren<Button>().Single(b=>b.name=="ConfirmDungeonSelection").interactable);
            }finally{Object.DestroyImmediate(root);}
        }
        [Test] public void 出撃頁438は手動移動を保持し閉じて開いた時だけ現在選択へ戻す()
        {
            var root=new GameObject("DeparturePage438Manual",typeof(RectTransform));try{
                var view=root.AddComponent<ClearReturnView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});var names=Enumerable.Range(0,10).Select(i=>"行き先"+i).ToArray();var unlocked=Enumerable.Repeat(true,10).ToArray();int chosen=0,confirmed=0;
                void Render(int selected=7){view.RenderDungeonSelection(names,unlocked,selected,_=>chosen++,()=>confirmed++,()=>{},false,null,()=>{});}
                Button B(string name)=>root.GetComponentsInChildren<Button>().Single(b=>b.name==name);string Page()=>root.GetComponentsInChildren<Text>().Single(t=>t.name=="DungeonPage").text;
                Render();Assert.AreEqual("2/2",Page());B("PreviousDungeonPage").onClick.Invoke();Assert.AreEqual("1/2",Page());Render();Assert.AreEqual("1/2",Page());B("NextDungeonPage").onClick.Invoke();Assert.AreEqual("2/2",Page());
                B("PreviousDungeonPage").onClick.Invoke();root.SetActive(false);
                // 非再生fixtureではUnityの寿命通知を明示する。実際の開閉は通常Playerで確認する。
                typeof(ClearReturnView).GetMethod("OnDisable",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(view,null);root.SetActive(true);Render();Assert.AreEqual("2/2",Page());Render(1);Assert.AreEqual("1/2",Page());Assert.AreEqual(0,chosen);Assert.AreEqual(0,confirmed);
                view.RenderDungeonSelection(new string[0],new bool[0],-1,_=>chosen++,()=>confirmed++,()=>{},false,null,()=>{});Assert.IsFalse(root.GetComponentsInChildren<Button>().Any(b=>b.name=="NextDungeonPage"));Assert.IsFalse(B("ConfirmDungeonSelection").interactable);
            }finally{Object.DestroyImmediate(root);}
        }

        [Test] public void 出撃先表示は出撃と行き先確定を区別し未解放と空一覧を漏らさない()
        {
            var root=new GameObject("DepartureHierarchy",typeof(RectTransform));try{var v=root.AddComponent<ClearReturnView>();v.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});int calls=0;void Render(bool launch,int selected){v.RenderDungeonSelection(new[]{"テスト","secret"},new[]{true,false},selected,_=>{},()=>calls++,()=>{},false,null,()=>{},styleName:"キホン",descriptions:new[]{"テキのジョウホウ","secret-info"},startImmediately:launch);}Render(true,0);StringAssert.Contains("出撃",root.GetComponentsInChildren<Button>().Single(x=>x.name=="ConfirmDungeonSelection").GetComponentInChildren<Text>().text);StringAssert.Contains("テキのジョウホウ",root.GetComponentsInChildren<Text>().Single(x=>x.name=="DungeonPreviewInformation").text);Render(false,1);StringAssert.Contains("行き先を確定",root.GetComponentsInChildren<Button>().Single(x=>x.name=="ConfirmDungeonSelection").GetComponentInChildren<Text>().text);var all=string.Join("\n",root.GetComponentsInChildren<Text>().Select(x=>x.text));StringAssert.DoesNotContain("secret",all);StringAssert.Contains("未解放",all);Assert.IsFalse(root.GetComponentsInChildren<Button>().Single(x=>x.name=="ConfirmDungeonSelection").interactable);Assert.AreEqual(0,calls);v.RenderDungeonSelection(new string[0],new bool[0],-1,_=>{},()=>calls++,()=>{},false,null,()=>{});Assert.IsTrue(root.GetComponentsInChildren<Text>().Any(x=>x.name=="NoDepartureDungeons"));StringAssert.Contains("登録された行き先はありません。",root.GetComponentsInChildren<Text>().Single(t=>t.name=="NoDepartureDungeons").text);Assert.IsFalse(root.GetComponentsInChildren<Button>().Single(x=>x.name=="ConfirmDungeonSelection").interactable);Assert.AreEqual(0,calls);
            }finally{Object.DestroyImmediate(root);}
        }
        [Test] public void 行き先が一画面なら重複見出しや無効ページ操作を増やさず必要情報を保つ()
        {
            var root=new GameObject("DepartureSimple",typeof(RectTransform));try{var view=root.AddComponent<ClearReturnView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});view.RenderDungeonSelection(new[]{"イきサキA"},new[]{true},0,_=>{},()=>{},()=>{},false,null,()=>{},()=>{},"キホン",()=>{},new[]{false},new[]{""},new[]{"テキゾクセイ: ヒ / チケイ: マグマ"});var texts=root.GetComponentsInChildren<Text>();Assert.AreEqual(1,texts.Count(t=>t.text.Contains("イきサキA")));StringAssert.Contains("キホン",texts.Single(t=>t.name=="DungeonSelectionHelp").text);StringAssert.Contains("マグマ",texts.Single(t=>t.name=="DungeonPreviewInformation").text);Assert.IsFalse(root.GetComponentsInChildren<Button>().Any(b=>b.name=="NextDungeonPage"||b.name=="PreviousDungeonPage"));Assert.IsNull(root.transform.Find("DungeonSelectionContents/DungeonPreview"));Assert.IsTrue(root.GetComponentsInChildren<Button>().Single(b=>b.name=="ConfirmDungeonSelection").interactable);
            }finally{Object.DestroyImmediate(root);}
        }
        private static void RequireSeparateButtons(GameObject host)
        {
            var buttons=host.GetComponentsInChildren<Button>();
            Rect Area(RectTransform r){var points=new Vector3[4];r.GetWorldCorners(points);return Rect.MinMaxRect(points.Min(p=>p.x),points.Min(p=>p.y),points.Max(p=>p.x),points.Max(p=>p.y));}
            for(int i=0;i<buttons.Length;i++)for(int j=i+1;j<buttons.Length;j++)Assert.IsFalse(Area((RectTransform)buttons[i].transform).Overlaps(Area((RectTransform)buttons[j].transform)),buttons[i].name+" / "+buttons[j].name);
        }
        [TestCase(1920f,1080f,0)] [TestCase(1662.77f,1247.08f,0)] [TestCase(2199.64f,942.70f,0)]
        [TestCase(1920f,1080f,1)] [TestCase(1662.77f,1247.08f,1)] [TestCase(2199.64f,942.70f,1)]
        [TestCase(1920f,1080f,2)] [TestCase(1662.77f,1247.08f,2)] [TestCase(2199.64f,942.70f,2)]
        [TestCase(1920f,1080f,3)] [TestCase(1662.77f,1247.08f,3)] [TestCase(2199.64f,942.70f,3)]
        [TestCase(1920f,1080f,4)] [TestCase(1662.77f,1247.08f,4)] [TestCase(2199.64f,942.70f,4)]
        public void 帰還の各段階は基準配置を保ち幅と高さの境界へ等比で収まる(float width,float height,int mode)
        {
            var root=new GameObject("ReturnViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("ReturnView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");view.Initialize(font,_=>{},()=>{},()=>{},()=>{},()=>{},()=>{},()=>{},()=>{},()=>{},()=>{},()=>{});
                var profile=new ClearReturnProfile{Owned=Enumerable.Range(0,8).Select(n=>new OwnedCardCount{Id="card"+n,Name="テスト",Count=4}).ToArray()};var flow=new ClearReturnData{RunId="layout",Stage=mode==1?ClearReturnStage.Choosing:mode==2?ClearReturnStage.Awarded:ClearReturnStage.Returned,Candidates=Enumerable.Range(0,8).Select(n=>new ReturnCardData{Id="card"+n,Name="テスト"}).ToArray(),Selected=new[]{0,1,2}};
                for(int repeat=0;repeat<2;repeat++){
                    view.Render(profile,flow,mode==4,mode==4?"ホゾンをカクニンしてください。":null,mode==3);
                    foreach(var button in host.GetComponentsInChildren<Button>())RequireInside(viewport,(RectTransform)button.transform);RequireSeparateButtons(host);
                    var title=host.GetComponentsInChildren<Text>().Single(t=>t.name=="Title");RequireInside(viewport,title.rectTransform);Assert.AreSame(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),title.font);
                    var contents=host.transform.Find("ReturnContents");Assert.AreEqual(contents.localScale.x,contents.localScale.y);Assert.AreEqual(1,contents.localScale.z);if(width==1920){Assert.AreEqual(Vector3.one,contents.localScale);Assert.AreEqual(455,viewport.InverseTransformPoint(title.transform.position).y,.1);}
                }
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,0)] [TestCase(1662.77f,1247.08f,0)] [TestCase(2199.64f,942.70f,0)]
        [TestCase(1920f,1080f,1)] [TestCase(1662.77f,1247.08f,1)] [TestCase(2199.64f,942.70f,1)]
        [TestCase(1920f,1080f,2)] [TestCase(1662.77f,1247.08f,2)] [TestCase(2199.64f,942.70f,2)]
        public void 編成は確認と保存待ちを含め操作部が欠けず名前欄と説明が重ならない(float width,float height,int mode)
        {
            var root=new GameObject("DepartureViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("DepartureView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");view.Initialize(font,_=>{},()=>{},()=>{},()=>{});int closed=0;
                var profile=new ClearReturnProfile{Owned=Enumerable.Range(0,7).Select(n=>new OwnedCardCount{Id="card"+n,Name="テスト",Count=4}).ToArray()};var options=profile.Owned.Select(c=>new Card(c.Id,c.Name,1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,"")).ToArray();
                for(int repeat=0;repeat<2;repeat++){
                    view.RenderOwnedDeparture(profile,options,options,null,true,(_,__)=>{},()=>{},_=>closed++,()=>{},mode==2,save:()=>{},deckName:"ひらがなテスト",rename:_=>{},pending:mode==1,retrySave:()=>{});
                    foreach(var button in host.GetComponentsInChildren<Button>())RequireInside(viewport,(RectTransform)button.transform);RequireSeparateButtons(host);
                    var title=host.GetComponentsInChildren<Text>().Single(t=>t.name=="DepartureTitle");RequireInside(viewport,title.rectTransform);Assert.AreSame(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),title.font);
                    if(mode!=2){var input=host.GetComponentInChildren<InputField>();var rules=host.GetComponentsInChildren<Text>().Single(t=>t.name=="DepartureRules");var valid=host.GetComponentsInChildren<Text>().Single(t=>t.name=="DepartureValidation");float scale=host.transform.Find("DepartureContents").localScale.y;Assert.Greater(title.transform.position.y-title.rectTransform.rect.height*scale/2,input.transform.position.y+((RectTransform)input.transform).rect.height*scale/2);Assert.Greater(input.transform.position.y-((RectTransform)input.transform).rect.height*scale/2,rules.transform.position.y+rules.rectTransform.rect.height*scale/2);Assert.Greater(rules.transform.position.y-rules.rectTransform.rect.height*scale/2,valid.transform.position.y+valid.rectTransform.rect.height*scale/2);Assert.AreEqual("ひらがなテスト",input.text);Assert.AreEqual(mode!=1,input.interactable);}
                    if(mode==0)host.GetComponentsInChildren<Button>().Single(b=>b.name=="CloseOwnedDeparture").onClick.Invoke();
                    if(width==1920)Assert.AreEqual(Vector3.one,(mode==2?host.GetComponentInChildren<Olca.Presentation.Management.ConfirmationDialog>().transform.Find("DepartureDiscardContents"):host.transform.Find("DepartureContents")).localScale);
                }
                Assert.AreEqual(mode==0?2:0,closed);
            }finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void 帰還編成の等比補正はリサイズと他画面への切替で持ち越さない()
        {
            var root=new GameObject("ResizeViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(1920,1080);
            try{
                var host=new GameObject("ResizeView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});var profile=new ClearReturnProfile();var flow=new ClearReturnData{Stage=ClearReturnStage.Returned};view.Render(profile,flow,false,null);
                var update=typeof(ClearReturnView).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic);
                viewport.sizeDelta=new Vector2(2199.64f,942.70f);update.Invoke(view,null);foreach(var b in host.GetComponentsInChildren<Button>())RequireInside(viewport,(RectTransform)b.transform);Assert.Less(host.transform.Find("ReturnContents").localScale.x,1);
                view.RenderSavedDeckMenu(profile,null,false,()=>{},_=>{},_=>{},_=>{},_=>{},()=>{},()=>{});update.Invoke(view,null);Assert.AreEqual(Vector3.one,host.transform.Find("SavedDeckContents").localScale);
                viewport.sizeDelta=new Vector2(1920,1080);view.Render(profile,flow,false,null);update.Invoke(view,null);Assert.AreEqual(Vector3.one,host.transform.Find("ReturnContents").localScale);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,false)][TestCase(1662.77f,1247.08f,false)][TestCase(2199.64f,942.70f,false)]
        [TestCase(1920f,1080f,true)][TestCase(1662.77f,1247.08f,true)][TestCase(2199.64f,942.70f,true)]
        public void 保存デッキ画面は再表示と保存待ちでも操作部と見出しが画面内に収まる(float width,float height,bool pending)
        {
            var root=new GameObject("SavedDeckViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try{
                var host=new GameObject("SavedDeckView",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");view.Initialize(font,_=>{},()=>{},()=>{},()=>{});
                var profile=new ClearReturnProfile{SavedDecks=Enumerable.Range(0,6).Select(i=>new SavedDepartureDeck{Id="deck"+i,Name="テスト"+i}).ToArray(),EquippedDeckId="deck0"};int closes=0;
                var glass=Resources.Load<Sprite>("OlcaUI/description");Assert.IsNotNull(glass);var texture=glass.texture;
                for(int repeat=0;repeat<2;repeat++){
                    view.RenderSavedDeckMenu(profile,repeat==0?null:"ホゾンをカクニンしてください。",pending,()=>{},_=>{},_=>{},_=>{},_=>{},()=>closes++,()=>{},reload:()=>{});Canvas.ForceUpdateCanvases();
                    foreach(var button in host.GetComponentsInChildren<Button>())RequireInside(viewport,(RectTransform)button.transform);
                    var reading=host.transform.Find("SavedDeckContents");
                    foreach(var name in new[]{"DeckLibraryHeaderGlass","DeckLibraryListGlass"}){
                        var face=reading.GetComponentsInChildren<Image>().Single(image=>image.name==name);Assert.IsNull(face.sprite);Assert.That(face.color.a,Is.InRange(0.01f,0.99f));Assert.IsFalse(face.raycastTarget);RequireInside(viewport,face.rectTransform);
                    }
                    Assert.AreEqual("Olca/UI/LiquidGlass",reading.Find("LiquidGlassMenuSurface").GetComponent<Image>().material.shader.name);var panel=(RectTransform)reading.Find("DeckLibraryListGlass");var pageRect=(RectTransform)reading.Find("SavedDeckPage");var pagePosition=pageRect.anchoredPosition;var pageSize=pageRect.sizeDelta;
                    void RequireReadingGap(){var a=new Vector3[4];var b=new Vector3[4];panel.GetWorldCorners(a);pageRect.GetWorldCorners(b);Assert.GreaterOrEqual(a.Min(c=>reading.InverseTransformPoint(c).y),b.Max(c=>reading.InverseTransformPoint(c).y)+7.9f);Assert.AreEqual(pagePosition,pageRect.anchoredPosition);Assert.AreEqual(pageSize,pageRect.sizeDelta);}
                    RequireReadingGap();
                    foreach(var size in new[]{new Vector2(1920,1080),new Vector2(2199.64f,942.7f),new Vector2(width,height)}){
                        viewport.sizeDelta=size;Canvas.ForceUpdateCanvases();typeof(ClearReturnView).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Canvas.ForceUpdateCanvases();RequireReadingGap();
                    }
                    Assert.AreNotEqual(UiLook.Surface,host.GetComponent<Image>().color,"一覧だけを読み面へ切り替える");
                    var title=host.GetComponentsInChildren<Text>().Single(t=>t.name=="SavedDeckTitle");RequireInside(viewport,title.rectTransform);Assert.AreSame(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"),title.font);
                    var help=host.GetComponentsInChildren<Text>().Single(t=>t.name=="SavedDeckHelp");RequireInside(viewport,help.rectTransform);Assert.Less(help.rectTransform.position.y+help.rectTransform.rect.height/2,title.rectTransform.position.y-title.rectTransform.rect.height/2);var error=host.GetComponentsInChildren<Text>().Single(t=>t.name=="SavedDeckError");RequireInside(viewport,error.rectTransform);Assert.AreEqual(repeat==0,string.IsNullOrEmpty(error.text));Assert.AreEqual(repeat!=0,string.IsNullOrEmpty(help.text));

                    var close=host.GetComponentsInChildren<Button>().Single(t=>t.name=="CloseSavedDeckMenu");Assert.AreEqual(!pending,close.interactable);if(!pending)close.onClick.Invoke();
                    var footer=host.GetComponentsInChildren<Button>().Single(t=>t.name==(pending?"RetrySavedDeckSave":"ReloadSavedDecks"));if(width==1920)Assert.AreEqual(-493,viewport.InverseTransformPoint(footer.transform.position).y,.1);
                }
                Assert.AreEqual(pending?0:2,closes);
                var savedDeckReadingColor=host.GetComponent<Image>().color;
                view.RenderOwnedDeparture(profile,new Card[0],new Card[0],null,false,(_,__)=>{},()=>{},_=>{},()=>{},false,save:()=>{},deckName:"テスト");
                Assert.AreEqual(savedDeckReadingColor,host.GetComponent<Image>().color,"通常のDungeon編成と一覧は同じ読み面を使う");
                foreach(var name in new[]{"DepartureSummary","DepartureCandidates","SavedDeckName"})
                    Assert.IsNull(host.GetComponentsInChildren<Image>().Single(image=>image.name==name).sprite,"編成の読取面は色付きの下地を使う");
                Assert.IsFalse(host.GetComponentsInChildren<Image>().Any(image=>image.name=="DeckLibraryHeaderGlass"||image.name=="DeckLibraryListGlass"));
                Object.DestroyImmediate(host);Assert.IsTrue(glass!=null);Assert.IsTrue(texture!=null);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f,false)][TestCase(1662.77f,1247.08f,false)][TestCase(2199.64f,942.70f,false)]
        [TestCase(1920f,1080f,true)][TestCase(1662.77f,1247.08f,true)][TestCase(2199.64f,942.70f,true)]
        public void 店と削除画面は基準画面の余白を保ち四対三と横長でも操作部が切れない(float width,float height,bool removal)
        {
            var root=new GameObject("Viewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try
            {
                var host=new GameObject("Visit",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<ClearReturnView>();
                view.Initialize(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),_=>{},()=>{},()=>{},()=>{});
                for(int repeat=0;repeat<2;repeat++)
                {
                    if(removal)view.RenderVisitRemoval("テスト",Enumerable.Repeat("カードをエラんでください",6).ToArray(),new bool[6],2,20,false,false,_=>{},()=>{},()=>{},()=>{});
                    else view.RenderDungeonVisit("テスト",Enumerable.Repeat("テストカード / 10 ツウカ",3).ToArray(),new[]{true,true,true},-1,false,false,_=>{},()=>{},()=>{},()=>{},()=>{});
                    Canvas.ForceUpdateCanvases();
                    var buttons=host.GetComponentsInChildren<Button>();
                    foreach(var button in buttons)RequireInside(viewport,(RectTransform)button.transform);
                    Rect Area(RectTransform rect){var corners=new Vector3[4];rect.GetWorldCorners(corners);return Rect.MinMaxRect(corners.Min(c=>c.x),corners.Min(c=>c.y),corners.Max(c=>c.x),corners.Max(c=>c.y));}
                    var help=host.GetComponentsInChildren<Text>().Single(t=>t.name==(removal?"RemovalHelp":"VisitHelp"));
                    foreach(var button in buttons)Assert.IsFalse(Area(help.rectTransform).Overlaps(Area((RectTransform)button.transform)),"説明と操作部: "+button.name);
                    for(int i=0;i<buttons.Length;i++)for(int j=i+1;j<buttons.Length;j++)Assert.IsFalse(Area((RectTransform)buttons[i].transform).Overlaps(Area((RectTransform)buttons[j].transform)),buttons[i].name+" / "+buttons[j].name);
                    if(width==1920){var pause=host.GetComponentsInChildren<Button>().Single(b=>b.name=="PauseVisit");var point=viewport.InverseTransformPoint(pause.transform.position);Assert.AreEqual(780,point.x,.1);Assert.AreEqual(480,point.y,.1);}
                }
            }
            finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920f,1080f)][TestCase(1662.77f,1247.08f)][TestCase(2199.64f,942.70f)]
        public void 会話のポーズと既存操作は画面内に収まり基準画面の位置と日本語フォントを保持する(float width,float height)
        {
            var root=new GameObject("DialogueViewport",typeof(RectTransform));var viewport=(RectTransform)root.transform;viewport.sizeDelta=new Vector2(width,height);
            try
            {
                var host=new GameObject("Dialogue",typeof(RectTransform));host.transform.SetParent(root.transform,false);var view=host.AddComponent<DialogueView>();var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");int pauses=0;view.Initialize(font,()=>pauses++);
                view.Bind(new DialogueSession(new DialogueScript("layout",new[]{new DialogueLine("テスト")}),DialogueTextSpeed.Instant));Canvas.ForceUpdateCanvases();
                foreach(var button in host.GetComponentsInChildren<Button>())RequireInside(viewport,(RectTransform)button.transform);
                var pause=host.GetComponentsInChildren<Button>().Single(b=>b.name=="DialoguePause");pause.onClick.Invoke();Assert.AreEqual(1,pauses);var natural=Resources.Load<Font>("OlcaUI/LINESeedJP-Bold");Assert.NotNull(natural);Assert.AreSame(natural,pause.GetComponentInChildren<Text>().font);
                if(width==1920){var point=viewport.InverseTransformPoint(pause.transform.position);Assert.AreEqual(790,point.x,.1);Assert.AreEqual(455,point.y,.1);}
            }
            finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void 報酬の旧仮定義だけ試用ソードと明示し通常定義と加工品は変更しない()
        {
            var root=new GameObject("FallbackReward",typeof(RectTransform));
            try {
                var view=root.AddComponent<CardSelectionItemView>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                Text Label(string field){var obj=new GameObject(field,typeof(RectTransform),typeof(Text));obj.transform.SetParent(root.transform,false);var label=obj.GetComponent<Text>();typeof(CardSelectionItemView).GetField(field,flags).SetValue(view,label);return label;}
                var name=Label("cardNameText");var body=Label("cardDescText");
                var normal=new Card("heal","ヒール",2,CardRarity.Normal,CardCategory.Defense,ElementType.None,CardSeries.None,25,"HPを回復");
                foreach(var card in Olca.Core.Logic.Dungeon.CardRewardSystem.FallbackDefinitions){
                    string hash=CollectionDisplay.DefinitionHash(card);view.Setup(card);
                    Assert.AreEqual(CustomDisplay.Katakana($"試用ソード（{card.Id}）"),name.text);Assert.AreEqual(CustomDisplay.Katakana("剣攻撃の仮カード\n回復・防御効果なし\n威力30・無属性"),body.text);Assert.AreEqual(hash,CollectionDisplay.DefinitionHash(card));
                    view.Setup(normal);Assert.AreEqual(normal.Name,name.text);Assert.AreEqual(CustomDisplay.Katakana(normal.Description),body.text);
                }
                var different=new Card("heal","heal_card",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,31,"Fallback card");
                var original=Olca.Core.Logic.Dungeon.CardRewardSystem.CreateFallbackCard("heal",CardRarity.Normal);
                var tuned=original.ApplyTuning(new Card("tune","調律",0,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.None,0,""));
                foreach(var card in new[]{different,tuned,original.WithPowerMultiplier(1f)}){view.Setup(card);Assert.AreEqual(CustomDisplay.Katakana(card.Name),name.text);Assert.AreEqual(CustomDisplay.Katakana(card.Description),body.text);}
            }finally{Object.DestroyImmediate(root);}
        }

        [Test]
        public void 報酬の本絵は借用の正方形で再利用され本文とフォントを変換せず末尾まで保持する()
        {
            var root=new GameObject("RewardPresentation",typeof(RectTransform));var texture=new Texture2D(8,8);var art=Sprite.Create(texture,new Rect(0,0,8,8),new Vector2(.5f,.5f));
            try{
                var view=root.AddComponent<CardSelectionItemView>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;var font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");
                Text Label(string name,string field){var obj=new GameObject(name,typeof(RectTransform),typeof(Text));obj.transform.SetParent(root.transform,false);var label=obj.GetComponent<Text>();label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");typeof(CardSelectionItemView).GetField(field,flags).SetValue(view,label);return label;}
                var name=Label("Name","cardNameText");Label("Cost","cardCostText");Label("Rarity","cardRarityText");var body=Label("Description","cardDescText");
                string description=string.Join("\n",Enumerable.Repeat("前方1マス攻撃 ひらがな ABC",20));var card=new Card("sword","ソード",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,30,description);
                for(int repeat=0;repeat<2;repeat++){view.ConfigurePresentation(font,art);view.Setup(card);var image=root.transform.Find("RewardCardIllustration").GetComponent<Image>();Assert.AreSame(art,image.sprite);Assert.IsTrue(image.preserveAspect);Assert.IsFalse(image.raycastTarget);Assert.AreEqual(image.rectTransform.rect.width,image.rectTransform.rect.height);Assert.AreEqual(1,root.GetComponentsInChildren<Image>().Count(x=>x.name=="RewardCardIllustration"));Assert.AreSame(font,name.font);Assert.AreSame(font,body.font);Assert.AreEqual(CustomDisplay.Katakana(description),body.text);Assert.AreEqual(description,card.Description);var scroll=body.GetComponentInParent<ScrollRect>();Assert.NotNull(scroll.verticalScrollbar);Assert.AreEqual(ScrollRect.ScrollbarVisibility.AutoHide,scroll.verticalScrollbarVisibility);Assert.AreEqual(Navigation.Mode.None,scroll.verticalScrollbar.navigation.mode);Assert.Greater(scroll.content.rect.height,scroll.viewport.rect.height);Assert.GreaterOrEqual(scroll.content.rect.height,body.preferredHeight);Assert.AreEqual(1,scroll.verticalNormalizedPosition,.01f);scroll.verticalNormalizedPosition=0;}
                Assert.AreEqual(30,card.Power);Assert.AreEqual(1,card.Cost);Object.DestroyImmediate(root);root=null;Assert.IsTrue(art!=null);Assert.IsTrue(texture!=null);
            }finally{if(root!=null)Object.DestroyImmediate(root);Object.DestroyImmediate(art);Object.DestroyImmediate(texture);}
        }

        [TestCase(false)][TestCase(true)]
        public void 報酬の長い名前は元フォントと通常文字サイズを保ちながら名前欄へ収まる(bool longName)
        {
            var root=new GameObject("RewardName",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(280,360);
            try
            {
                var view=root.AddComponent<CardSelectionItemView>();var obj=new GameObject("Name",typeof(RectTransform),typeof(Text));obj.transform.SetParent(root.transform,false);var text=obj.GetComponent<Text>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=22;text.rectTransform.sizeDelta=new Vector2(280,40);var font=text.font;
                typeof(CardSelectionItemView).GetField("cardNameText",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,text);
                string name=longName?string.Concat(Enumerable.Repeat("テストカード",8)):"ソード";
                for(int repeat=0;repeat<2;repeat++){view.Setup(new Card("layout",name,1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,"テスト"));text.cachedTextGenerator.Populate(text.text,text.GetGenerationSettings(text.rectTransform.rect.size));Assert.GreaterOrEqual(text.cachedTextGenerator.characterCountVisible,name.Length);Assert.AreEqual(252,text.rectTransform.rect.width,.1);RequireInside((RectTransform)root.transform,text.rectTransform);Assert.AreSame(font,text.font);Assert.AreEqual(name,text.text);Assert.AreEqual(22,text.resizeTextMaxSize);if(!longName)Assert.AreEqual(22,text.cachedTextGenerator.fontSizeUsedForBestFit);}
            }
            finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void 報酬の見出しとフッターの間に横長画面でも本絵カードを収める()
        {
            foreach(var size in new[]{new Vector2(2199.64f,942.7f),new Vector2(1920,1080),new Vector2(1440,1080)}){
                var root=new GameObject("RewardViewport",typeof(RectTransform));
                try{
                    var rect=(RectTransform)root.transform;rect.sizeDelta=size;var view=root.AddComponent<CardSelectionView>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;var font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");
                    Assert.NotNull(font);typeof(CardSelectionView).GetField("containerRoot",flags).SetValue(view,root);view.ConfigurePresentation(font,null);
                    var items=Enumerable.Range(0,3).Select(i=>{var obj=new GameObject("Choice"+i,typeof(RectTransform));obj.transform.SetParent(root.transform,false);var item=obj.AddComponent<CardSelectionItemView>();item.ConfigurePresentation(font,null);return item;}).ToArray();
                    typeof(CardSelectionView).GetField("cardItems",flags).SetValue(view,items);typeof(CardSelectionView).GetMethod("UpdateChoiceLayout",flags).Invoke(view,null);
                    var header=(RectTransform)root.transform.Find("RewardHeader");float headerBottom=size.y/2+header.anchoredPosition.y-header.rect.height;
                    foreach(var item in items){var r=(RectTransform)item.transform;float half=r.rect.height*r.localScale.y/2;Assert.LessOrEqual(r.anchoredPosition.y+half,headerBottom-24+.01f);Assert.GreaterOrEqual(r.anchoredPosition.y-half,-size.y/2+112-.01f);Assert.AreEqual(r.localScale.x,r.localScale.y);}
                    if(size.y==1080)Assert.AreEqual(-5,((RectTransform)items[0].transform).anchoredPosition.y,.01f);
                }finally{Object.DestroyImmediate(root);}
            }
        }

        [Test]
        public void ダンジョン店の購入情報は不足額と購入後残高を表示しイベントの表示を変えない()
        {
            var root=new GameObject("ShopPurchaseClarity",typeof(RectTransform));try{
                ((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);var view=root.AddComponent<ClearReturnView>();view.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),null,null,null,null);
                var options=new[]{new DungeonVisitOption("sword",5,Create("sword",CardSeries.Sword))};int confirmed=0,cancelled=0,exited=0;
                Text Label(string name)=>root.GetComponentsInChildren<Text>().Single(t=>t.name==name);Button Control(string name)=>root.GetComponentsInChildren<Button>().Single(t=>t.name==name);
                void Draw(int selected,long money,bool can,bool shop)=>view.RenderDungeonVisit("店",new[]{"sword"},new[]{true},selected,false,can,_=>{},()=>confirmed++,()=>cancelled++,()=>exited++,()=>{},true,options,new[]{false},money,shop:shop);
                Draw(0,2,false,true);Assert.AreEqual(Color.white,Label("VisitOperationGuide").color);using(var generator=new TextGenerator()){var guide=Label("VisitOperationGuide");generator.Populate(guide.text,guide.GetGenerationSettings(guide.rectTransform.rect.size));Assert.AreEqual(guide.text.Length,generator.characterCountVisible);}StringAssert.Contains("3",Label("VisitPurchaseBalance").text);StringAssert.Contains("不足",Label("VisitPurchaseBalance").text);Assert.IsFalse(Control("ConfirmVisit").interactable);StringAssert.Contains("選択取消",Label("VisitOperationGuide").text);
                Draw(0,10,true,true);StringAssert.Contains("購入後 5",Label("VisitPurchaseBalance").text);Assert.AreEqual("購入する",Control("ConfirmVisit").GetComponentInChildren<Text>().text);Control("ConfirmVisit").onClick.Invoke();Assert.AreEqual(1,confirmed);Assert.AreEqual(5,options[0].Price);
                Control("CancelVisit").onClick.Invoke();Assert.AreEqual(1,cancelled);Assert.AreEqual(0,exited);
                Draw(-1,10,false,true);Assert.IsFalse(Control("CancelVisit").interactable);StringAssert.Contains("退出して保存",Label("VisitOperationGuide").text);StringAssert.Contains("退出時に保存",Label("VisitHelp").text);
                Draw(0,10,true,false);Assert.IsFalse(root.GetComponentsInChildren<Text>().Any(t=>t.name=="VisitOperationGuide"));Assert.AreEqual("選択を確定",Control("ConfirmVisit").GetComponentInChildren<Text>().text);
            }finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void ダンジョン店の五商品は三行スクロールに収まり購入情報と操作部が交差しない()
        {
            var root=new GameObject("ShopPurchaseLayout",typeof(RectTransform));try{
                ((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);var view=root.AddComponent<ClearReturnView>();view.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),null,null,null,null);var options=Enumerable.Range(0,5).Select(i=>new DungeonVisitOption("item"+i,5,Create("sword",CardSeries.Sword))).ToArray();
                view.RenderDungeonVisit("店",options.Select(o=>o.Label).ToArray(),Enumerable.Repeat(true,5).ToArray(),0,false,true,_=>{},()=>{},()=>{},()=>{},()=>{},true,options,new bool[5],10,shop:true);Canvas.ForceUpdateCanvases();
                var area=root.GetComponentsInChildren<ScrollRect>().Single(s=>s.name=="VisitOptionsScroll");Assert.Greater(area.content.rect.height,area.viewport.rect.height);Assert.IsTrue(root.GetComponentsInChildren<Button>().Single(b=>b.name=="VisitOption_4").transform.IsChildOf(area.content));
                var guide=root.GetComponentsInChildren<Text>().Single(t=>t.name=="VisitOperationGuide").rectTransform;var confirm=(RectTransform)root.GetComponentsInChildren<Button>().Single(b=>b.name=="ConfirmVisit").transform;Assert.Greater(guide.anchoredPosition.y-guide.rect.height/2,confirm.anchoredPosition.y+confirm.rect.height/2);
            }finally{Object.DestroyImmediate(root);}
        }

        [Test]
        public void 店の型付き表示は表示順の価格と専用アイコンを借用し不足通貨での選択と他画面の面を保つ()
        {
            var root=new GameObject("ShopTypedPresentation",typeof(RectTransform));var texture=new Texture2D(8,8);var sprite=Sprite.Create(texture,new Rect(0,0,8,8),new Vector2(.5f,.5f));
            try{
                ((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);var view=root.AddComponent<ClearReturnView>();view.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),null,null,null,null);int chosen=-1;
                var details=new[]{new DungeonVisitOption("heal",long.MaxValue,Create("heal",CardSeries.Sword)),new DungeonVisitOption("sword",10,Create("sword",CardSeries.Sword))};var enabled=new[]{true,false};var purchased=new[]{false,true};var names=new[]{"legacy 1","legacy 2"};
                view.RenderDungeonVisit("ショップ",names,enabled,0,false,false,i=>chosen=i,()=>{},()=>{},()=>{},()=>{},true,details,purchased,0,_=>sprite);Canvas.ForceUpdateCanvases();
                var price=root.GetComponentsInChildren<Text>().Single(t=>t.name=="VisitPrice_0");StringAssert.Contains(long.MaxValue.ToString(),price.text);price.cachedTextGenerator.Populate(price.text,price.GetGenerationSettings(price.rectTransform.rect.size));Assert.GreaterOrEqual(price.cachedTextGenerator.characterCountVisible,price.text.Length);
                Assert.AreEqual(details[0].Label,root.GetComponentsInChildren<Text>().Single(t=>t.name=="VisitOption_0Label").text);StringAssert.Contains("購入済み",root.GetComponentsInChildren<Text>().Single(t=>t.name=="VisitState_1").text);
                var image=root.GetComponentsInChildren<Image>().Single(i=>i.name=="VisitCardIcon_0");Assert.AreSame(sprite,image.sprite);Assert.IsTrue(image.preserveAspect);Assert.IsFalse(image.raycastTarget);
                var select=root.GetComponentsInChildren<Button>().Single(b=>b.name=="VisitOption_0");Assert.IsTrue(select.interactable);Assert.IsFalse(root.GetComponentsInChildren<Button>().Single(b=>b.name=="ConfirmVisit").interactable);Assert.AreEqual(-1,chosen);select.onClick.Invoke();Assert.AreEqual(0,chosen);
                Assert.AreEqual("legacy 1",names[0]);Assert.AreEqual(long.MaxValue,details[0].Price);Assert.IsTrue(enabled[0]);Assert.IsFalse(purchased[0]);
                var dense=Enumerable.Range(0,5).Select(i=>new DungeonVisitOption("dense"+i,10,new Card("long",string.Concat(Enumerable.Repeat("ヒールのナガいナマエ",7)),1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,1,"セツメイ"))).ToArray();view.RenderDungeonVisit("ショップ",dense.Select(o=>o.Label).ToArray(),Enumerable.Repeat(true,5).ToArray(),1,false,true,_=>{},()=>{},()=>{},()=>{},()=>{},true,dense,new bool[5],100,_=>sprite);
                var row=root.GetComponentsInChildren<Button>().Single(b=>b.name=="VisitOption_1");var rowRect=(RectTransform)row.transform;var nameLabel=row.GetComponentInChildren<Text>();Assert.LessOrEqual(nameLabel.rectTransform.anchoredPosition.y+nameLabel.rectTransform.rect.height/2,rowRect.rect.height/2-10);nameLabel.cachedTextGenerator.Populate(nameLabel.text,nameLabel.GetGenerationSettings(nameLabel.rectTransform.rect.size));Assert.GreaterOrEqual(nameLabel.cachedTextGenerator.characterCountVisible,nameLabel.text.Length);
                var descriptionLabel=root.GetComponentsInChildren<Text>().Single(t=>t.name=="VisitDescription_1");Assert.GreaterOrEqual(descriptionLabel.rectTransform.anchoredPosition.y-descriptionLabel.rectTransform.rect.height/2,rowRect.anchoredPosition.y-rowRect.rect.height/2+10);
                view.RenderVisitRemoval("削除",new[]{"A"},new[]{false},1,10,false,false,_=>{},()=>{},()=>{},()=>{});Assert.AreEqual(new Color(.025f,.075f,.10f,.985f),root.GetComponent<Image>().color);view.RenderCollection(new string[0],new CollectionRecipeRow[0],false,null,()=>{},()=>{});Assert.AreEqual(UiLook.Surface,root.GetComponent<Image>().color);Object.DestroyImmediate(root);root=null;Assert.IsTrue(sprite!=null);Assert.IsTrue(texture!=null);
            }finally{if(root!=null)Object.DestroyImmediate(root);Object.DestroyImmediate(sprite);Object.DestroyImmediate(texture);}
        }

        [TestCase(ClearReturnStage.Choosing)][TestCase(ClearReturnStage.Awarded)]
        public void 帰還の選択と確定結果は完全一致の旧仮カードだけ共通名を使い保存値を変えない(ClearReturnStage stage)
        {
            var root=new GameObject("ReturnTrialNames",typeof(RectTransform));
            try {
                ((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);var view=root.AddComponent<ClearReturnView>();view.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),null,null,null,null);
                var original=Olca.Core.Logic.Dungeon.CardRewardSystem.CreateFallbackCard("heal",CardRarity.Normal);
                var normal=new Card("heal","ヒール",1,CardRarity.Normal,CardCategory.Defense,ElementType.None,CardSeries.None,25,"HPを回復");
                void Check(Card candidateCard,Card resolved,System.Action<ReturnCardData> change,bool trial){
                    var candidate=new ReturnCardData{Id=candidateCard.Id,Name=candidateCard.Name,Rarity=candidateCard.Rarity,Level=candidateCard.ExceedLevel,ValueHash=CollectionDisplay.DefinitionHash(candidateCard)};change?.Invoke(candidate);
                    string saved=JsonUtility.ToJson(candidate),hash=resolved==null?null:CollectionDisplay.DefinitionHash(resolved);
                    view.ConfigureMenuNavigation(null,_=>resolved);
                    var flow=new ClearReturnData{RunId="trial-return",Stage=stage,Outcome=RunReturnOutcome.Cleared,Candidates=new[]{candidate},Selected=new[]{0},ReturnedMaxHp=100,ReturnedAttack=10};
                    view.Render(new ClearReturnProfile(),flow,false,null);
                    string expected=trial?CustomDisplay.CardDisplayName(candidateCard):candidate.Name;
                    var label=root.GetComponentsInChildren<Text>().Single(x=>x.name==(stage==ClearReturnStage.Choosing?"CarryCard_0Label":"AwardCards"));StringAssert.Contains(expected,label.text);if(!trial)StringAssert.DoesNotContain("シヨウソード",label.text);
                    Assert.AreEqual(saved,JsonUtility.ToJson(candidate));if(resolved!=null)Assert.AreEqual(hash,CollectionDisplay.DefinitionHash(resolved));
                }
                foreach(var card in Olca.Core.Logic.Dungeon.CardRewardSystem.FallbackDefinitions){Check(card,card,null,true);Check(normal,normal,null,false);}
                var different=new Card("heal","heal_card",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,31,"Fallback card");
                Check(original,different,null,false);Check(original,original,c=>c.ValueHash=null,false);Check(original,null,null,false);
                Check(original,original,c=>c.Id="other",false);Check(original,original,c=>c.Name="元のナマエ",false);Check(original,original,c=>c.Rarity=CardRarity.Limited,false);Check(original,original,c=>c.Level=ExceedLevel.Lv1,false);
                var tuned=original.ApplyTuning(new Card("tune","調律",0,CardRarity.Normal,CardCategory.Tuning,ElementType.None,CardSeries.None,0,""));Check(tuned,tuned,null,false);var copy=original.WithPowerMultiplier(1f);Check(copy,copy,null,false);
            }finally{Object.DestroyImmediate(root);}
        }

        [Test]
        public void 帰還miniは候補の定義ハッシュで解決した素材だけを借用し未解決時に別絵を流用しない()
        {
            var root=new GameObject("ReturnMiniBinding",typeof(RectTransform));var texture=new Texture2D(8,8);var sprite=Sprite.Create(texture,new Rect(0,0,8,8),new Vector2(.5f,.5f));
            try{
                ((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);var view=root.AddComponent<ClearReturnView>();view.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),null,null,null,null);var card=Create("same",CardSeries.Sword);string hash=CollectionDisplay.DefinitionHash(card),requested=null;
                view.ConfigureMenuNavigation(null,owned=>{requested=owned.DefinitionHash;return owned.DefinitionHash==hash?card:null;},_=>sprite);var profile=new ClearReturnProfile{Revision=3};var candidate=new ReturnCardData{Id=card.Id,Name=card.Name,Rarity=card.Rarity,Level=card.ExceedLevel,ValueHash=hash};var flow=new ClearReturnData{RunId="binding",Stage=ClearReturnStage.Awarded,Outcome=RunReturnOutcome.Cleared,Candidates=new[]{candidate},Selected=new[]{0},ReturnedMaxHp=100,ReturnedAttack=10};
                view.Render(profile,flow,false,null);Assert.AreEqual(hash,requested);var image=root.GetComponentsInChildren<Image>().Single(i=>i.name=="ReturnCardIcon_0");Assert.AreSame(sprite,image.sprite);Assert.IsTrue(image.preserveAspect);Assert.IsFalse(image.raycastTarget);Assert.AreEqual(3,profile.Revision);Assert.IsEmpty(profile.Owned);
                candidate.ValueHash="unresolved";view.Render(profile,flow,false,null);Assert.AreEqual("unresolved",requested);Assert.IsFalse(root.GetComponentsInChildren<Image>().Any(i=>i.name=="ReturnCardIcon_0"));Assert.IsTrue(root.GetComponentsInChildren<Text>().Any(t=>t.name=="ReturnCardIndex_0"));Object.DestroyImmediate(root);root=null;Assert.IsTrue(sprite!=null);Assert.IsTrue(texture!=null);
            }finally{if(root!=null)Object.DestroyImmediate(root);Object.DestroyImmediate(sprite);Object.DestroyImmediate(texture);}
        }

        [Test]
        public void 削除の型付き表示は現在性能と取得区分を分け対象表示を再描画し参照を保持する()
        {
            var root=new GameObject("TypedRemoval",typeof(RectTransform));var texture=new Texture2D(8,8);var sprite=Sprite.Create(texture,new Rect(0,0,8,8),new Vector2(.5f,.5f));
            try{((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);var view=root.AddComponent<ClearReturnView>();view.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),null,null,null,null);var cards=new[]{new Card("same","ナマエ",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,30,""),new Card("same","ナマエ",2,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,60,"")};var selected=new[]{true,false};int choice=-1;var seen=new List<Card>();
                view.RenderVisitRemoval("削除",new[]{"legacy0","legacy1"},selected,1,5,false,true,i=>choice=i,()=>{},()=>{},()=>{},cards,new[]{false,true},c=>{seen.Add(c);return sprite;});Assert.AreEqual(-1,choice);Assert.AreSame(cards[0],seen[0]);Assert.AreSame(cards[1],seen[1]);StringAssert.Contains("60",root.GetComponentsInChildren<Text>().Single(t=>t.name=="RemovalPower_1").text);StringAssert.Contains("2",root.GetComponentsInChildren<Text>().Single(t=>t.name=="RemovalCost_1").text);StringAssert.Contains("攻略中取得",root.GetComponentsInChildren<Text>().Single(t=>t.name=="RemovalOrigin_1").text);Assert.IsTrue(root.GetComponentsInChildren<Image>().Any(i=>i.name=="RemovalSelected_0"));Assert.IsFalse(root.GetComponentsInChildren<Image>().Any(i=>i.name=="RemovalSelected_1"));Assert.IsTrue(root.GetComponentsInChildren<Button>().Single(b=>b.name=="ConfirmVisitRemoval").interactable);root.GetComponentsInChildren<Button>().Single(b=>b.name=="RemovalCard_1").onClick.Invoke();Assert.AreEqual(1,choice);Assert.IsTrue(selected[0]);Assert.IsFalse(selected[1]);
                view.RenderVisitRemoval("削除",new[]{"legacy0","legacy1"},new bool[2],1,5,false,false,_=>{},()=>{},()=>{},()=>{},cards,new[]{false,true},_=>sprite);Assert.IsFalse(root.GetComponentsInChildren<Image>().Any(i=>i.name.StartsWith("RemovalSelected_")));Assert.IsFalse(root.GetComponentsInChildren<Button>().Single(b=>b.name=="ConfirmVisitRemoval").interactable);Object.DestroyImmediate(root);root=null;Assert.IsTrue(sprite!=null);Assert.AreEqual(60,cards[1].Power);
            }finally{if(root!=null)Object.DestroyImmediate(root);Object.DestroyImmediate(sprite);Object.DestroyImmediate(texture);}
        }
        [Test]
        public void 所持一覧は定義別のminiと枚数をページ往復で保ち出撃先名と保存状態を変えない()
        {
            var root=new GameObject("OwnedRows",typeof(RectTransform));var texture=new Texture2D(8,8);var sprite=Sprite.Create(texture,new Rect(0,0,8,8),new Vector2(.5f,.5f));
            try{((RectTransform)root.transform).sizeDelta=new Vector2(1920,1080);var view=root.AddComponent<ClearReturnView>();view.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),null,null,null,null,()=>{});var cards=Enumerable.Range(0,10).Select(i=>new Card(i<2?"same":"id"+i,"ナマエ",1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,10+i,"")).ToArray();var profile=new ClearReturnProfile{Revision=3,Owned=cards.Select((c,i)=>new OwnedCardCount{Id=c.Id,Name=c.Name,Rarity=c.Rarity,Level=c.ExceedLevel,DefinitionHash=CollectionDisplay.DefinitionHash(c),Count=i%4+1}).ToArray()};var flow=new ClearReturnData{RunId="owned",Outcome=RunReturnOutcome.Cleared,Stage=ClearReturnStage.Returned,ReturnedMaxHp=100,ReturnedAttack=10};var powers=new List<int>();view.ConfigureMenuNavigation(null,o=>cards.Single(c=>OwnedDefinition.CardMatches(o,c)),c=>{powers.Add(c.Power);return sprite;});view.Render(profile,flow,false,null,false,"テストダンジョン");Assert.AreEqual(10,powers[0]);Assert.AreEqual(11,powers[1]);Assert.AreSame(sprite,root.GetComponentsInChildren<Image>().Single(i=>i.name=="OwnedCardIcon_0").sprite);var stale=root.GetComponentsInChildren<Button>().Single(b=>b.name=="OwnedCardDetails_0").onClick;
                root.GetComponentsInChildren<Button>().Single(b=>b.name=="ReturnNextPage").onClick.Invoke();StringAssert.Contains("テストダンジョン",root.GetComponentsInChildren<Text>().Single(t=>t.name=="NextDepartureLabel").text);Assert.IsTrue(root.GetComponentsInChildren<Button>().Any(b=>b.name=="OwnedCardDetails_8"));StringAssert.Contains("1/4",root.GetComponentsInChildren<Text>().Single(t=>t.name=="OwnedCardCount_0").text);stale.Invoke();Assert.IsFalse(root.GetComponentsInChildren<Text>().Any(t=>t.name=="ReadonlyCardTitle"));root.GetComponentsInChildren<Button>().Single(b=>b.name=="ReturnPreviousPage").onClick.Invoke();Assert.IsTrue(root.GetComponentsInChildren<Button>().Any(b=>b.name=="OwnedCardDetails_0"));Assert.AreEqual(3,profile.Revision);Assert.AreEqual(1,profile.Owned[0].Count);Assert.AreEqual(ClearReturnStage.Returned,flow.Stage);
                view.RenderDungeonVisit("店",Enumerable.Repeat("x",8).ToArray(),Enumerable.Repeat(true,8).ToArray(),-1,false,false,_=>{},()=>{},()=>{},()=>{},()=>{},true,Enumerable.Repeat(new DungeonVisitOption("x",5,cards[0]),8).ToArray(),new bool[8],100,_=>sprite);var scroll=root.GetComponentsInChildren<ScrollRect>().Single(x=>x.name=="VisitOptionsScroll");Assert.Greater(scroll.content.rect.height,scroll.viewport.rect.height);foreach(var prefix in new[]{"VisitOption_7","VisitPrice_7","VisitState_7","VisitDescription_7","VisitCardIcon_7"})Assert.IsTrue(root.GetComponentsInChildren<RectTransform>().Single(x=>x.name==prefix).IsChildOf(scroll.content),prefix);Assert.IsFalse((bool)typeof(Olca.Unity.MenuPadScope).GetField("directionScroll",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(view)));
            }finally{Object.DestroyImmediate(root);Object.DestroyImmediate(sprite);Object.DestroyImmediate(texture);}
        }

        [Test]
        public void 店の削除案内は現在枚数の漢字だけをカナにして助詞を保持する()
            =>Assert.AreEqual("カードサクジョ 2マイ（ゲンザイマイスウまで）",CustomDisplay.Katakana("カード削除 2枚（現在枚数まで）"));

        [TestCase("？？？　未入手のカードA 1/2", "？？？　ミニュウシュのカードA 1/2")]
        [TestCase("未公開レシピはありません", "ミコウカイレシピはありません")]
        [TestCase("公開済み：？？？ ＋ ？？？ → テスト", "コウカイズみ：？？？ ＋ ？？？ → テスト")]
        [TestCase("素材定義未特定のため説明は非表示", "ソザイテイギミトクテイのためセツメイはヒヒョウジ")]
        public void 図鑑の表示は漢字だけをカナにして元の文字を保持する(string original,string expected)
        {
            Assert.AreEqual(expected,CustomDisplay.Katakana(original));
            var card=Create("unknown",CardSeries.Sword);var profile=new ClearReturnProfile();
            Assert.AreEqual("？？？　ミニュウシュ",CustomDisplay.Katakana(CollectionDisplay.CardText(profile,card)));
            Assert.IsFalse(CollectionDisplay.IsKnown(profile,card));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void 再初期化は共通ボタンの濃色文字と既存フォント操作を保持する(bool visible)
        {
            var root=new GameObject("ReusedCustomScreen",typeof(RectTransform));
            try
            {
                var view=root.AddComponent<CustomScreenView>();
                var confirmObject=new GameObject("Confirm",typeof(RectTransform),typeof(Image),typeof(Button));confirmObject.transform.SetParent(root.transform,false);
                typeof(CustomScreenView).GetField("confirmButton",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,confirmObject.GetComponent<Button>());
                var buttonObject=new GameObject("Inspection",typeof(RectTransform),typeof(Image),typeof(Button));
                buttonObject.transform.SetParent(root.transform,false);
                var labelObject=new GameObject("Label",typeof(RectTransform),typeof(Text));labelObject.transform.SetParent(buttonObject.transform,false);
                var label=labelObject.GetComponent<Text>();label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");label.text="ジブン";
                var button=buttonObject.GetComponent<Button>();int clicks=0;button.onClick.AddListener(()=>clicks++);UiLook.Button(button);
                var originalFont=label.font;buttonObject.SetActive(visible);
                var detailObject=new GameObject("Description",typeof(RectTransform),typeof(Text));detailObject.transform.SetParent(root.transform,false);
                var detail=detailObject.GetComponent<Text>();UiLook.Label(detail);
                // パッド案内はButton配下ではなく、明るい専用パネル上で再利用される。
                var guidePanel=new GameObject("CustomPadGuidePanel",typeof(RectTransform),typeof(Image));guidePanel.transform.SetParent(root.transform,false);UiLook.Face(guidePanel.GetComponent<Image>());
                var guideObject=new GameObject("CustomPadGuide",typeof(RectTransform),typeof(Text));guideObject.transform.SetParent(guidePanel.transform,false);
                var guide=guideObject.GetComponent<Text>();guide.font=originalFont;guide.text="Pad South: センタク / East: トリケシ";UiLook.Label(guide);guidePanel.SetActive(visible);
                typeof(CustomScreenView).GetField("padGuide",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,guide);
                for(int i=0;i<2;i++)
                {
                    view.Initialize(new CustomScreenSystem(new Deck(new List<Card>())));
                    Assert.AreEqual(UiLook.Ink,label.color,"淡い共通ボタン上の文字を白へ戻さない");
                    Assert.AreSame(originalFont,label.font);Assert.AreEqual("ジブン",label.text);
                    Assert.AreEqual(Color.white,detail.color,"暗い背景上の本文は従来の白文字を維持する");
                    Assert.AreEqual(UiLook.Ink,guide.color,"再戦でも明るいパッド案内の文字を白へ戻さない");
                    Assert.AreSame(originalFont,guide.font);Assert.AreEqual(visible,guidePanel.activeSelf);
                    Assert.AreEqual(visible,buttonObject.activeSelf);button.onClick.Invoke();
                }
                Assert.AreEqual(2,clicks);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void カード詳細は全補正と複数効果をカナ表示し無敵削り値や敵補正を公開しない()
        {
            var card=Create("テスト",CardSeries.Sword);card.Modifier.BonusDamage=-5;card.Modifier.CostAdjustment=2;card.Modifier.DamageMultiplier=1.5f;card.Modifier.ElementOverride=ElementType.Fire;
            foreach(var type in System.Enum.GetValues(typeof(AdditionalEffectType)).Cast<AdditionalEffectType>())card.Modifier.AdditionalEffects.Add(new AdditionalEffect{EffectType=type,Power=2,Duration=1.25f,HitCount=4,Trigger=DerivativeTrigger.OnDamage,PoisonIntervalFrames=30,TargetOffset=new Olca.Core.Domain.Vector2Int(-2,1),DelayTime=.5f,CancelOnHole=true});
            var before=card.GetFinalPower();var text=CustomDisplay.CardDetails(card);StringAssert.Contains("コスト: 5 / イリョク: "+before,text);StringAssert.Contains("コスト +2",text);StringAssert.Contains("イリョク -5",text);StringAssert.Contains("バイリツ 1.5",text);StringAssert.Contains("ゾクセイ ヘンコウ ヒ",text);StringAssert.Contains("タダンヒット",text);StringAssert.Contains("4 ヒット",text);StringAssert.Contains("チエン 0.5",text);StringAssert.Contains("イチ -2,1",text);StringAssert.Contains("30 フレーム",text);Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(text,"[一-鿿]"));StringAssert.DoesNotContain("ムテキ",text);StringAssert.DoesNotContain("キョウジンド",text);StringAssert.DoesNotContain("ヨソク",text);StringAssert.DoesNotContain("Normal",text);StringAssert.Contains("ツウジョウ",text);Assert.AreEqual(before,card.GetFinalPower());
        }
        [Test]
        public void カード詳細は相殺する調律も現在段階ごとに残し表示で履歴を変更しない()
        {
            var target=Create("テスト",CardSeries.Sword);var table=new Dictionary<int,CardModifier>{{1,new CardModifier{BonusDamage=5}},{2,new CardModifier{BonusDamage=10}}};
            var first=Olca.Core.Logic.Battle.TuningEvaluator.Evaluate(target,new TuningGrantDefinition("a",new[]{new TuningEffectDefinition("a",2,table)},fixedCostAdjustment:1));Assert.IsTrue(first.IsSuccess);
            var second=Olca.Core.Logic.Battle.TuningEvaluator.Evaluate(first.ResultCard,new TuningGrantDefinition("b",new[]{new TuningEffectDefinition("b",1,new Dictionary<int,CardModifier>{{1,new CardModifier{BonusDamage=-10}}})},fixedCostAdjustment:-1));Assert.IsTrue(second.IsSuccess);
            string text=CustomDisplay.CardDetails(second.ResultCard);StringAssert.Contains("ダンカイ 2",text);StringAssert.Contains("イリョク +10",text);StringAssert.Contains("イリョク -10",text);StringAssert.Contains("コスト +1",text);StringAssert.Contains("コスト -1",text);Assert.AreEqual(2,second.ResultCard.TuningCount);
        }
        [TestCase(-100,false,1)] [TestCase(100,true,0)] [TestCase(0,false,3)]
        public void カード詳細の実効コストは最低値と専用ゼロ効果に従う(int change,bool zero,int expected)
        {var card=Create("テスト",CardSeries.Sword);card.Modifier.CostAdjustment=change;card.Modifier.ZeroCost=zero;StringAssert.Contains("コスト: "+expected,CustomDisplay.CardDetails(card));}
        [Test]
        public void カード詳細は数値の表現範囲外でも画面を壊さず明示し桁と小数は文化に依存しない()
        {
            var card=Create("テスト",CardSeries.Sword);card.Modifier.CostAdjustment=int.MaxValue;card.Modifier.DamageMultiplier=float.MaxValue;var old=System.Globalization.CultureInfo.CurrentCulture;
            try{System.Globalization.CultureInfo.CurrentCulture=new System.Globalization.CultureInfo("fr-FR");var text=CustomDisplay.CardDetails(card);StringAssert.Contains("コスト: ハンイガイ / イリョク: ハンイガイ",text);card.Modifier.DamageMultiplier=1.25f;StringAssert.Contains("バイリツ 1.25",CustomDisplay.CardDetails(card));}finally{System.Globalization.CultureInfo.CurrentCulture=old;}
        }
        [Test]
        public void 長い調律詳細は既存枠内でスクロールしfocus切替で先頭へ戻る()
        {
            var root=new GameObject("DetailOverflow",typeof(RectTransform),typeof(Canvas));
            try{
                var flags=BindingFlags.Instance|BindingFlags.NonPublic;var view=root.AddComponent<CustomScreenView>();var obj=new GameObject("Description",typeof(RectTransform),typeof(Text));obj.transform.SetParent(root.transform,false);var text=obj.GetComponent<Text>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=28;text.rectTransform.sizeDelta=new Vector2(300,100);
                typeof(CustomScreenView).GetField("selectedCardDescription",flags).SetValue(view,text);typeof(CustomScreenView).GetMethod("EnsureCardDescriptionScroll",flags).Invoke(view,null);
                var a=Create("テストA",CardSeries.Sword);for(int i=0;i<50;i++)a.Modifier.AdditionalEffects.Add(new AdditionalEffect{EffectType=AdditionalEffectType.Poison,Power=i+1,Duration=2});var b=Create("テストB",CardSeries.Sword);typeof(CustomScreenView).GetField("inputHand",flags).SetValue(view,new List<Card>{a,b});
                typeof(CustomScreenView).GetMethod("UpdateCursorCardDisplay",flags).Invoke(view,new object[]{0});typeof(CustomScreenView).GetMethod("RefreshKana",flags).Invoke(view,null);var scroll=obj.GetComponentInParent<ScrollRect>();Assert.AreEqual(new Vector2(300,100),scroll.viewport.sizeDelta);Assert.Greater(text.rectTransform.rect.height,100);Assert.IsNotNull(scroll.verticalScrollbar);Assert.AreEqual(ScrollRect.ScrollbarVisibility.AutoHide,scroll.verticalScrollbarVisibility);Assert.Less(text.rectTransform.rect.width,scroll.viewport.rect.width,"バーの内側へ本文を収める");StringAssert.Contains("イリョク 50",text.text);Assert.IsFalse(text.resizeTextForBestFit);scroll.verticalNormalizedPosition=0;
                typeof(CustomScreenView).GetMethod("UpdateCursorCardDisplay",flags).Invoke(view,new object[]{1});typeof(CustomScreenView).GetMethod("RefreshKana",flags).Invoke(view,null);StringAssert.StartsWith("テストB",text.text);Assert.AreEqual(1,scroll.verticalNormalizedPosition,.01);StringAssert.DoesNotContain("イリョク 50",text.text);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1f)] [TestCase(1.956f)] [TestCase(2f)]
        public void 長文末尾はCanvas倍率変更でも文字生成から欠落せず詳細の高さを再計算する(float scale)
        {
            var root=new GameObject("ScaledDetail",typeof(RectTransform),typeof(Canvas));
            try{var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.scaleFactor=scale;var area=new GameObject("Area",typeof(RectTransform),typeof(ScrollRect),typeof(RectMask2D));area.transform.SetParent(root.transform,false);var rect=(RectTransform)area.transform;rect.sizeDelta=new Vector2(380,270);var obj=new GameObject("Text",typeof(RectTransform),typeof(Text));obj.transform.SetParent(area.transform,false);var text=obj.GetComponent<Text>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=28;text.rectTransform.anchorMin=new Vector2(0,1);text.rectTransform.anchorMax=Vector2.one;text.rectTransform.pivot=new Vector2(.5f,1);text.rectTransform.sizeDelta=Vector2.zero;text.text=string.Join("\n",Enumerable.Range(0,50).Select(i=>"テスト "+i+" / イリョク 123 / 1.25 ビョウ"))+"\nサイゴノコウカ";
                var scroll=area.GetComponent<ScrollRect>();scroll.viewport=rect;scroll.content=text.rectTransform;typeof(CustomScreenView).GetMethod("FitDetailContent",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{text,scroll});Canvas.ForceUpdateCanvases();typeof(CustomScreenView).GetMethod("FitDetailContent",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{text,scroll});
                Assert.AreEqual(VerticalWrapMode.Overflow,text.verticalOverflow);Assert.GreaterOrEqual(text.rectTransform.rect.height,Mathf.Ceil(text.preferredHeight)+text.fontSize*2);scroll.verticalNormalizedPosition=0;Assert.AreEqual(0,scroll.verticalNormalizedPosition,.01);Assert.Greater(text.rectTransform.rect.height,rect.rect.height);
            }finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void 敵詳細は初遭遇でも全耐性を読み技や行動説明を含めず状態を変更しない()
        {
            var enemy=new Enemy("unseen","テストテキ",80,ElementType.Fire,new Olca.Core.Domain.Vector2Int(3,0),resistances:new ElementResistances(fire:-50,water:100),statusResistances:new TimedStatusResistances(poison:25));
            enemy.SetBarrier(12);enemy.Guard.Set(true,false);enemy.ApplyStatus(new StatusEffect(StatusEffectType.Blind,2000));
            var before=enemy.GetStatus(StatusEffectType.Blind).RemainingFrames;var first=CustomDisplay.CombatantDetails(enemy);var second=CustomDisplay.CombatantDetails(enemy);
            Assert.AreEqual(first,second);StringAssert.Contains("ヒ -50",first);StringAssert.Contains("ミズ 100",first);StringAssert.Contains("ドク 25",first);StringAssert.Contains("モウモク",first);StringAssert.Contains("バリア HP 12",first);StringAssert.Contains("ガード",first);
            StringAssert.DoesNotContain("パターン",first);StringAssert.DoesNotContain("クールダウン",first);Assert.AreEqual(before,enemy.GetStatus(StatusEffectType.Blind).RemainingFrames);Assert.AreEqual(80,enemy.CurrentHp);
        }
        [Test]
        public void 自分詳細は変身中の実耐性と集中防御を表示し未確定毒の予約を確定しない()
        {
            var p=new PlayerCharacter(100);p.SetElementResistances(new ElementResistances(fire:25));p.BeginTransformationDefense(new ElementResistances(water:-75),ElementType.Fire);p.SetConcentrateBuff(2);p.SetBarrier(9);
            p.ApplyPoison("fixture",new StatusEffect(StatusEffectType.Poison,2000,3,poisonKind:"fixture",poisonIntervalFrames:30),30);
            Assert.IsEmpty(p.InspectStatuses());var text=CustomDisplay.CombatantDetails(p);Assert.IsEmpty(p.InspectStatuses(),"表示は保存Captureや毒の確定処理を呼ばない");
            StringAssert.Contains("ミズ -75",text);StringAssert.Contains("シュウチュウ",text);StringAssert.Contains("2 バイ",text);StringAssert.Contains("バリア HP 9",text);Assert.AreEqual(100,p.CurrentHp);Assert.AreEqual(2,p.NextCardMultiplier);
        }
        [Test]
        public void 状態詳細スナップショットは独立し複数毒と他状態を保持して読取専用で返る()
        {
            var p=new PlayerCharacter(100);var e=new Enemy("e","テキ",100,ElementType.None,new Olca.Core.Domain.Vector2Int(4,0));
            var b=new BattleSystem(p,new List<Enemy>{e},new Deck(new List<Card>()));
            foreach(var kind in new[]{"b","a"}){p.ApplyPoison(kind,new StatusEffect(StatusEffectType.Poison,2000,1,poisonKind:kind,poisonIntervalFrames:60),60);e.ApplyStatus(new StatusEffect(StatusEffectType.Poison,2000,1,poisonKind:kind,poisonIntervalFrames:60));}
            p.ApplyParalysis(120);e.ApplyStatus(new StatusEffect(StatusEffectType.Confusion,2000));b.TickFrame(16);
            var own=p.InspectStatuses();var other=e.InspectStatuses();Assert.AreEqual(3,own.Count);Assert.AreEqual(3,other.Count);Assert.AreEqual("a",own[0].Kind);Assert.AreEqual("b",own[1].Kind);
            int frames=own[0].RemainingFrames;long frame=b.LogicalFrame;Assert.Throws<System.NotSupportedException>(()=>((IList<StatusEffectSnapshot>)own).Clear());
            p.InspectStatuses();e.InspectStatuses();Assert.AreEqual(frame,b.LogicalFrame);Assert.AreEqual(frames,p.InspectStatuses()[0].RemainingFrames);
            b.TickFrame(16);Assert.AreEqual(frames,own[0].RemainingFrames);Assert.Less(p.InspectStatuses()[0].RemainingFrames,frames);b.Transformations.Dispose();
        }
        [Test]
        public void 非表示切替と同一フレームの論理確定は復帰後もカスタムを閉じない()
        {
            var root=new GameObject("VisibilityInputBoundary",typeof(RectTransform),typeof(Canvas));var view=root.AddComponent<CustomScreenView>();var flags=BindingFlags.NonPublic|BindingFlags.Instance;
            var b=new BattleSystem(new PlayerCharacter(100),new List<Enemy>{new Enemy("test","テスト",50,ElementType.None,new Olca.Core.Domain.Vector2Int(3,0))},new Deck(new List<Card>()));
            try {
                Olca.Unity.GameplayPause.SetPaused(false);Olca.Unity.GameplayPause.UpdateInputBarrier(false);Olca.Unity.GameplayPause.AdvanceLogicalFrame();Olca.Unity.GameplayPause.AdvanceLogicalFrame();
                typeof(CustomScreenView).GetField("customScreen",flags).SetValue(view,b.CustomScreen);b.CustomScreen.Open(new Card[0],new MockRandomProvider());
                System.Action queued=null;view.ConfigureLogicalConfirmation((_,action)=>queued=action,()=>0L);
                typeof(CustomScreenView).GetMethod("OnConfirmClicked",flags).Invoke(view,null);Assert.IsNotNull(queued);

                view.ToggleCustomPresentation();Assert.IsTrue(view.IsCustomPresentationHidden);view.ToggleCustomPresentation();Assert.IsFalse(view.IsCustomPresentationHidden);
                queued();Assert.IsFalse(b.CustomScreen.IsConfirming,"切替前のポインター確定も持ち越さない");
                view.HandleLogicalConfirmation(new Olca.Core.Logic.Integration.LogicalInput{MenuConfirmButtonDown=true});
                Assert.IsTrue(b.CustomScreen.IsOpen,"表示復帰と同じ描画フレームの古い確定を通さない");Assert.IsFalse(b.CustomScreen.IsConfirming,"閉じる準備も開始しない");Assert.AreEqual(0,b.LogicalFrame);
            }finally{typeof(CustomScreenView).GetMethod("OnDestroy",flags).Invoke(view,null);Object.DestroyImmediate(root);b.Transformations.Dispose();}
        }

        [TestCase(false)] [TestCase(true)]
        public void 非表示中の敵巡回は同じマスでも自分を含まず停止を保持し解除で復元する(bool paused)
        {
            var root=new GameObject("CombatInspection",typeof(RectTransform),typeof(Canvas));var flags=BindingFlags.NonPublic|BindingFlags.Instance;
            var p=new PlayerCharacter(100);var e1=new Enemy("first","テキイチ",50,ElementType.Fire,new Olca.Core.Domain.Vector2Int(3,0));var e2=new Enemy("second","テキニ",70,ElementType.Water,new Olca.Core.Domain.Vector2Int(3,0));
            var b=new BattleSystem(p,new List<Enemy>{e1,e2},new Deck(new List<Card>()));CustomScreenView view=null;
            try {
                Olca.Unity.GameplayPause.SetPaused(false);Olca.Unity.GameplayPause.UpdateInputBarrier(false);Olca.Unity.GameplayPause.AdvanceLogicalFrame();Olca.Unity.GameplayPause.AdvanceLogicalFrame();
                view=root.AddComponent<CustomScreenView>();var obj=new GameObject("Confirm",typeof(RectTransform),typeof(Image),typeof(Button));obj.transform.SetParent(root.transform,false);var label=new GameObject("Label",typeof(RectTransform),typeof(Text));label.transform.SetParent(obj.transform,false);label.GetComponent<Text>().font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");
                typeof(CustomScreenView).GetField("confirmButton",flags).SetValue(view,obj.GetComponent<Button>());typeof(CustomScreenView).GetField("customScreen",flags).SetValue(view,b.CustomScreen);
                b.CustomScreen.Open(new Card[0],new MockRandomProvider());view.BindCombatants(b);long frame=b.LogicalFrame;
                if(!paused){view.ToggleCustomPresentation();view.OpenCombatantDetails(1);var firstNext=root.GetComponentsInChildren<Button>().Single(x=>x.name=="NextInspection");Assert.IsTrue(firstNext.targetGraphic.enabled);Assert.IsTrue(firstNext.targetGraphic.raycastTarget);Assert.IsTrue(root.GetComponentsInChildren<Button>().Single(x=>x.name=="CloseCustomPadDetails").targetGraphic.enabled);view.ToggleCustomPresentation();}

                view.OpenCombatantDetails(0);var details=root.GetComponentsInChildren<Text>().Single(t=>t.name=="CustomPadDetailsText");StringAssert.Contains("ジブン",details.text);
                var detailsRoot=(RectTransform)root.transform.Find("CustomPadDetails");var detailHeading=detailsRoot.Find("CustomDetailsHeading").GetComponent<Text>();Assert.AreEqual("ジョウタイ ショウサイ",detailHeading.text);Assert.IsFalse(detailHeading.raycastTarget);var contentBefore=details.text;float authoredHeight=detailsRoot.rect.height;
                view.ApplyNarrowLayout(1);detailsRoot.GetComponent<CustomCardDetailsDialog>().ConfigureLayout(1,false);Assert.AreEqual(40,details.fontSize);Assert.AreEqual(authoredHeight+560,detailsRoot.rect.height,1);Assert.AreEqual(96,((RectTransform)detailsRoot.Find("CloseCustomPadDetails")).rect.height,.1f);Assert.AreEqual(contentBefore,details.text);
                view.ApplyNarrowLayout(0);detailsRoot.GetComponent<CustomCardDetailsDialog>().ConfigureLayout(0,false);Assert.AreEqual(30,details.fontSize);Assert.AreEqual(authoredHeight,detailsRoot.rect.height,1);Assert.AreEqual(contentBefore,details.text);
                typeof(CustomScreenView).GetMethod("ApplyCustomPad",flags).Invoke(view,new object[]{Olca.Unity.CustomPadCommand.Right});StringAssert.Contains("ジブン",details.text,"自分を敵巡回へ混ぜない");
                view.OpenCombatantDetails(1);StringAssert.Contains("ジブン",details.text,"敵詳細は非表示モードだけ");
                typeof(CustomScreenView).GetMethod("ClosePadDetails",flags).Invoke(view,null);view.ToggleCustomPresentation();Assert.IsTrue(view.IsCustomPresentationHidden);Assert.IsFalse(obj.GetComponent<Image>().enabled);Assert.IsFalse(obj.GetComponent<Image>().raycastTarget);
                view.OpenCombatantDetails(1);StringAssert.Contains("テキイチ",details.text);
                if(paused){Olca.Unity.GameplayPause.SetPaused(true);view.OpenCombatantDetails(0);view.ToggleCustomPresentation();StringAssert.Contains("テキイチ",details.text);Assert.IsTrue(view.IsCustomPresentationHidden);Olca.Unity.GameplayPause.SetPaused(false);Olca.Unity.GameplayPause.UpdateInputBarrier(false);Olca.Unity.GameplayPause.AdvanceLogicalFrame();Olca.Unity.GameplayPause.AdvanceLogicalFrame();}
                typeof(CustomScreenView).GetMethod("ApplyCustomPad",flags).Invoke(view,new object[]{Olca.Unity.CustomPadCommand.Right});StringAssert.Contains("テキニ",details.text);
                root.GetComponentsInChildren<Button>().Single(x=>x.name=="NextInspection").onClick.Invoke();StringAssert.Contains("テキイチ",details.text);
                typeof(CustomScreenView).GetMethod("ApplyCustomPad",flags).Invoke(view,new object[]{Olca.Unity.CustomPadCommand.PageDown});StringAssert.Contains("ジブン",details.text);Assert.IsFalse(root.transform.Find("CustomPadDetails/NextInspection").gameObject.activeSelf);
                Assert.AreEqual(frame,b.LogicalFrame);Assert.IsTrue(b.CustomScreen.IsOpen);Assert.IsEmpty(b.CustomScreen.SelectedCards);
                view.BindCombatants(null);Assert.IsFalse(root.transform.Find("CustomPadDetails").gameObject.activeSelf);Assert.IsFalse(view.IsCustomPresentationHidden);Assert.IsTrue(obj.GetComponent<Image>().enabled);Assert.IsTrue(obj.GetComponent<Image>().raycastTarget);
            } finally {if(view!=null)typeof(CustomScreenView).GetMethod("OnDestroy",flags).Invoke(view,null);Object.DestroyImmediate(root);b.Transformations.Dispose();Olca.Unity.GameplayPause.SetPaused(false);Olca.Unity.GameplayPause.UpdateInputBarrier(false);Olca.Unity.GameplayPause.AdvanceLogicalFrame();Olca.Unity.GameplayPause.AdvanceLogicalFrame();}
        }

        [Test]
        public void 出撃前情報は全階層の実定義を読むだけで敵や地形を変えず独立した一覧を返す()
        {
            var cells=Enumerable.Range(0,8).Select(i=>new MapCell(i)).ToList();
            var fire=new Enemy("fire","テスト",100,ElementType.Fire,new Olca.Core.Domain.Vector2Int(3,0));
            cells[3]=new MapCell(3,fire);cells[4]=new MapCell(4,new Enemy("summon","テスト",10,ElementType.Earth,new Olca.Core.Domain.Vector2Int(4,0),true));
            var terrain=new[]{new ExplorationTerrainCell(0,PanelType.Grass),new ExplorationTerrainCell(1,PanelType.Grass),new ExplorationTerrainCell(2,PanelType.Grass),new ExplorationTerrainCell(5,PanelType.Ice)};
            var a=new DungeonConfig("a","テスト",8,cells,explorationTerrain:terrain);
            var bCells=Enumerable.Range(0,4).Select(i=>new MapCell(i)).ToList();bCells[3]=new MapCell(3,new Enemy("water","テスト",100,ElementType.Water,new Olca.Core.Domain.Vector2Int(3,0)));
            var b=new DungeonConfig("b","テスト",4,bCells,explorationTerrain:new[]{new ExplorationTerrainCell(0,PanelType.Magma),new ExplorationTerrainCell(1,PanelType.Magma),new ExplorationTerrainCell(2,PanelType.Ice),new ExplorationTerrainCell(3,PanelType.Ice)});
            var info=new DungeonDeparturePreview(new[]{a,b});
            CollectionAssert.AreEqual(new[]{ElementType.Fire,ElementType.Water},info.EnemyElements);
            CollectionAssert.AreEqual(new[]{PanelType.Normal,PanelType.Ice,PanelType.Grass,PanelType.Magma},info.TerrainTypes);
            Assert.AreEqual(100,fire.CurrentHp);CollectionAssert.AreEqual(terrain,a.ExplorationTerrain);
            a.MapCells[3]=new MapCell(3);CollectionAssert.AreEqual(new[]{ElementType.Fire,ElementType.Water},info.EnemyElements);
            Assert.Throws<System.NotSupportedException>(()=>((IList<ElementType>)info.EnemyElements).Add(ElementType.Wind));
            var text=ClearReturnView.FormatDungeonInformation(info);StringAssert.Contains("ヒ / ミズ",text);StringAssert.Contains("ノーマル / コオリ / クサムラ / マグマ",text);Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(text,"[一-鿿]"));
        }
        [Test]
        public void 敵や地形の情報がない場合に属性や推奨レベルを捏造しない()
        {
            var info=new DungeonDeparturePreview(new[]{new DungeonConfig("empty","テスト",0,new List<MapCell>())});
            Assert.IsEmpty(info.EnemyElements);Assert.IsEmpty(info.TerrainTypes);
            Assert.AreEqual("テキゾクセイ: ジョウホウなし　チケイ: ジョウホウなし",CustomDisplay.Katakana(ClearReturnView.FormatDungeonInformation(info)));
            Assert.Throws<System.ArgumentNullException>(()=>new DungeonDeparturePreview(null));
            Assert.Throws<System.ArgumentException>(()=>new DungeonDeparturePreview(new DungeonConfig[0]));
            Assert.Throws<System.ArgumentException>(()=>new DungeonDeparturePreview(new DungeonConfig[]{null}));
        }
        [Test]
        public void 未解放名と詳細はページを変えても露出せず解放条件とクリア履歴を保持する()
        {
            var root=new GameObject("DungeonSelectionPreview",typeof(RectTransform));ClearReturnView view=null;
            try {
                view=root.AddComponent<ClearReturnView>();view.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),null,null,null,null);
                var names=Enumerable.Range(0,7).Select(i=>"secret-name-"+i).ToArray();var unlocked=new[]{true,false,false,false,false,false,false};var cleared=new[]{true,false,false,false,false,false,false};
                var conditions=Enumerable.Repeat("ヒトツマエノダンジョンヲクリア",7).ToArray();var descriptions=Enumerable.Range(0,7).Select(i=>"secret-info-"+i).ToArray();
                view.RenderDungeonSelection(names,unlocked,0,_=>{},()=>{},()=>{},false,null,()=>{},cleared:cleared,unlockConditions:conditions,descriptions:descriptions);
                var first=root.GetComponentsInChildren<Button>().Single(b=>b.name=="DungeonChoice_0");Canvas.ForceUpdateCanvases();StringAssert.Contains("クリア済み",first.GetComponentInChildren<Text>().text);
                var locked=root.GetComponentsInChildren<Button>().Single(b=>b.name=="DungeonChoice_1");Assert.IsFalse(locked.interactable);StringAssert.Contains("？？？",locked.GetComponentInChildren<Text>().text);StringAssert.DoesNotContain(names[1],locked.GetComponentInChildren<Text>().text);
                root.GetComponentsInChildren<Button>().Single(b=>b.name=="NextDungeonPage").onClick.Invoke();
                var all=string.Join("\n",root.GetComponentsInChildren<Text>().Select(t=>t.text));StringAssert.DoesNotContain(names[5],all);StringAssert.DoesNotContain(names[6],all);StringAssert.Contains(conditions[6],all);
                view.RenderDungeonSelection(names,unlocked,6,_=>{},()=>{},()=>{},false,null,()=>{},cleared:cleared,unlockConditions:conditions,descriptions:descriptions);
                all=string.Join("\n",root.GetComponentsInChildren<Text>().Select(t=>t.text));StringAssert.DoesNotContain(descriptions[6],all);
            }finally{if(view!=null)typeof(ClearReturnView).GetMethod("OnDestroy",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Object.DestroyImmediate(root);}
        }

        [TestCase(false)] [TestCase(true)]
        public void 手札初期化はAwake前後とも対象の初期色とscaleを一度だけ捕捉し再表示で寿命を作り直さない(bool activeBeforeInitialize)
        {
            var root=new GameObject("InactiveCustom",typeof(RectTransform));root.SetActive(false);
            try {
                var parent=root.AddComponent<CustomScreenView>();
                var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/HandCardViewPrefab.prefab");
                var obj=Object.Instantiate(prefab,root.transform);var hand=obj.GetComponent<HandCardView>();
                var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                var image=(Image)typeof(HandCardView).GetField("cardImage",flags).GetValue(hand);
                var originalColor=new Color(.23f,.45f,.67f,.9f);var originalScale=new Vector3(.8f,.9f,1);
                image.color=originalColor;image.rectTransform.localScale=originalScale;
                if(activeBeforeInitialize)root.SetActive(true);
                var card=Create("sword",CardSeries.Sword);
                hand.Initialize(card,parent);
                var field=typeof(HandCardView).GetField("destroyCts",BindingFlags.Instance|BindingFlags.NonPublic);
                var lifetime=field.GetValue(hand);Assert.IsNotNull(lifetime);
                var effect=image.GetComponent<Olca.Presentation.Effects.CardEffectView>();Assert.IsNotNull(effect);
                Assert.AreEqual(1,image.GetComponents<Olca.Presentation.Effects.CardEffectView>().Length);
                Assert.AreSame(image,typeof(Olca.Presentation.Effects.CardEffectView).GetField("targetImage",flags).GetValue(effect));
                Assert.AreEqual(originalColor,typeof(Olca.Presentation.Effects.CardEffectView).GetField("originalColor",flags).GetValue(effect));
                Assert.AreEqual(originalScale,typeof(Olca.Presentation.Effects.CardEffectView).GetField("originalScale",flags).GetValue(effect));
                Assert.DoesNotThrow(()=>hand.UpdateSelection(false));
                Assert.DoesNotThrow(()=>hand.UpdateHighlight(CardHighlightType.None));
                root.SetActive(true);Assert.AreSame(lifetime,field.GetValue(hand));
                root.SetActive(false);image.color=Color.magenta;image.rectTransform.localScale=Vector3.one*1.7f;
                hand.Initialize(card,parent);root.SetActive(true);
                Assert.AreSame(effect,image.GetComponent<Olca.Presentation.Effects.CardEffectView>());
                Assert.AreEqual(1,image.GetComponents<Olca.Presentation.Effects.CardEffectView>().Length);
                Assert.AreEqual(originalColor,typeof(Olca.Presentation.Effects.CardEffectView).GetField("originalColor",flags).GetValue(effect));
                Assert.AreEqual(originalScale,typeof(Olca.Presentation.Effects.CardEffectView).GetField("originalScale",flags).GetValue(effect));
                Assert.AreSame(lifetime,field.GetValue(hand));Assert.AreSame(card,hand.Card);
            } finally {Object.DestroyImmediate(root);}
        }

        [TestCase("close")] [TestCase("disable")] [TestCase("destroy")] [TestCase("reinitialize")]
        public async System.Threading.Tasks.Task 手札射出中に閉じる無効化破棄しても後続カードを生成しない(string ending)
        {
            Olca.Unity.GameplayPause.SetPaused(false);
            var root=new GameObject("CustomLifetime",typeof(RectTransform));
            try {
                var view=root.AddComponent<CustomScreenView>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                var confirm=new GameObject("Confirm",typeof(RectTransform),typeof(Image),typeof(Button));confirm.transform.SetParent(root.transform,false);
                var container=new GameObject("Hand",typeof(RectTransform));container.transform.SetParent(root.transform,false);
                typeof(CustomScreenView).GetField("confirmButton",flags).SetValue(view,confirm.GetComponent<Button>());
                typeof(CustomScreenView).GetField("handCardContainer",flags).SetValue(view,container.transform);
                typeof(CustomScreenView).GetField("handCardPrefab",flags).SetValue(view,UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/HandCardViewPrefab.prefab"));
                typeof(CustomScreenView).GetField("cardShootInterval",flags).SetValue(view,.15f);
                var markers=new Transform[3];for(int i=0;i<markers.Length;i++){var marker=new GameObject("Marker"+i,typeof(RectTransform));marker.transform.SetParent(container.transform,false);((RectTransform)marker.transform).anchoredPosition=new Vector2(-275+i*160,75);markers[i]=marker.transform;}
                typeof(CustomScreenView).GetField("cardPositionMarkers",flags).SetValue(view,markers);
                var model=new CustomScreenSystem(new Deck(new List<Card>{Create("a",CardSeries.Sword),Create("b",CardSeries.Sword),Create("c",CardSeries.Sword)}));
                view.Initialize(model);model.Open(new Card[0],new MockRandomProvider(0));
                var cards=(List<HandCardView>)typeof(CustomScreenView).GetField("handCardViews",flags).GetValue(view);
                Assert.AreEqual(1,cards.Count,"最初のカードの射出中に終了させる");
                if(ending=="close")model.Close();
                else if(ending=="disable"){
                    // EditModeでは通常のMonoBehaviour通知をUnityが実行しないため明示する。
                    typeof(CustomScreenView).GetMethod("OnDisable",flags).Invoke(view,null);root.SetActive(false);
                }
                else if(ending=="reinitialize")view.Initialize(new CustomScreenSystem(new Deck(new List<Card>())));
                else {typeof(CustomScreenView).GetMethod("OnDestroy",flags).Invoke(view,null);Object.DestroyImmediate(root);root=null;}
                await System.Threading.Tasks.Task.Delay(600);
                Assert.AreEqual(1,cards.Count,"旧タスクが画面終了後もカードを追加してはならない");
                if(root!=null)Assert.IsFalse((bool)typeof(CustomScreenView).GetField("handAnimating",flags).GetValue(view));
            } finally {if(root!=null){typeof(CustomScreenView).GetMethod("OnDestroy",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(root.GetComponent<CustomScreenView>(),null);Object.DestroyImmediate(root);}Olca.Unity.BattleVisualClock.Refresh();}
        }

        [Test]
        public void 左上の本絵はマウスと共通カーソル移動で切替わり未登録時はミニを流用しない()
        {
            Olca.Unity.GameplayPause.SetPaused(false);Olca.Unity.GameplayPause.UpdateInputBarrier(false);Olca.Unity.GameplayPause.AdvanceLogicalFrame();Olca.Unity.GameplayPause.AdvanceLogicalFrame();
            var root=new GameObject("IllustrationBinding",typeof(RectTransform));var texture=new Texture2D(2,1);
            var a=Sprite.Create(texture,new Rect(0,0,1,1),Vector2.one*.5f);var b=Sprite.Create(texture,new Rect(1,0,1,1),Vector2.one*.5f);
            try {
                var view=root.AddComponent<CustomScreenView>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                var model=new CustomScreenSystem(new Deck(new List<Card>{Create("sword",CardSeries.Sword),Create("unregistered-art",CardSeries.Sword)}));model.Open(new Card[0],new MockRandomProvider(0));
                var hand=model.CurrentHand.ToList();typeof(CustomScreenView).GetField("customScreen",flags).SetValue(view,model);typeof(CustomScreenView).GetField("inputHand",flags).SetValue(view,hand);
                var imageObject=new GameObject("FocusedCardIllustration",typeof(RectTransform),typeof(Image));imageObject.transform.SetParent(root.transform,false);var image=imageObject.GetComponent<Image>();image.rectTransform.sizeDelta=new Vector2(280,280);
                typeof(CustomScreenView).GetField("selectedCardImage",flags).SetValue(view,image);
                var cursor=new CustomScreenCursor();typeof(CustomScreenView).GetField("cursor",flags).SetValue(view,cursor);
                cursor.OnCursorMoved+=index=>typeof(CustomScreenView).GetMethod("OnCursorMoved",flags).Invoke(view,new object[]{index});cursor.Initialize(2);
                view.ConfigureCardVisuals(new[]{new CardVisualEntry{CardId=hand[0].Id,Illustration=a},new CardVisualEntry{CardId=hand[1].Id,Illustration=b}});
                Assert.AreSame(a,image.sprite);Assert.AreEqual(Color.white,image.color);Assert.IsTrue(image.isActiveAndEnabled);Assert.IsTrue(image.preserveAspect);
                cursor.MoveRight();Assert.AreSame(b,image.sprite);
                var handViews=(List<HandCardView>)typeof(CustomScreenView).GetField("handCardViews",flags).GetValue(view);
                for(int i=0;i<2;i++){var obj=new GameObject("Hand"+i);obj.transform.SetParent(root.transform,false);var h=obj.AddComponent<HandCardView>();typeof(HandCardView).GetField("parentView",flags).SetValue(h,view);typeof(HandCardView).GetField("<Card>k__BackingField",flags).SetValue(h,hand[i]);handViews.Add(h);}
                handViews[0].OnPointerEnter(null);Assert.AreSame(a,image.sprite);Assert.AreEqual(0,cursor.CurrentIndex);
                handViews[0].OnPointerExit(null);Assert.AreSame(a,image.sprite);Assert.AreEqual(0,cursor.CurrentIndex,"退出や領域クリックで確定へ移さない");
                cursor.MoveToConfirmButton();Assert.IsNull(image.sprite);cursor.MoveToCard(1);Assert.AreSame(b,image.sprite);
                view.ConfigureCardVisuals(null);Assert.IsNull(image.sprite);Assert.AreEqual(new Vector2(280,280),image.rectTransform.sizeDelta);
            }finally{Object.DestroyImmediate(root);Object.DestroyImmediate(a);Object.DestroyImmediate(b);Object.DestroyImmediate(texture);}
        }
        [Test]
        public void 操作した機器だけでガイドが切替わり離し入力や微小スティック揺れでは奪い返さない()
        {
            var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();var pad=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();var mouse=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
            Olca.Unity.InputGuideActivity.EnsureInitialized();
            try {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.A));UnityEngine.InputSystem.InputSystem.Update();Assert.AreEqual(Olca.Unity.InputGuideDevice.KeyboardMouse,Olca.Unity.InputGuideActivity.Current);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.West));UnityEngine.InputSystem.InputSystem.Update();Assert.AreEqual(Olca.Unity.InputGuideDevice.Gamepad,Olca.Unity.InputGuideActivity.Current);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());UnityEngine.InputSystem.InputSystem.Update();Assert.AreEqual(Olca.Unity.InputGuideDevice.Gamepad,Olca.Unity.InputGuideActivity.Current);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState{delta=Vector2.right,position=new Vector2(10,20)});UnityEngine.InputSystem.InputSystem.Update();Assert.AreEqual(Olca.Unity.InputGuideDevice.KeyboardMouse,Olca.Unity.InputGuideActivity.Current);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,new UnityEngine.InputSystem.LowLevel.GamepadState{leftStick=new Vector2(.01f,0)});UnityEngine.InputSystem.InputSystem.Update();Assert.AreEqual(Olca.Unity.InputGuideDevice.KeyboardMouse,Olca.Unity.InputGuideActivity.Current);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,new UnityEngine.InputSystem.LowLevel.GamepadState{leftStick=new Vector2(.6f,0)});UnityEngine.InputSystem.InputSystem.Update();Assert.AreEqual(Olca.Unity.InputGuideDevice.Gamepad,Olca.Unity.InputGuideActivity.Current);
            } finally {UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);typeof(Olca.Unity.InputGuideActivity).GetMethod("Reset",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);}
        }
        [TestCase(false)] [TestCase(true)]
        public void ガイドは最後の機器だけを表示し既存の再割当とカナ表記を維持する(bool battle)
        {
            var profile=Olca.Unity.UnityInputProvider.CreateDefaultKeyboardProfile();var phase=battle?Olca.Core.Logic.Integration.GamePhase.Battle:Olca.Core.Logic.Integration.GamePhase.Dungeon;
            var keyboard=GameFieldView.FormatGameplayInstructionsForDevice(profile,phase,Olca.Unity.InputGuideDevice.KeyboardMouse);
            var pad=GameFieldView.FormatGameplayInstructionsForDevice(profile,phase,Olca.Unity.InputGuideDevice.Gamepad);
            StringAssert.Contains("Escape",keyboard);StringAssert.DoesNotContain("West",keyboard);StringAssert.DoesNotContain("South",keyboard);StringAssert.DoesNotContain("Escape",pad);
            StringAssert.Contains(battle?"X / □":"A / ×",pad);StringAssert.DoesNotContain(battle?"West":"South",pad);
            var edit=profile.BeginEdit();Assert.IsTrue(edit.TryAssign(("keyboard",battle?"battle":"exploration",battle?"AttackPrimary":"JumpPrimary"),"J",out _));
            StringAssert.Contains("J",GameFieldView.FormatGameplayInstructionsForDevice(edit.Preview(),phase,Olca.Unity.InputGuideDevice.KeyboardMouse));
            var rendered=CustomDisplay.Katakana(pad);Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(rendered,"[一-鿿]"));
        }

        [Test]
        public async System.Threading.Tasks.Task カスタム停止中もHUD退場遷移を完了してカスタム画面の登場を妨げない()
        {
            using var clock=new Olca.Tests.Mocks.PresentationClockScope();
            var root=new GameObject("HudTransition");var owner=new object();
            using(var cancel=new System.Threading.CancellationTokenSource()){
                try {
                    Olca.Unity.GameplayPause.SetPaused(false);
                    var group=root.AddComponent<CanvasGroup>();var field=root.AddComponent<GameFieldView>();
                    typeof(GameFieldView).GetField("dungeonHudCanvasGroup",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(field,group);
                    Olca.Unity.BattleVisualClock.SetPaused(owner,true);
                    var task=field.HideHUDAsync(.001f,cancel.Token).AsTask();
                    Assert.AreSame(task,await System.Threading.Tasks.Task.WhenAny(task,System.Threading.Tasks.Task.Delay(3000)));
                    await task;Assert.AreEqual(0f,group.alpha);Assert.IsTrue(Olca.Unity.BattleVisualClock.IsPaused);
                } finally {cancel.Cancel();Olca.Unity.BattleVisualClock.SetPaused(owner,false);Object.DestroyImmediate(root);}
            }
        }

        [Test]
        public void 描画前のカナ変換は文字データだけでなく同一フレームの文字メッシュにも反映する()
        {
            var root=new GameObject("KanaCanvas",typeof(RectTransform),typeof(Canvas));
            try {
                root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
                var child=new GameObject("KanaText",typeof(RectTransform),typeof(Text));child.transform.SetParent(root.transform,false);
                var label=child.GetComponent<Text>();label.font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");label.fontSize=28;
                label.rectTransform.sizeDelta=new Vector2(400,100);label.horizontalOverflow=HorizontalWrapMode.Overflow;
                label.text="カナ";Canvas.ForceUpdateCanvases();UiLook.Label(label);
                var kana=label.GetComponent<UiKanaLabel>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                typeof(UiKanaLabel).GetMethod("OnDisable",flags).Invoke(kana,null);
                typeof(UiKanaLabel).GetMethod("OnEnable",flags).Invoke(kana,null);
                label.text="通貨";Canvas.ForceUpdateCanvases();
                Assert.AreEqual("ツウカ",label.text);Assert.AreEqual(3,label.cachedTextGenerator.characterCountVisible);
            } finally {foreach(var kana in root.GetComponentsInChildren<UiKanaLabel>(true))typeof(UiKanaLabel).GetMethod("OnDisable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(kana,null);Object.DestroyImmediate(root);}
        }

        [Test]
        public void 変身の登録名称とアイコンは一覧とHUDへ連携し未登録素材を作らない()
        {
            var root=new GameObject("TransformationMetadata",typeof(RectTransform));
            var texture=new Texture2D(1,1);var sprite=Sprite.Create(texture,new Rect(0,0,1,1),Vector2.one*.5f);
            var player=new PlayerCharacter(100,new Olca.Core.Domain.Vector2Int(0,0));
            var battle=new BattleSystem(player,new List<Enemy>{new Enemy("fixtureEnemy","fixtureEnemy",50,ElementType.None,new Olca.Core.Domain.Vector2Int(4,0))},new Deck(new List<Card>{Create("sword",CardSeries.Sword)}));
            try {
                var container=new GameObject("Custom",typeof(RectTransform));container.transform.SetParent(root.transform,false);
                var view=container.AddComponent<CustomScreenView>();
                var confirm=new GameObject("Confirm",typeof(RectTransform),typeof(Image),typeof(Button));confirm.transform.SetParent(container.transform,false);
                var text=new GameObject("Label",typeof(RectTransform),typeof(Text));text.transform.SetParent(confirm.transform,false);
                var flags=BindingFlags.NonPublic|BindingFlags.Instance;
                typeof(CustomScreenView).GetField("confirmButton",flags).SetValue(view,confirm.GetComponent<Button>());
                typeof(CustomScreenView).GetField("customScreen",flags).SetValue(view,battle.CustomScreen);
                var entry=new TransformationVisualEntry{Id="fixture",DisplayNameKana="テストヘンシン",Icon=sprite};
                view.ConfigureTransformationVisuals(new[]{entry});entry.DisplayNameKana="カキカエ";
                Assert.AreEqual("テストヘンシン",view.GetTransformationName("fixture"));Assert.IsNull(view.GetTransformationIcon("unregistered"));
                Assert.Throws<System.ArgumentException>(()=>view.ConfigureTransformationVisuals(new[]{new TransformationVisualEntry{Id="fixture",DisplayNameKana="漢字"}}));
                battle.Transformations.Configure(new[]{new TransformationDefenseDefinition("fixture",ElementResistances.Neutral,ElementType.Fire)});
                battle.SetFirstStrike();battle.CustomScreen.Open(new Card[0],new MockRandomProvider(0));view.BindTransformations(battle.Transformations);
                var choice=container.transform.Find("TransformationChoice0");Assert.IsNotNull(choice);
                StringAssert.Contains("テストヘンシン",choice.GetComponentInChildren<Text>().text);Assert.AreSame(sprite,choice.Find("TransformationIcon").GetComponent<Image>().sprite);
                Assert.IsFalse(choice.Find("TransformationIcon").GetComponent<Image>().raycastTarget);
                Assert.IsTrue(battle.Transformations.TryPreview("fixture"));battle.CustomScreen.Confirm();
                var hud=root.AddComponent<Olca.Presentation.Battle.BattleView>();
                typeof(Olca.Presentation.Battle.BattleView).GetField("customScreenContainer",flags).SetValue(hud,container.GetComponent<RectTransform>());
                typeof(Olca.Presentation.Battle.BattleView).GetField("battleSystem",flags).SetValue(hud,battle);
                typeof(Olca.Presentation.Battle.BattleView).GetMethod("UpdateTransformationVisual",flags).Invoke(hud,null);
                var status=root.GetComponentsInChildren<Text>(true).Single(t=>t.name=="TransformationHud");StringAssert.Contains("テストヘンシン",status.text);
                Assert.AreSame(sprite,root.GetComponentsInChildren<Image>(true).Single(i=>i.name=="TransformationHudIcon").sprite);
                view.ConfigureTransformationVisuals(null);
                typeof(Olca.Presentation.Battle.BattleView).GetMethod("UpdateTransformationVisual",flags).Invoke(hud,null);
                Assert.IsFalse(root.GetComponentsInChildren<Image>(true).Single(i=>i.name=="TransformationHudIcon").gameObject.activeSelf);
            } finally {battle.Transformations.Dispose();Object.DestroyImmediate(root);Object.DestroyImmediate(sprite);Object.DestroyImmediate(texture);}
        }

        [Test]
        public void 閉じた画面の内部クリーンアップは末尾解除を拒否せず仮選択を戻せる()
        {
            var card=Create("sword",CardSeries.Sword);var model=new CustomScreenSystem(new Deck(new List<Card>{card}));
            model.Open(new Card[0],new MockRandomProvider(0));Assert.IsTrue(model.TrySelectCard(card));model.CompleteClose();
            Assert.IsFalse(model.IsOpen);Assert.IsTrue(model.TryDeselectCard(card));Assert.IsEmpty(model.SelectedCards);
            Assert.Contains(card,model.CurrentHand.ToList());
        }

        [Test]
        public void 選択済み領域は位置に依存せず末尾一枚を解除し空き部分と未選択時にも順序とフォーカスを保つ()
        {
            Olca.Unity.GameplayPause.SetPaused(false);Olca.Unity.GameplayPause.UpdateInputBarrier(false);
            Olca.Unity.GameplayPause.AdvanceLogicalFrame();Olca.Unity.GameplayPause.AdvanceLogicalFrame();
            var root=new GameObject("SelectedSlots",typeof(RectTransform));
            try {
                var model=new CustomScreenSystem(new Deck(new List<Card>{Create("sword",CardSeries.Sword),Create("sword",CardSeries.Sword),Create("heal",CardSeries.Sword)}));
                model.Open(new Card[0],new MockRandomProvider(0));var hand=model.CurrentHand.ToList();
                foreach(var card in hand)Assert.IsTrue(model.TrySelectCard(card));
                Assert.IsFalse(model.TryDeselectCard(hand[1]),"既存の取消は末尾だけを解除する契約を保つ");
                var view=root.AddComponent<CustomScreenView>();var flags=BindingFlags.NonPublic|BindingFlags.Instance;
                typeof(CustomScreenView).GetField("customScreen",flags).SetValue(view,model);
                typeof(CustomScreenView).GetField("inputHand",flags).SetValue(view,hand);
                var cursor=new CustomScreenCursor();cursor.Initialize(hand.Count);typeof(CustomScreenView).GetField("cursor",flags).SetValue(view,cursor);
                var cost=new GameObject("Cost",typeof(RectTransform),typeof(Text));cost.transform.SetParent(root.transform,false);
                typeof(CustomScreenView).GetField("costDisplay",flags).SetValue(view,cost.GetComponent<Text>());
                var indicator=new GameObject("SelectionIndicator",typeof(RectTransform));indicator.transform.SetParent(root.transform,false);
                var slots=new List<Image>();for(int i=0;i<3;i++){var slot=new GameObject("Slot"+i,typeof(RectTransform),typeof(Image));slot.transform.SetParent(indicator.transform,false);((RectTransform)slot.transform).anchoredPosition=new Vector2(50*i,0);slots.Add(slot.GetComponent<Image>());}
                typeof(CustomScreenView).GetMethod("UpdateSelectedCardDisplay",flags).Invoke(view,null);
                for(int i=0;i<3;i++)Assert.AreSame(view.GetCardIconForCard(hand[i]),slots[i].sprite);
                var area=indicator.GetComponent<Button>();Assert.IsNotNull(area);Assert.IsTrue(indicator.GetComponent<Image>().raycastTarget);
                Assert.IsTrue(slots.All(s=>!s.raycastTarget),"各アイコンは行全体の入力を遮らない");
                area.onClick.Invoke();CollectionAssert.AreEqual(new[]{hand[0],hand[1]},model.SelectedCards);
                Assert.AreSame(view.GetCardIconForCard(hand[1]),slots[1].sprite);Assert.IsNull(slots[2].sprite);Assert.AreEqual(0,cursor.CurrentIndex);
                area.onClick.Invoke();CollectionAssert.AreEqual(new[]{hand[0]},model.SelectedCards);
                area.onClick.Invoke();Assert.IsEmpty(model.SelectedCards);area.onClick.Invoke();Assert.IsEmpty(model.SelectedCards);
                Assert.AreEqual(0,cursor.CurrentIndex);Assert.IsFalse(model.IsConfirming);

            } finally {Object.DestroyImmediate(root);}
        }
        [TestCase("ひらがなはそのまま ABC 123 ! カタカナ", "ひらがなはそのまま ABC 123 ! カタカナ")]
        [TestCase("<b>選択</b>して戻る（A+1）", "<b>センタク</b>してモドる（A+1）")]
        [TestCase("持ち帰り・同じ・速い・続きから", "モちカエり・オナじ・ハヤい・ツヅきから")]
        [TestCase("前方一マス / 一つ前", "ゼンポウイチマス / ヒトつマエ")]
        [TestCase("受け取らずに進む / 支払い", "ウけトらずにススむ / シハラい")]
        [TestCase("探索中は画面のボタンで操作", "タンサクチュウはガメンのボタンでソウサ")]
        public void 漢字以外の元文字と送り仮名と助詞を一字も変えない(string source,string expected)
            =>Assert.AreEqual(expected,CustomDisplay.Katakana(source));
        [Test]
        public void 現行製品とフォールバックの全カードに本絵があり実性能と明示素材を優先する()
        {
            var root = new GameObject("AllCardArt");
            var texture = new Texture2D(2, 2); var assigned = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);
            try {
                var view = root.AddComponent<CustomScreenView>(); var factory = new Olca.Application.Battle.SimpleCardFactory();
                foreach (var card in factory.CollectionCards) { Assert.IsNotNull(view.GetCardIllustrationForCard(card), card.Id + "/" + card.Name); Assert.IsNotNull(view.GetCardIconForCard(card), card.Id + "/mini"); }
                foreach (var id in new[] { "heal", "shield" }) {
                    var fallback = Olca.Core.Logic.Dungeon.CardRewardSystem.CreateFallbackCard(id, CardRarity.Normal);
                    Assert.AreSame(view.GetCardIllustration("sword"), view.GetCardIllustrationForCard(fallback));
                    Assert.AreSame(view.GetCardIcon("sword"), view.GetCardIconForCard(fallback));
                    Assert.AreSame(view.GetCardIllustration(id), view.GetCardIllustrationForCard(factory.CreateById(id)));
                }
                view.ConfigureCardVisuals(new[] { new CardVisualEntry { CardId = "heal", Illustration = assigned } });
                Assert.AreSame(assigned, view.GetCardIllustrationForCard(Olca.Core.Logic.Dungeon.CardRewardSystem.CreateFallbackCard("heal", CardRarity.Normal)));
            } finally { Object.DestroyImmediate(root); Object.DestroyImmediate(assigned); Object.DestroyImmediate(texture); }
        }

        [TestCase("sword")][TestCase("fire_sword")][TestCase("bomb")][TestCase("heal")][TestCase("shield")][TestCase("tuning")][TestCase("fire")][TestCase("ice")][TestCase(TrialInitialCardDefinitions.Shot)][TestCase(TrialInitialCardDefinitions.Spear)][TestCase(TrialInitialCardDefinitions.WideSword)][TestCase(TrialInitialCardDefinitions.AirShot)]
        public void 登録仮本絵は正方形の専用画像でミニアイコンとは別素材である(string id)
        {
            var root=new GameObject("CardArt");try{var v=root.AddComponent<CustomScreenView>();var art=v.GetCardIllustration(id);Assert.IsNotNull(art);Assert.AreEqual(art.rect.width,art.rect.height);Assert.Greater(art.rect.width,256);Assert.AreNotSame(art,v.GetCardIcon(id));StringAssert.StartsWith("OlcaCardArt_",art.name);}finally{Object.DestroyImmediate(root);}
        }

        [TestCase(TrialInitialCardDefinitions.Spear)]
        [TestCase(TrialInitialCardDefinitions.WideSword)]
        [TestCase(TrialInitialCardDefinitions.AirShot)]
        public void 初期試用カードの専用本絵も明示素材優先と既存miniの独立参照を保つ(string id)
        {
            var root=new GameObject("TrialCardArt");
            var texture=new Texture2D(2,2);var assigned=Sprite.Create(texture,new Rect(0,0,2,2),Vector2.zero);
            try {
                var view=root.AddComponent<CustomScreenView>();var card=TrialInitialCardDefinitions.Create(id);
                var mini=view.GetCardIconForCard(card);var art=view.GetCardIllustrationForCard(card);
                Assert.AreSame(Resources.Load<Texture2D>("OlcaCards/"+id),art.texture);
                Assert.AreNotSame(art.texture,mini.texture);Assert.AreEqual(FilterMode.Point,mini.texture.filterMode);
                view.ConfigureCardVisuals(new[]{new CardVisualEntry{CardId=id,Illustration=assigned}});
                Assert.AreSame(assigned,view.GetCardIllustrationForCard(card));Assert.AreSame(mini,view.GetCardIconForCard(card));
                view.ConfigureCardVisuals(null);
                Assert.AreSame(art,view.GetCardIllustrationForCard(card));Assert.AreSame(mini,view.GetCardIconForCard(card));
            } finally {Object.DestroyImmediate(root);Object.DestroyImmediate(assigned);Object.DestroyImmediate(texture);}
        }

        [Test]
        public void フォーカス枠は背景より前で手札アイコンより後ろに描きポインター入力を遮らない()
        {
            var root=new GameObject("FocusOrder",typeof(RectTransform));
            try {var background=new GameObject("BgCustom",typeof(RectTransform),typeof(Image));background.transform.SetParent(root.transform,false);
                var cards=new GameObject("Cards",typeof(RectTransform));cards.transform.SetParent(root.transform,false);
                var focus=new GameObject("Focus",typeof(RectTransform),typeof(Image));focus.transform.SetParent(root.transform,false);
                var view=root.AddComponent<CustomScreenView>();var flags=BindingFlags.NonPublic|BindingFlags.Instance;
                typeof(CustomScreenView).GetField("handCardContainer",flags).SetValue(view,cards.transform);
                typeof(CustomScreenView).GetField("cursorIndicator",flags).SetValue(view,focus);
                for(int i=0;i<3;i++)typeof(CustomScreenView).GetMethod("UpdateCursorIndicator",flags).Invoke(view,new object[]{-1});
                Assert.Less(background.transform.GetSiblingIndex(),focus.transform.GetSiblingIndex());Assert.Less(focus.transform.GetSiblingIndex(),cards.transform.GetSiblingIndex());Assert.IsFalse(focus.GetComponent<Image>().raycastTarget);
            } finally {Object.DestroyImmediate(root);}
        }
        [Test]
        public void 表示時計の注入中も全体ポーズと戦闘停止の境界を維持し元の時計へ戻せる()
        {
            var field=typeof(Olca.Unity.GameplayPause).GetField("timeProvider",BindingFlags.Static|BindingFlags.NonPublic);
            var previous=field.GetValue(null);bool paused=Olca.Unity.GameplayPause.IsPaused;var owner=new object();
            var release=typeof(Olca.Unity.GameplayPause).GetField("awaitRelease",BindingFlags.Static|BindingFlags.NonPublic);
            var resume=typeof(Olca.Unity.GameplayPause).GetField("resumeFrames",BindingFlags.Static|BindingFlags.NonPublic);
            var previousRelease=release.GetValue(null);var previousResume=resume.GetValue(null);bool previousBlocked=Olca.Unity.GameplayPause.InputBlocked;
            try{
                using(var clock=new Olca.Tests.Mocks.PresentationClockScope(20)){
                    Olca.Unity.GameplayPause.SetPaused(false);Assert.AreEqual(.02f,Olca.Unity.GameplayPause.DeltaTime);
                    Olca.Unity.BattleVisualClock.SetPaused(owner,true);Assert.AreEqual(0f,Olca.Unity.BattleVisualClock.DeltaTime);Assert.AreEqual(.02f,Olca.Unity.GameplayPause.DeltaTime);
                    Olca.Unity.GameplayPause.SetPaused(true);Assert.AreEqual(0f,Olca.Unity.GameplayPause.DeltaTime);
                    Olca.Unity.BattleVisualClock.SetPaused(owner,false);Assert.AreEqual(0f,Olca.Unity.BattleVisualClock.DeltaTime);
                }
                Assert.AreSame(previous,field.GetValue(null));
            }finally{
                Olca.Unity.BattleVisualClock.SetPaused(owner,false);Olca.Unity.GameplayPause.SetPaused(paused);
                // ポーズ解除に伴う入力待ちも戻し、後続のUI入力テストへ持ち越さない。
                release.SetValue(null,previousRelease);resume.SetValue(null,previousResume);
            }
            Assert.AreEqual(previousBlocked,Olca.Unity.GameplayPause.InputBlocked,"時計の検証は後続入力の遮断状態を変えない");
        }
        [Test]
        public void カスタム停止は戦闘Animatorの元速度を復元しUIアニメと入力を止めない()
        {
            var world=new GameObject("BattleCharacter",typeof(Animator));var ui=new GameObject("Ui",typeof(Canvas),typeof(Animator));var a=new object();var b=new object();
            try {world.GetComponent<Animator>().speed=.55f;ui.GetComponent<Animator>().speed=.8f;
                bool inputBlocked=Olca.Unity.GameplayPause.InputBlocked;
                Olca.Unity.BattleVisualClock.SetPaused(a,true);Olca.Unity.BattleVisualClock.SetPaused(b,true);
                Assert.AreEqual(0f,world.GetComponent<Animator>().speed);Assert.AreEqual(.8f,ui.GetComponent<Animator>().speed);Assert.AreEqual(0f,Olca.Unity.BattleVisualClock.DeltaTime);Assert.AreEqual(inputBlocked,Olca.Unity.GameplayPause.InputBlocked);
                Olca.Unity.BattleVisualClock.SetPaused(a,false);Assert.AreEqual(0f,world.GetComponent<Animator>().speed);
                Olca.Unity.BattleVisualClock.SetPaused(b,false);Assert.AreEqual(.55f,world.GetComponent<Animator>().speed);
            } finally {Olca.Unity.BattleVisualClock.SetPaused(a,false);Olca.Unity.BattleVisualClock.SetPaused(b,false);Object.DestroyImmediate(world);Object.DestroyImmediate(ui);}
        }
        [TestCase("選択したカードを確定します","センタクしたカードをカクテイします")]
        [TestCase("前方1マス炎属性攻撃","ゼンポウ1マスホノオゾクセイコウゲキ")]
        [TestCase("使用済み / 手札上限","シヨウズみ / テフダジョウゲン")]
        [TestCase("十字左 / 獲得: 3枚 / 通貨: 0","ジュウジヒダリ / カクトク: 3マイ / ツウカ: 0")]
        [TestCase("続きから","ツヅきから")]
        [TestCase("変身演出：通常 / 短縮","ヘンシンエンシュツ：ツウジョウ / タンシュク")]
        [TestCase("音量設定","オンリョウセッテイ")]
        [TestCase("文字表示：標準 / ゆっくり / 速い / 即時","モジヒョウジ：ヒョウジュン / ゆっくり / ハヤい / ソクジ")]
        [TestCase("演出設定 保存失敗（再試行）","エンシュツセッテイ ホゾンシッパイ（サイシコウ）")]
        public void 指定フォントを交換せず既存カスタム文言をカナで表示する(string source,string expected)
            =>Assert.AreEqual(expected,CustomDisplay.Katakana(source));

        [Test]
        public void タッチ短押しはクリックを残し長押しは一度だけ詳細を開いて解放クリックを拒否する()
        {
            WithTouchHold((hold,screen,group,opened,valid)=>{
                var tap=Touch(screen,1);hold.OnPointerDown(tap);hold.OnPointerUp(tap);
                Assert.IsTrue(tap.eligibleForClick);Assert.AreEqual(0,opened());
                var press=Touch(screen,2);hold.OnPointerDown(press);AdvanceHold(hold);AdvanceHold(hold);
                Assert.AreEqual(1,opened());Assert.IsFalse(press.eligibleForClick);hold.OnPointerUp(press);Assert.AreEqual(1,opened());
                var mouse=new UnityEngine.InputSystem.UI.ExtendedPointerEventData(null){pointerId=-1,eligibleForClick=true};
                hold.OnPointerDown(mouse);AdvanceHold(hold);hold.OnPointerUp(mouse);Assert.IsTrue(mouse.eligibleForClick);Assert.AreEqual(1,opened());
            });
        }
        [Test]
        public void 長押しの離脱ドラッグ取消無効化とOS取消は詳細もクリックも発生させない()
        {
            WithTouchHold((hold,screen,group,opened,valid)=>{
                for(int i=0;i<8;i++){
                    var press=Touch(screen,10+i);hold.OnPointerDown(press);
                    if(i==0)hold.OnPointerExit(press);
                    else if(i==1){press.position=new Vector2(100,100);hold.OnPointerMove(press);}
                    else if(i==2)hold.OnCancel(null);
                    else if(i==3){valid(false);}
                    else if(i==4)hold.enabled=false;
                    else if(i==5)hold.GetComponent<Button>().enabled=false;
                    else if(i==6)hold.GetComponent<Button>().interactable=false;
                    else {var guard=hold.GetComponent<Olca.Unity.TouchUiCancelGuard>();guard.OnPointerDown(press);Olca.Unity.TouchUiCancelGuard.CancelTouch(screen.deviceId,press.touchId);}
                    AdvanceHold(hold);hold.OnPointerUp(press);Assert.IsFalse(press.eligibleForClick,"case "+i);Assert.AreEqual(0,opened());hold.enabled=true;hold.GetComponent<Button>().enabled=true;hold.GetComponent<Button>().interactable=true;valid(true);
                }
                valid(false);var invalid=Touch(screen,20);hold.OnPointerDown(invalid);Assert.IsFalse(invalid.eligibleForClick);AdvanceHold(hold);Assert.AreEqual(0,opened());
            });
        }
        [Test]
        public void 複数指は両方の長押しとクリックを抑え全解放後の新規押下だけを受け付ける()
        {
            WithTouchHold((hold,screen,group,opened,valid)=>{
                var other=new GameObject("SecondTouchDetail",typeof(RectTransform),typeof(Image),typeof(Button));
                try{var second=other.AddComponent<CustomDetailHold>();second.Configure(other.GetComponent<Button>(),()=>true,()=>Assert.Fail("second finger opened"),group);
                    var a=Touch(screen,1);var b=Touch(screen,2);hold.OnPointerDown(a);second.OnPointerDown(b);AdvanceHold(hold);AdvanceHold(second);
                    Assert.IsFalse(a.eligibleForClick);Assert.IsFalse(b.eligibleForClick);Assert.AreEqual(0,opened());
                    hold.OnPointerUp(a);second.OnPointerUp(b);var fresh=Touch(screen,3);hold.OnPointerDown(fresh);AdvanceHold(hold);Assert.AreEqual(1,opened());hold.OnPointerUp(fresh);
                }finally{Object.DestroyImmediate(other);}
            });
        }
        private static UnityEngine.InputSystem.UI.ExtendedPointerEventData Touch(UnityEngine.InputSystem.Touchscreen screen,int id)=>
            new UnityEngine.InputSystem.UI.ExtendedPointerEventData(null){device=screen,touchId=id,pointerId=id,eligibleForClick=true};
        private static void AdvanceHold(CustomDetailHold hold)=>typeof(CustomDetailHold).GetMethod("Advance",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hold,new object[]{double.MaxValue});
        private static void WithTouchHold(System.Action<CustomDetailHold,UnityEngine.InputSystem.Touchscreen,HashSet<CustomDetailHold>,System.Func<int>,System.Action<bool>> action)
        {
            var screen=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Touchscreen>();
            var root=new GameObject("CustomTouchDetails",typeof(RectTransform),typeof(Image),typeof(Button));
            try{int count=0;bool valid=true;var group=new HashSet<CustomDetailHold>();var hold=root.AddComponent<CustomDetailHold>();
                hold.Configure(root.GetComponent<Button>(),()=>valid,()=>count++,group);action(hold,screen,group,()=>count,v=>valid=v);
            }finally{Object.DestroyImmediate(root);UnityEngine.InputSystem.InputSystem.RemoveDevice(screen);}
        }

        [Test]
        public void 共通UI素材は指定フォントとウェイトサイズ自動縮小とマテリアルを置き換えない()
        {
            var root=new GameObject("AssignedTypeface",typeof(RectTransform),typeof(Text));
            try{var text=root.GetComponent<Text>();var font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");Assert.IsNotNull(font);
                text.font=font;text.fontSize=31;text.fontStyle=FontStyle.Bold;text.resizeTextForBestFit=true;text.resizeTextMinSize=16;text.resizeTextMaxSize=35;var material=text.material;
                UiLook.Label(text);Assert.AreSame(font,text.font);Assert.AreEqual(FontStyle.Bold,text.fontStyle);Assert.AreEqual(31,text.fontSize);Assert.IsTrue(text.resizeTextForBestFit);Assert.AreEqual(16,text.resizeTextMinSize);Assert.AreEqual(35,text.resizeTextMaxSize);Assert.AreSame(material,text.material);
                text.font=null;UiLook.Label(text);Assert.AreSame(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),text.font);
            }finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void 手札コストの元フォント参照を共通UIの都合で別書体へ差し替えない()
        {
            var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/HandCardViewPrefab.prefab");
            var cost=prefab.GetComponentInChildren<Text>(true);Assert.IsNotNull(cost);Assert.AreEqual("Assets/Font/JikiTourai.ttf",UnityEditor.AssetDatabase.GetAssetPath(cost.font));
        }

        [Test]
        public void 共通ボタン素材は専用カードアイコンを上書きしない()
        {
            var root=new GameObject("DedicatedCardButton",typeof(RectTransform),typeof(Image),typeof(Button));
            var texture=new Texture2D(2,2);var icon=Sprite.Create(texture,new Rect(0,0,2,2),Vector2.one*.5f);icon.name="dedicated-card-mini";
            try {var image=root.GetComponent<Image>();image.sprite=icon;var button=root.GetComponent<Button>();button.targetGraphic=image;
                Olca.Presentation.Dungeon.UiLook.Button(button);Assert.AreSame(icon,image.sprite);Assert.AreNotEqual(Selectable.Transition.SpriteSwap,button.transition);
            } finally {Object.DestroyImmediate(root);Object.DestroyImmediate(icon);Object.DestroyImmediate(texture);}
        }
        [Test]
        public void 表示生成前の決定は先頭手札を選び再選択と後続カーソルを演出完了で変えない()
        {
            var root=new GameObject("EarlyCustomInput",typeof(RectTransform));
            try {
                var model=new CustomScreenSystem(new Deck(new List<Card>{Create("a",CardSeries.Sword),Create("b",CardSeries.Sword),Create("c",CardSeries.Sword)}));
                model.Open(new Card[0],new MockRandomProvider(0));var order=new List<Card>(model.CurrentHand);
                var view=root.AddComponent<CustomScreenView>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                typeof(CustomScreenView).GetField("customScreen",flags).SetValue(view,model);
                typeof(CustomScreenView).GetField("costDisplay",flags).SetValue(view,root.AddComponent<Text>());
                var cursor=new CustomScreenCursor();typeof(CustomScreenView).GetField("cursor",flags).SetValue(view,cursor);
                view.ConfigureLogicalConfirmation((time,action)=>action(),()=>0);
                typeof(CustomScreenView).GetMethod("InitializeInputHand",flags).Invoke(view,new object[]{order});
                typeof(CustomScreenView).GetField("handAnimating",flags).SetValue(view,true);
                var decide=new Olca.Core.Logic.Integration.LogicalInput{MenuDecideButtonDown=true};
                view.HandleLogicalConfirmation(decide);Assert.IsTrue(model.IsOpen);Assert.IsFalse(model.IsConfirming);Assert.AreSame(order[0],model.SelectedCards[0]);
                view.HandleLogicalConfirmation(decide);Assert.IsEmpty(model.SelectedCards,"同じ位置の再決定は同じカードを取り消す");
                cursor.MoveToCard(1);view.HandleLogicalConfirmation(decide);Assert.AreSame(order[1],model.SelectedCards[0]);
                typeof(CustomScreenView).GetMethod("ShowCursorAfterAnimation",flags).Invoke(view,null);Assert.AreEqual(1,cursor.CurrentIndex);
                view.HandleLogicalConfirmation(new Olca.Core.Logic.Integration.LogicalInput{MenuConfirmButtonDown=true});Assert.IsTrue(model.IsConfirming);Assert.AreSame(order[1],model.AvailableCards[0]);
            } finally { Object.DestroyImmediate(root); }
        }
        [Test]
        public void 手札演出中の通過ホバーはキー選択位置を確定へ移さず空手札は明示確定できる()
        {
            var root=new GameObject("CustomHover",typeof(RectTransform));
            try {
                var view=root.AddComponent<CustomScreenView>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                var cursor=new CustomScreenCursor();cursor.Initialize(1);typeof(CustomScreenView).GetField("cursor",flags).SetValue(view,cursor);
                var cardObject=new GameObject("MovingCard");cardObject.transform.SetParent(root.transform);var moving=cardObject.AddComponent<HandCardView>();
                ((List<HandCardView>)typeof(CustomScreenView).GetField("handCardViews",flags).GetValue(view)).Add(moving);
                typeof(CustomScreenView).GetField("handAnimating",flags).SetValue(view,true);view.OnCardPointerExited(moving);Assert.AreEqual(0,cursor.CurrentIndex);
                var empty=new CustomScreenSystem(new Deck(new List<Card>()));empty.Open(new Card[0],new MockRandomProvider(0));
                typeof(CustomScreenView).GetField("customScreen",flags).SetValue(view,empty);
                typeof(CustomScreenView).GetMethod("InitializeInputHand",flags).Invoke(view,new object[]{new List<Card>()});Assert.IsTrue(cursor.IsOnConfirmButton);
                view.ConfigureLogicalConfirmation((time,action)=>action(),()=>0);view.HandleLogicalConfirmation(new Olca.Core.Logic.Integration.LogicalInput{MenuDecideButtonDown=true});Assert.IsTrue(empty.IsConfirming);
            } finally { Object.DestroyImmediate(root); }
        }

        [TestCase(0, false)]
        [TestCase(2, true)]
        public void キー移動後の静止ポインタークリックは同じ個体へカーソルと次の決定を揃える(int target, bool selected)
        {
            var root = new GameObject("PointerKeyboardSelection", typeof(RectTransform));
            try {
                // 同じIDでも異なるカード個体。選択によるCurrentHandの詰め直しに依存しない。
                var cards = new List<Card> { Create("same", CardSeries.Sword), Create("same", CardSeries.Sword), Create("same", CardSeries.Sword) };
                var model = new CustomScreenSystem(new Deck(cards));
                model.Open(new Card[0], new MockRandomProvider(0));
                var order = new List<Card>(model.CurrentHand);
                var view = root.AddComponent<CustomScreenView>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(CustomScreenView).GetField("customScreen", flags).SetValue(view, model);
                typeof(CustomScreenView).GetField("costDisplay", flags).SetValue(view, root.AddComponent<Text>());
                var cursor = new CustomScreenCursor();
                typeof(CustomScreenView).GetField("cursor", flags).SetValue(view, cursor);
                typeof(CustomScreenView).GetMethod("InitializeInputHand", flags).Invoke(view, new object[] { order });
                view.ConfigureLogicalConfirmation((time, action) => action(), () => 0);
                if (selected) view.OnCardClicked(order[target]);
                cursor.MoveToCard((target + 1) % order.Count);

                // 再入場のPointerEnterがないクリックでも操作位置を更新する。
                view.OnCardClicked(order[target]);
                Assert.AreEqual(target, cursor.CurrentIndex);
                Assert.AreEqual(!selected, model.SelectedCards.Contains(order[target]));
                view.HandleLogicalConfirmation(new Olca.Core.Logic.Integration.LogicalInput { MenuDecideButtonDown = true });
                Assert.AreEqual(selected, model.SelectedCards.Contains(order[target]));
                foreach (var card in order)
                    if (!ReferenceEquals(card, order[target])) Assert.IsFalse(model.SelectedCards.Contains(card));
            } finally { Object.DestroyImmediate(root); }
        }

        [TestCase(5, true, 5, 2)]
        [TestCase(8, false, 6, 2)]
        [TestCase(9, false, 9, 3)]
        public void カードクリック_選択可否と表示合計と確定内容が一致する(int limit, bool consecutive, int total, int count)
        {
            var cards = new List<Card> {
                Create("a", CardSeries.Sword),
                Create("b", consecutive ? CardSeries.Sword : CardSeries.Bomb),
                Create("c", CardSeries.Sword)
            };
            var model = new CustomScreenSystem(new Deck(cards), maxCost: limit);
            model.Open(new Card[0], new MockRandomProvider(0));
            var go = new GameObject("CostDisplayTest", typeof(RectTransform));
            try
            {
                var text = go.AddComponent<Text>();
                var view = go.AddComponent<CustomScreenView>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(CustomScreenView).GetField("costDisplay", flags).SetValue(view, text);
                typeof(CustomScreenView).GetField("customScreen", flags).SetValue(view, model);
                view.OnCardClicked(cards[0]);
                view.OnCardClicked(cards[1]);
                if (!consecutive) view.OnCardClicked(cards[2]);
                Assert.AreEqual(total, model.GetTotalUsedCost());
                Assert.AreEqual(limit - total, model.RemainingCost);
                Assert.AreEqual($"コスト: {total} / {limit}", text.text);
                Assert.AreEqual(Color.white, text.color);
                Assert.AreEqual(count, model.SelectedCards.Count);
                var expected = new List<Card>(model.SelectedCards);
                model.Confirm();
                model.Close();
                CollectionAssert.AreEqual(expected, model.AvailableCards);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void 中間解除は表示不変で末尾解除と再選択だけ反映する()
        {
            var cards = new List<Card> { Create("a", CardSeries.Sword), Create("b", CardSeries.Bomb), Create("c", CardSeries.Sword) };
            var model = new CustomScreenSystem(new Deck(cards));
            model.Open(new Card[0], new MockRandomProvider(0));
            var go = new GameObject("CostDisplayTest", typeof(RectTransform));
            try
            {
                var text = go.AddComponent<Text>();
                var view = go.AddComponent<CustomScreenView>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(CustomScreenView).GetField("costDisplay", flags).SetValue(view, text);
                typeof(CustomScreenView).GetField("customScreen", flags).SetValue(view, model);
                foreach (var card in cards) view.OnCardClicked(card);
                Assert.AreEqual("コスト: 9 / 10", text.text);
                view.OnCardClicked(cards[1]);
                Assert.AreEqual("コスト: 9 / 10", text.text);
                CollectionAssert.AreEqual(cards, model.SelectedCards);
                view.OnCardClicked(cards[2]);
                Assert.AreEqual("コスト: 6 / 10", text.text);
                view.OnCardClicked(cards[2]);
                Assert.AreEqual("コスト: 9 / 10", text.text);
                CollectionAssert.AreEqual(cards, model.SelectedCards);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void 中間解除拒否_上限内表示と確定ボタンを維持する()
        {
            var a = Create("a", CardSeries.Sword);
            var b = new Card("b", "B", 0, CardRarity.Normal, CardCategory.Attack, ElementType.None, CardSeries.Bomb, 1, "テスト");
            var c = Create("c", CardSeries.Bomb);
            var model = new CustomScreenSystem(new Deck(new List<Card> { a, b, c }), maxCost: 5);
            model.Open(new Card[0], new MockRandomProvider(0));
            var go = new GameObject("CostDisplayTest", typeof(RectTransform));
            try
            {
                var text = go.AddComponent<Text>();
                var button = go.AddComponent<Button>();
                var view = go.AddComponent<CustomScreenView>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(CustomScreenView).GetField("costDisplay", flags).SetValue(view, text);
                typeof(CustomScreenView).GetField("confirmButton", flags).SetValue(view, button);
                typeof(CustomScreenView).GetField("customScreen", flags).SetValue(view, model);
                foreach (var card in new[] { a, b, c }) view.OnCardClicked(card);
                Assert.IsTrue(button.interactable);
                view.OnCardClicked(b);
                Assert.AreEqual("コスト: 5 / 5", text.text);
                Assert.AreEqual(Color.white, text.color);
                Assert.IsTrue(button.interactable);
                view.OnCardClicked(c);
                Assert.AreEqual("コスト: 3 / 5", text.text);
                Assert.IsTrue(button.interactable);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        private static Card Create(string id, CardSeries series) =>
            new Card(id, id, 3, CardRarity.Normal, CardCategory.Attack, ElementType.None, series, 1, "テスト");

        [TestCase(16f / 9f)]
        [TestCase(4f / 3f)]
        [TestCase(691f / 327f)]
        [TestCase(9f / 16f)]
        public void 共通カメラは画面比率にかかわらず横七マスでスケールを変えない(float aspect)
        {
            var go = new GameObject("SevenCellCamera");
            var viewObject = new GameObject("FieldView");
            try
            {
                var camera = go.AddComponent<Camera>();
                camera.orthographic = true;
                camera.aspect = aspect;
                camera.transform.localScale = new Vector3(1f, 1f, 1f);
                var view = viewObject.AddComponent<GameFieldView>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(GameFieldView).GetField("fieldCamera", flags).SetValue(view, camera);
                var refresh = typeof(GameFieldView).GetMethod("UpdateCameraFraming", flags);
                refresh.Invoke(view, null);
                Assert.AreEqual(7f, camera.orthographicSize * 2f * camera.aspect, 0.0001f);
                Assert.AreEqual(0.25f, camera.WorldToViewportPoint(new Vector3(0f, -0.25f, 0f)).y, 0.0001f);
                Assert.AreEqual(Vector3.one, camera.transform.localScale);
                camera.aspect = 2f;
                refresh.Invoke(view, null);
                Assert.AreEqual(1.75f, camera.orthographicSize, 0.0001f);
            }
            finally
            {
                Object.DestroyImmediate(viewObject);
                Object.DestroyImmediate(go);
            }
        }

        [TestCase(CardRarity.Normal,"スタンダード")]
        [TestCase(CardRarity.Limited,"リミテッド")]
        [TestCase(CardRarity.Ultimate,"アルティメット")]
        public void カード報酬のレギュレーションは識別子を変えず確定したカナ名称を表示する(CardRarity value,string expected)
        {
            var root=new GameObject("RegulationFixture",typeof(RectTransform));
            try {
                var view=root.AddComponent<CardSelectionItemView>();var label=new GameObject("CardRarity",typeof(RectTransform),typeof(Text));label.transform.SetParent(root.transform,false);
                typeof(CardSelectionItemView).GetField("cardRarityText",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,label.GetComponent<Text>());
                var card=new Card("fixture","テスト",1,value,CardCategory.Attack,ElementType.None,CardSeries.None,1,"");view.Setup(card);
                Assert.AreEqual(expected,label.GetComponent<Text>().text);Assert.AreEqual(value,card.Rarity);Assert.AreEqual("fixture",card.Id);
                Assert.AreEqual(expected,CustomDisplay.Regulation(value));
            }finally{Object.DestroyImmediate(root);}
        }

        [TestCase(RunReturnOutcome.Cleared)]
        [TestCase(RunReturnOutcome.Defeated)]
        [TestCase(RunReturnOutcome.Retreated)]
        public void 帰還ホームの報酬まとめはクリアだけに表示し敗北撤退の現在能力と再出撃は保つ(RunReturnOutcome outcome)
        {
            var root=new GameObject("ReturnSummaryFixture",typeof(RectTransform));ClearReturnView view=null;int departures=0;
            var profile=new ClearReturnProfile{Level=2,Experience=100,Tokens=7,ReturnedHp=105,Revision=4};
            var flow=new ClearReturnData{RunId="fixture",Stage=ClearReturnStage.Returned,Outcome=outcome,ReturnedMaxHp=105,ReturnedAttack=11};
            try {
                view=root.AddComponent<ClearReturnView>();view.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),null,null,null,null,()=>departures++);
                view.Render(profile,flow,false,null);
                var home=CustomDisplay.Katakana(root.GetComponentsInChildren<Text>().Single(t=>t.name=="HomeStats").text);
                StringAssert.Contains("HP 105/105",home);StringAssert.Contains("11",home);
                if(outcome==RunReturnOutcome.Cleared)StringAssert.Contains("ホゾンズみ",home);
                else {StringAssert.DoesNotContain("+0",home);StringAssert.DoesNotContain("ウシナ",home);StringAssert.DoesNotContain("ホゾンズみ",home);}
                Assert.IsFalse(root.GetComponentsInChildren<Text>().Any(t=>t.name=="AwardSummary"||t.name=="AwardCards"));
                root.GetComponentsInChildren<Button>().Single(b=>b.name=="NextDeparture").onClick.Invoke();Assert.AreEqual(1,departures);
                Assert.AreEqual(100,profile.Experience);Assert.AreEqual(7,profile.Tokens);Assert.AreEqual(4,profile.Revision);Assert.IsEmpty(profile.Owned);
            }finally{if(view!=null)typeof(ClearReturnView).GetMethod("OnDestroy",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);Object.DestroyImmediate(root);}
        }

        [TestCase("敗北して帰還しました","ハイボクしてキカンしました")]
        [TestCase("総経験値 0 / 永続所持カード / 装備 / トークン交換所 / カード図鑑","ソウケイケンチ 0 / エイゾクショジカード / ソウビ / トークンコウカンジョ / カードズカン")]
        [TestCase("基本 / 無属性 / 再出撃 / 前へ / 次へ","キホン / ムゾクセイ / サイシュツゲキ / マエへ / ツギへ")]
        [TestCase("持ち帰りカードを選択","モちカエりカードをセンタク")]
        [TestCase("同じカード1枚まで・★★★不可","オナじカード1マイまで・★★★フカ")]
        [TestCase("経験値予定 +100 / 経験値反映","ケイケンチヨテイ +100 / ケイケンチハンエイ")]
        [TestCase("経験値 +100（反映済み） / 超過変換 +0 トークン","ケイケンチ +100（ハンエイズみ） / チョウカヘンカン +0 トークン")]
        [TestCase("帰還後：HP 100/100 / 攻略中の状態を解除して全回復します","キカンゴ：HP 100/100 / コウリャクチュウのジョウタイをカイジョしてゼンカイフクします")]
        [TestCase("持ち帰れる獲得カードはありません","モちカエれるカクトクカードはありません")]
        [TestCase("カード・経験値は保存済みです","カード・ケイケンチはホゾンズみです")]
        public void 帰還画面の既存用語をフォント変更せずカナで表示する(string source,string expected)
            =>Assert.AreEqual(expected,CustomDisplay.Katakana(source));

        [TestCase(0L,"ゲキハタイム: 00:00.00")]
        [TestCase(1L,"ゲキハタイム: 00:00.01")]
        [TestCase(59L,"ゲキハタイム: 00:00.98")]
        [TestCase(60L,"ゲキハタイム: 00:01.00")]
        [TestCase(3599L,"ゲキハタイム: 00:59.98")]
        [TestCase(3600L,"ゲキハタイム: 01:00.00")]
        public void 報酬の撃破時間は整数論理フレームから表示する(long frames,string expected)
            =>Assert.AreEqual(expected,CardSelectionView.FormatBattleTime(frames));
        [Test]
        public void 未計測の撃破時間は捏造せず負の時刻を拒否する()
        {
            Assert.AreEqual("",CardSelectionView.FormatBattleTime(null));
            Assert.Throws<System.ArgumentOutOfRangeException>(()=>CardSelectionView.FormatBattleTime(-1));
            StringAssert.StartsWith("ゲキハタイム: ",CardSelectionView.FormatBattleTime(long.MaxValue));
        }

        [TestCase(false)] [TestCase(true)]
        public async System.Threading.Tasks.Task 報酬の受取と明示スキップは最初の入力だけで確定し再表示でもボタンを増やさない(bool skipFirst)
        {
            var root = new GameObject("RewardSkip", typeof(RectTransform));
            var headingObject=new GameObject("TitleText",typeof(RectTransform),typeof(Text));headingObject.transform.SetParent(root.transform,false);
            var heading=headingObject.GetComponent<Text>();heading.text="カードを1枚獲得";
            heading.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");var originalFont=heading.font;
            try {
                var view = root.AddComponent<CardSelectionView>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(CardSelectionView).GetField("containerRoot", flags).SetValue(view, root);
                var countObject=new GameObject("DeckCount",typeof(RectTransform),typeof(Text));countObject.transform.SetParent(root.transform,false);
                var countText=countObject.GetComponent<Text>();typeof(CardSelectionView).GetField("deckCountText",flags).SetValue(view,countText);
                typeof(CardSelectionView).GetField("cardItems", flags).SetValue(view, new CardSelectionItemView[0]);
                var card = Create("reward", CardSeries.Sword);
                for (int repeat=0; repeat<2; repeat++) {
                    var task = view.ShowAsync(new[] { card }, 6, battleLogicalFrames:repeat==0?(long?)61:null).AsTask();
                    var time=root.transform.Find("BattleTimeText").GetComponent<Text>();
                    Assert.AreEqual(repeat==0,time.gameObject.activeSelf);
                    Assert.AreEqual(repeat==0?"ゲキハタイム: 00:01.01":"",time.text);
                    Assert.AreSame(countText.font,time.font);Assert.IsFalse(time.raycastTarget);
                    Assert.AreEqual(1,root.GetComponentsInChildren<Text>(true).Count(t=>t.name=="BattleTimeText"));
                    var button = root.GetComponentInChildren<Button>(true);
                    Assert.AreEqual("SkipCardReward", button.name);
                    Assert.AreEqual("カードを1マイカクトク",heading.text);Assert.AreSame(originalFont,heading.font);Assert.AreEqual(Color.white,countText.color);
                    Canvas.ForceUpdateCanvases();Assert.AreEqual("ウけトらずにススむ",button.GetComponentInChildren<Text>(true).text);
                    Assert.AreEqual(1, root.GetComponentsInChildren<Button>(true).Length);
                    // ポーズ中は明示スキップでも報酬を確定しない。
                    Olca.Unity.GameplayPause.SetPaused(true); button.onClick.Invoke(); Assert.IsFalse(task.IsCompleted);
                    Olca.Unity.GameplayPause.SetPaused(false); Olca.Unity.GameplayPause.UpdateInputBarrier(false);
                    Olca.Unity.GameplayPause.AdvanceLogicalFrame(); Olca.Unity.GameplayPause.AdvanceLogicalFrame();
                    if (skipFirst) button.onClick.Invoke();
                    typeof(CardSelectionView).GetMethod("OnItemClicked", flags).Invoke(view, new object[] { card });
                    button.onClick.Invoke();
                    Assert.AreSame(skipFirst ? null : card, await task); Assert.IsFalse(root.activeSelf);
                }
            } finally {
                Object.DestroyImmediate(root); Olca.Unity.GameplayPause.SetPaused(false); Olca.Unity.GameplayPause.UpdateInputBarrier(false);
                Olca.Unity.GameplayPause.AdvanceLogicalFrame(); Olca.Unity.GameplayPause.AdvanceLogicalFrame();
            }
        }

        [TestCase(691, 327, 3)]
        [TestCase(1280, 720, 3)]
        [TestCase(640, 480, 1)]
        public void 報酬カードは画面内へ等比配置される(int width, int height, int count)
        {
            var root = new GameObject("RewardLayout", typeof(RectTransform));
            try
            {
                var parent = (RectTransform)root.transform;
                parent.sizeDelta = new Vector2(width, height);
                var view = root.AddComponent<CardSelectionView>();
                var items = new CardSelectionItemView[count];
                for (int i = 0; i < count; i++)
                {
                    var child = new GameObject("Card", typeof(RectTransform));
                    child.transform.SetParent(root.transform, false);
                    ((RectTransform)child.transform).sizeDelta = new Vector2(280, 380);
                    items[i] = child.AddComponent<CardSelectionItemView>();
                }
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(CardSelectionView).GetField("cardItems", flags).SetValue(view, items);
                typeof(CardSelectionView).GetMethod("UpdateChoiceLayout", flags).Invoke(view, null);
                foreach (var item in items)
                {
                    var rect = (RectTransform)item.transform;
                    Assert.AreEqual(rect.localScale.x, rect.localScale.y);
                    Assert.LessOrEqual(Mathf.Abs(rect.anchoredPosition.x) + rect.rect.width * rect.localScale.x / 2f, width / 2f - 16f + 0.01f);
                    Assert.LessOrEqual(rect.rect.height * rect.localScale.y, height - 64f + 0.01f);
                }
            }
            finally { Object.DestroyImmediate(root); }
        }
        [TestCase(false)]
        [TestCase(true)]
        public void 加工Undoボタンは二重入力と確定競合で余分に戻さない(bool confirmFirst)
        {
            var a = Create("a", CardSeries.Sword);
            var t1 = new Card("t1", "調律", 1, CardRarity.Normal, CardCategory.Tuning, ElementType.None, CardSeries.None, 0, "", modifier: new CardModifier { BonusDamage = 1 });
            t1 = t1.WithTuningDefinition(new TuningGrantDefinition("undo", new[] { new TuningEffectDefinition("bonus", 1,
                new Dictionary<int, CardModifier> { { 1, new CardModifier { BonusDamage = 1 } } }) }));
            var t2 = t1.Clone();
            var model = new CustomScreenSystem(new Deck(new List<Card> { a, t1, t2 }), tuningSystem: new TuningSystem(Olca.Tests.Mocks.MockTuningDefinitions.FromModifier));
            model.Open(new Card[0], new MockRandomProvider(0));
            var first = model.ExecuteTuning(a, t1).ResultCard;
            model.ExecuteTuning(first, t2);
            var root = new GameObject("UndoButtonTest", typeof(RectTransform));
            try
            {
                var confirmObject = new GameObject("Confirm", typeof(RectTransform), typeof(Image), typeof(Button));
                confirmObject.transform.SetParent(root.transform, false);
                var labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
                labelObject.transform.SetParent(confirmObject.transform, false);
                var view = root.AddComponent<CustomScreenView>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(CustomScreenView).GetField("confirmButton", flags).SetValue(view, confirmObject.GetComponent<Button>());
                typeof(CustomScreenView).GetField("customScreen", flags).SetValue(view, model);
                typeof(CustomScreenView).GetMethod("EnsureUndoButton", flags).Invoke(view, null);
                var button = (Button)typeof(CustomScreenView).GetField("undoCustomizationButton", flags).GetValue(view);
                Assert.AreEqual("加工を戻す", button.GetComponentInChildren<Text>().text);
                Assert.AreEqual(Navigation.Mode.None, button.navigation.mode);
                if (confirmFirst) model.Confirm();
                typeof(CustomScreenView).GetMethod("UpdateUndoButton", flags).Invoke(view, null);
                button.onClick.Invoke();
                button.onClick.Invoke();
                Assert.AreEqual(confirmFirst ? 2 : 1, model.CustomizationUndoCount);
                Assert.IsFalse(button.interactable);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase("empty")]
        [TestCase("closed")]
        [TestCase("confirming")]
        public void 加工Undoボタンは操作できない状態で無効(string state)
        {
            var a = Create("a", CardSeries.Sword);
            var t = new Card("t", "調律", 1, CardRarity.Normal, CardCategory.Tuning, ElementType.None, CardSeries.None, 0, "");
            var model = new CustomScreenSystem(new Deck(new List<Card> { a, t }), tuningSystem: new TuningSystem(Olca.Tests.Mocks.MockTuningDefinitions.FromModifier));
            model.Open(new Card[0], new MockRandomProvider(0));
            if (state != "empty") model.ExecuteTuning(a, t);
            if (state == "closed") { model.Close(); model.Open(new Card[0], new MockRandomProvider(0)); }
            if (state == "confirming") model.Confirm();
            var go = new GameObject("UndoState", typeof(RectTransform), typeof(Button));
            try
            {
                var view = go.AddComponent<CustomScreenView>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(CustomScreenView).GetField("customScreen", flags).SetValue(view, model);
                typeof(CustomScreenView).GetField("undoCustomizationButton", flags).SetValue(view, go.GetComponent<Button>());
                typeof(CustomScreenView).GetMethod("UpdateUndoButton", flags).Invoke(view, null);
                Assert.IsFalse(go.GetComponent<Button>().interactable);
            }
            finally { Object.DestroyImmediate(go); }
        }
        [Test]
        public void 加工Undoボタンは閉鎖と確定中に非表示となり再開時に戻る()
        {
            var model = new CustomScreenSystem(new Deck(new List<Card>()));
            var root = new GameObject("UndoVisibility", typeof(RectTransform));
            var buttonObject = new GameObject("UndoButton", typeof(RectTransform), typeof(Button));
            buttonObject.transform.SetParent(root.transform);
            try
            {
                var view = root.AddComponent<CustomScreenView>();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(CustomScreenView).GetField("customScreen", flags).SetValue(view, model);
                typeof(CustomScreenView).GetField("undoCustomizationButton", flags).SetValue(view, buttonObject.GetComponent<Button>());
                var refresh = typeof(CustomScreenView).GetMethod("UpdateUndoButton", flags);
                refresh.Invoke(view, null);
                Assert.IsFalse(buttonObject.activeSelf);
                model.Open(new Card[0], new MockRandomProvider(0));
                refresh.Invoke(view, null);
                Assert.IsTrue(buttonObject.activeSelf);
                Assert.IsFalse(buttonObject.GetComponent<Button>().interactable);
                model.Confirm();
                refresh.Invoke(view, null);
                Assert.IsFalse(buttonObject.activeSelf);
                model.Close();
                refresh.Invoke(view, null);
                Assert.IsFalse(buttonObject.activeSelf);
                model.Open(new Card[0], new MockRandomProvider(0));
                refresh.Invoke(view, null);
                Assert.IsTrue(buttonObject.activeSelf);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void 共通床は二対一の切り出しを等比描画し戦闘前後で接地面を保つ()
        {
            var go = new GameObject("SharedFloor");
            var texture = new Texture2D(64, 64);
            var source = Sprite.Create(texture, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 64f);
            try
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var grid = go.AddComponent<WorldBattleGridView>();
                typeof(WorldBattleGridView).GetField("panelSprite", flags).SetValue(grid, source);
                typeof(WorldBattleGridView).GetField("panelScale", flags).SetValue(grid, 1f);
                typeof(WorldBattleGridView).GetMethod("Awake", flags).Invoke(grid, null);
                var floor = go.GetComponentsInChildren<SpriteRenderer>();
                foreach (var renderer in floor)
                {
                    Assert.AreEqual(64f, renderer.sprite.rect.width);
                    Assert.AreEqual(32f, renderer.sprite.rect.height);
                    Assert.AreEqual(renderer.transform.localScale.x, renderer.transform.localScale.y);
                    Assert.AreEqual(1.6f, renderer.bounds.size.x, 0.0001f);
                    Assert.AreEqual(0.8f, renderer.bounds.size.y, 0.0001f);
                    if (renderer.enabled) Assert.AreEqual(-0.3f, renderer.bounds.max.y, 0.0001f);
                }
                grid.Show(new BattleField(), 0f);
                var occupied = new System.Collections.Generic.HashSet<int>();
                foreach (var renderer in floor)
                {
                    if (!renderer.enabled) continue;
                    Assert.AreEqual(-0.3f, renderer.bounds.max.y, 0.0001f);
                    Assert.IsTrue(occupied.Add(Mathf.RoundToInt(renderer.transform.position.x / grid.CellSize)), "床の二重表示");
                }
                grid.Hide();
                Assert.IsTrue(go.activeSelf);
                Assert.IsTrue(System.Array.Exists(floor, renderer => renderer.enabled));
                Assert.AreEqual(3 * 1.6f, grid.SnapWorldXToCellCenter(5.5f), 0.0001f);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(source); Object.DestroyImmediate(texture); }
        }

        [TestCase(1f)]
        [TestCase(1.6f)]
        [TestCase(1.92f)]
        [TestCase(2.56f)]
        public void 表示単位を変えても論理マス距離と共通カメラの七マス幅を保つ(float units)
        {
            var gridObject = new GameObject("GridUnits");
            var viewObject = new GameObject("FieldUnits");
            var cameraObject = new GameObject("CameraUnits");
            try
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var grid = gridObject.AddComponent<WorldBattleGridView>();
                typeof(WorldBattleGridView).GetField("panelSize", flags).SetValue(grid, units);
                typeof(WorldBattleGridView).GetField("originX", flags).SetValue(grid, 12.5f);
                Assert.AreEqual(units, grid.GridIndexToWorldX(4) - grid.GridIndexToWorldX(3), 0.0001f);
                Assert.AreEqual(3.75f, grid.WorldToLogical(grid.LogicalToWorld(3.75f)), 0.0001f);
                Assert.AreEqual(12.5f + 2.5f * units, grid.GridCenterWorldX, 0.0001f);
                var camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true; camera.aspect = 16f / 9f;
                var view = viewObject.AddComponent<GameFieldView>();
                typeof(GameFieldView).GetField("fieldCamera", flags).SetValue(view, camera);
                typeof(GameFieldView).GetField("battleGridView", flags).SetValue(view, grid);
                typeof(GameFieldView).GetMethod("UpdateCameraFraming", flags).Invoke(view, null);
                Assert.AreEqual(7f * units, camera.orthographicSize * 2f * camera.aspect, 0.0001f);
                Assert.AreEqual(7.5f * units, view.LogicalToWorld(7.5f), 0.0001f);
                Assert.AreEqual(Vector3.one, view.transform.localScale);
            }
            finally { Object.DestroyImmediate(gridObject); Object.DestroyImmediate(viewObject); Object.DestroyImmediate(cameraObject); }
        }
        [Test]
        public void 足元表示差分は親座標を変えず再適用でも累積しない()
        {
            var go = new GameObject("FootlineView");
            var root = new GameObject("LogicalPlayer");
            var spriteObject = new GameObject("PlayerSprite");
            try
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var grid = go.AddComponent<WorldBattleGridView>();
                var view = go.AddComponent<GameFieldView>();
                root.transform.position = new Vector3(12f, 3f, 0f);
                spriteObject.transform.SetParent(root.transform, false);
                spriteObject.transform.localPosition = new Vector3(0f, -0.3f, 0f);
                var sprite = spriteObject.AddComponent<SpriteRenderer>();
                typeof(GameFieldView).GetField("playerTransform", flags).SetValue(view, root.transform);
                typeof(GameFieldView).GetField("playerSprite", flags).SetValue(view, sprite);
                typeof(GameFieldView).GetField("battleGridView", flags).SetValue(view, grid);
                var apply = typeof(GameFieldView).GetMethod("ApplyCharacterDisplayOffset", flags);
                apply.Invoke(view, null);
                apply.Invoke(view, null);
                Assert.AreEqual(-0.36f, view.CharacterDisplayOffsetY, 0.0001f);
                Assert.AreEqual(-0.66f, sprite.transform.localPosition.y, 0.0001f);
                Assert.AreEqual(new Vector3(12f, 3f, 0f), root.transform.position);
                Assert.AreEqual(Vector3.one, sprite.transform.localScale);
                Assert.AreEqual(1.6f, view.LogicalToWorld(1f), 0.0001f);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(root); }
        }
        [Test]
        public void 前景は床より下を覆い等比タイルで控えめに速く流れる()
        {
            var go = new GameObject("ForegroundTest");
            var cameraObject = new GameObject("ForegroundCamera");
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Sprite sprite = null;
            try
            {
                Assert.IsTrue(texture.LoadImage(System.IO.File.ReadAllBytes(UnityEngine.Application.dataPath + "/Art/Sprites/Tiles/cave_foreground.png")));
                Assert.AreEqual(512, texture.width); Assert.AreEqual(128, texture.height);
                var alpha = texture.GetPixels32();
                int opaqueBandRows = 0;
                while (opaqueBandRows < texture.height && Enumerable.Range(0, texture.width).All(x => alpha[opaqueBandRows * texture.width + x].a == 255)) opaqueBandRows++;
                var heightProfile = Enumerable.Range(0, texture.width).Select(x => Enumerable.Range(0, texture.height).Where(y => alpha[y * texture.width + x].a != 0).Max() + 1).ToArray();
                int peakRows = heightProfile.Max();
                Assert.AreEqual(22, opaqueBandRows, "谷を含む全幅不透明帯の実素材alphaを使う");
                Assert.AreEqual(45, peakRows);
                Assert.IsTrue(Enumerable.Range(0, 22).All(x => heightProfile[x] == 27 && heightProfile[texture.width - 22 + x] == 27));
                bool CoversFlatEnds(int overlap) => Enumerable.Range(0, 22).All(x => heightProfile[texture.width - overlap + x] > heightProfile[x] && heightProfile[overlap - 22 + x] > heightProfile[texture.width - 22 + x]);
                int firstOverlap = Enumerable.Range(22, texture.width / 2 - 21).First(CoversFlatEnds), lastOverlap = firstOverlap;
                while (lastOverlap < texture.width / 2 && CoversFlatEnds(lastOverlap + 1)) lastOverlap++;
                Assert.AreEqual(85, firstOverlap); Assert.AreEqual(103, lastOverlap);
                // 112pxでは左端9列が残る。85〜103pxの有効域内で、等倍8px単位の96pxを使う。
                Assert.AreEqual(9, Enumerable.Range(0, 22).Count(x => Mathf.Max(heightProfile[x], heightProfile[texture.width - 112 + x]) <= 27));
                const int overlapPixels = 96;
                Assert.IsTrue(CoversFlatEnds(overlapPixels));
                Assert.GreaterOrEqual(Enumerable.Range(0, 22).Min(x => heightProfile[texture.width - overlapPixels + x]) - 27, 4);
                Assert.GreaterOrEqual(Enumerable.Range(0, 22).Min(x => heightProfile[overlapPixels - 22 + x]) - 27, 9);
                float opaqueBandRatio = (float)opaqueBandRows / texture.height;
                float tileOverlapRatio = (float)overlapPixels / texture.width;
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 64f);
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true; camera.aspect = 16f / 9f; camera.orthographicSize = 3.15f;
                camera.transform.position = new Vector3(0f, 1.275f, -10f);
                var grid = go.AddComponent<WorldBattleGridView>();
                typeof(WorldBattleGridView).GetMethod("Awake", flags).Invoke(grid, null);
                var floor = go.transform.Find("FloorPanel_0").GetComponent<SpriteRenderer>();
                Assert.AreEqual(floor.bounds.min.y, grid.RenderedFloorBottomY, 0.0001f, "論理高さではなく実際の床Sprite下端を使う");
                var layer = go.AddComponent<ScrollingBackgroundView>();
                typeof(ScrollingBackgroundView).GetField("targetCamera", flags).SetValue(layer, camera);
                typeof(ScrollingBackgroundView).GetField("foregroundGrid", flags).SetValue(layer, grid);
                var refresh = typeof(ScrollingBackgroundView).GetMethod("UpdateForeground", flags);
                refresh.Invoke(layer, null);
                Assert.IsNull(typeof(ScrollingBackgroundView).GetField("foregroundRoot", flags).GetValue(layer), "素材なしで仮前景を出さない");
                typeof(ScrollingBackgroundView).GetField("foregroundSprite", flags).SetValue(layer, sprite);
                typeof(ScrollingBackgroundView).GetField("foregroundOpaqueTop", flags).SetValue(layer, opaqueBandRatio);
                typeof(ScrollingBackgroundView).GetField("foregroundTileOverlapRatio", flags).SetValue(layer, tileOverlapRatio);
                refresh.Invoke(layer, null);
                var root = (Transform)typeof(ScrollingBackgroundView).GetField("foregroundRoot", flags).GetValue(layer);
                var fill = root.Find("ForegroundOpaqueBase").GetComponent<SpriteRenderer>();
                float pixelHeight = camera.orthographicSize * 2f / Mathf.Max(1, camera.pixelHeight);
                Assert.AreEqual(2f, (fill.bounds.max.y - floor.bounds.min.y) / pixelHeight, 0.001f, "透明な谷でも実下端を画面2px分覆う");
                Assert.AreEqual(-1.875f, fill.bounds.min.y, 0.0001f);
                Assert.GreaterOrEqual(fill.bounds.size.x, 11.2f);
                var rock = root.Find("ForegroundRock_0").GetComponent<SpriteRenderer>();
                Assert.AreEqual(rock.transform.localScale.x, rock.transform.localScale.y);
                Assert.AreEqual(Vector3.one, rock.transform.localScale);
                float tileStep = sprite.bounds.size.x * (1f - tileOverlapRatio);
                Assert.AreEqual(6.5f, tileStep, .0001f);
                Assert.AreEqual(tileStep, root.Find("ForegroundRock_1").position.x - rock.transform.position.x, .0001f);
                Assert.AreEqual(fill.bounds.max.y, rock.bounds.min.y + rock.bounds.size.y * opaqueBandRatio, .0001f, "最高峰ではなく全幅不透明帯を床下端へ重ねる");
                Assert.AreEqual(23f / 64f, rock.bounds.size.y * (peakRows - opaqueBandRows) / texture.height, .0001f, "原絵の凹凸と等倍scaleを保つ");
                float before = rock.transform.position.x;
                camera.transform.position += new Vector3(0.1f, 0f, 0f);
                refresh.Invoke(layer, null);
                Assert.AreEqual(-0.012f, rock.transform.position.x - before, 0.0001f);
                camera.transform.position -= new Vector3(0.1f, 0f, 0f);
                refresh.Invoke(layer, null);
                Assert.AreEqual(before, rock.transform.position.x, 0.0001f);
                foreach (var size in new[] { (1920, 1080), (3840, 2160), (1440, 1080), (2520, 1080), (1920, 1080) })
                {
                    camera.pixelRect = new Rect(0, 0, size.Item1, size.Item2);
                    camera.aspect = (float)size.Item1 / size.Item2;
                    camera.orthographicSize = 3.15f * Mathf.Max(1f, (16f / 9f) / camera.aspect);
                    foreach (var offset in new[] { new Vector2(-4.5f, -.3f), new Vector2(3.3f, .3f), Vector2.zero })
                    {
                        camera.transform.position = new Vector3(offset.x, 1.275f + offset.y, -10f);
                        refresh.Invoke(layer, null);
                        float worldHeight = camera.orthographicSize * 2f;
                        float worldWidth = worldHeight * camera.aspect;
                        float worldPixel = worldHeight / camera.pixelHeight;
                        Assert.AreEqual(2f, (fill.bounds.max.y - floor.bounds.min.y) / worldPixel, .002f);
                        Assert.AreEqual(camera.transform.position.y - worldHeight / 2f, fill.bounds.min.y, .0001f);
                        Assert.Less(fill.bounds.min.x, camera.transform.position.x - worldWidth / 2f);
                        Assert.Greater(fill.bounds.max.x, camera.transform.position.x + worldWidth / 2f);
                        Assert.AreEqual(rock.transform.localScale.x, rock.transform.localScale.y);
                        Assert.AreEqual(fill.bounds.max.y, rock.bounds.min.y + rock.bounds.size.y * opaqueBandRatio, .0001f);
                        var tiles = root.GetComponentsInChildren<SpriteRenderer>().Where(r => r.enabled && r.name.StartsWith("ForegroundRock_")).ToArray();
                        Assert.AreEqual(Mathf.CeilToInt(worldWidth / tileStep) + 2, tiles.Length);
                        Assert.AreEqual(tileStep, root.Find("ForegroundRock_1").position.x - rock.transform.position.x, .0001f);
                        Assert.LessOrEqual(tiles.Min(r => r.bounds.min.x), camera.transform.position.x - worldWidth / 2f);
                        Assert.GreaterOrEqual(tiles.Max(r => r.bounds.max.x), camera.transform.position.x + worldWidth / 2f);
                    }
                }
                // EditModeでは通常MonoBehaviourのライフサイクルが自動実行されない。
                typeof(ScrollingBackgroundView).GetMethod("OnDisable", flags).Invoke(layer, null);
                Assert.IsFalse(root.gameObject.activeSelf);
            }
            finally
            {
                var layer = go.GetComponent<ScrollingBackgroundView>();
                if (layer != null) typeof(ScrollingBackgroundView).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(layer, null);
                Object.DestroyImmediate(go); Object.DestroyImmediate(cameraObject); Object.DestroyImmediate(sprite); Object.DestroyImmediate(texture);
            }
        }
    }
}

namespace Olca.Tests
{
    [NUnit.Framework.TestFixture]
    public class EnemyTelegraphViewTests
    {
        [NUnit.Framework.Test]
        public void マグマ模様と予告は別形状で同居し地形変更と表示寿命へ追従する()
        {
            var root=new UnityEngine.GameObject("HazardViewLifetime");
            try{
                var grid=root.AddComponent<Olca.Presentation.Field.WorldBattleGridView>();var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                grid.GetType().GetMethod("Awake",flags).Invoke(grid,null);var field=new Olca.Core.Logic.Battle.BattleField();var position=new Olca.Core.Domain.Vector2Int(1,0);
                var floor=root.transform.Find("GridPanel_1").GetComponent<UnityEngine.SpriteRenderer>().sprite;
                field.ChangePanelType(position,Olca.Core.Domain.PanelType.Magma);grid.Show(field,0);grid.ShowTelegraphs(new[]{position,position});
                var magma=root.transform.Find("PanelMagma_1");var warning=root.transform.Find("EnemyAttackTelegraph_1");NUnit.Framework.Assert.IsTrue(magma.gameObject.activeSelf);NUnit.Framework.Assert.IsTrue(warning.gameObject.activeSelf);
                NUnit.Framework.Assert.IsNotNull(magma.Find("Fissure1Core"));NUnit.Framework.Assert.IsNotNull(warning.Find("Fill/WarningStem"));
                NUnit.Framework.Assert.AreSame(floor,root.transform.Find("GridPanel_1").GetComponent<UnityEngine.SpriteRenderer>().sprite,"共有床の絵は差し替えない");
                int count=root.transform.childCount;for(int n=0;n<3;n++)grid.Refresh();NUnit.Framework.Assert.AreSame(magma,root.transform.Find("PanelMagma_1"));NUnit.Framework.Assert.AreEqual(count,root.transform.childCount);
                field.ChangePanelType(position,Olca.Core.Domain.PanelType.Normal);grid.Refresh();NUnit.Framework.Assert.IsFalse(magma.gameObject.activeSelf);NUnit.Framework.Assert.IsTrue(warning.gameObject.activeSelf,"地形解除は予告を消さない");
                field.ChangePanelType(position,Olca.Core.Domain.PanelType.Magma);grid.Refresh();grid.GetType().GetMethod("OnDisable",flags).Invoke(grid,null);NUnit.Framework.Assert.IsFalse(magma.gameObject.activeSelf);NUnit.Framework.Assert.IsFalse(warning.gameObject.activeSelf);grid.GetType().GetMethod("OnEnable",flags).Invoke(grid,null);NUnit.Framework.Assert.IsTrue(magma.gameObject.activeSelf);
                grid.Hide();NUnit.Framework.Assert.IsFalse(magma.gameObject.activeSelf);NUnit.Framework.Assert.IsFalse(warning.gameObject.activeSelf);NUnit.Framework.Assert.AreEqual(Olca.Core.Domain.PanelType.Magma,field.GetPanelType(position),"表示解除で地形を変更しない");
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        [NUnit.Framework.Test]
        public void 予告面は床側で角枠だけ本体と持続効果より手前に保ち切替時に解除する()
        {
            var root=new UnityEngine.GameObject("TelegraphViewTest");
            try{
                var grid=root.AddComponent<Olca.Presentation.Field.WorldBattleGridView>();
                typeof(Olca.Presentation.Field.WorldBattleGridView).GetMethod("Awake",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(grid,null);
                grid.Show(new Olca.Core.Logic.Battle.BattleField(),0);
                var tile=new Olca.Core.Domain.Vector2Int(1,0);grid.ShowTelegraphs(new[]{tile,tile});
                var marker=root.transform.Find("EnemyAttackTelegraph_1");NUnit.Framework.Assert.IsTrue(marker.gameObject.activeSelf);NUnit.Framework.Assert.AreEqual(5,marker.childCount);
                foreach(var renderer in marker.GetComponentsInChildren<UnityEngine.SpriteRenderer>()){NUnit.Framework.Assert.AreEqual(renderer.name=="Fill"?2:6,renderer.sortingOrder);NUnit.Framework.Assert.Greater(renderer.color.a,0);}
                var actor=new UnityEngine.GameObject("TelegraphOwner",typeof(UnityEngine.SpriteRenderer));actor.transform.SetParent(root.transform,false);var body=actor.GetComponent<UnityEngine.SpriteRenderer>();body.sprite=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Sprite>("Assets/Art/Sprites/Enemies/grunt_256.png");body.sortingOrder=3;
                using(var condition=new Olca.Presentation.Effects.ActorConditionVisual(Olca.Presentation.Effects.ActorConditionKind.Paralyze)){
                    condition.Refresh(body,true);NUnit.Framework.Assert.Less(marker.Find("Fill").GetComponent<UnityEngine.SpriteRenderer>().sortingOrder,body.sortingOrder);
                    foreach(var renderer in marker.GetComponentsInChildren<UnityEngine.SpriteRenderer>())if(renderer.name!="Fill")NUnit.Framework.Assert.Greater(renderer.sortingOrder,condition.Renderer.sortingOrder);
                }
                NUnit.Framework.Assert.IsFalse(root.transform.Find("EnemyAttackTelegraph_2").gameObject.activeSelf);
                grid.Hide();NUnit.Framework.Assert.IsFalse(marker.gameObject.activeSelf);grid.Show(new Olca.Core.Logic.Battle.BattleField(),0);NUnit.Framework.Assert.IsFalse(marker.gameObject.activeSelf);
                grid.ShowTelegraphs(new[]{new Olca.Core.Domain.Vector2Int(2,0)});NUnit.Framework.Assert.IsFalse(marker.gameObject.activeSelf);NUnit.Framework.Assert.IsTrue(root.transform.Find("EnemyAttackTelegraph_2").gameObject.activeSelf);
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        [NUnit.Framework.Test]
        public void 再読込で未生成マーカーが空配列でも予告の遅延生成と解除を維持する()
        {
            var root=new UnityEngine.GameObject("TelegraphReload");try{
                var grid=root.AddComponent<Olca.Presentation.Field.WorldBattleGridView>();var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                typeof(Olca.Presentation.Field.WorldBattleGridView).GetMethod("Awake",flags).Invoke(grid,null);
                // 実際のPlay再コンパイルで観測したnull→空配列の復元状態。
                typeof(Olca.Presentation.Field.WorldBattleGridView).GetField("attackMarkers",flags).SetValue(grid,System.Array.Empty<UnityEngine.GameObject>());
                NUnit.Framework.Assert.DoesNotThrow(()=>grid.BindTelegraphs(null));grid.ShowTelegraphs(System.Array.Empty<Olca.Core.Domain.Vector2Int>());NUnit.Framework.Assert.IsNull(root.transform.Find("EnemyAttackTelegraph_0"),"予告なしでは生成しない");
                grid.Show(new Olca.Core.Logic.Battle.BattleField(),3.7f);grid.ShowTelegraphs(new[]{new Olca.Core.Domain.Vector2Int(2,0)});var marker=root.transform.Find("EnemyAttackTelegraph_2");NUnit.Framework.Assert.IsTrue(marker.gameObject.activeSelf);NUnit.Framework.Assert.AreEqual(grid.GridIndexToWorldX(2),marker.position.x,.001f);int count=root.transform.childCount;
                grid.BindTelegraphs(null);grid.ShowTelegraphs(System.Array.Empty<Olca.Core.Domain.Vector2Int>());NUnit.Framework.Assert.IsFalse(marker.gameObject.activeSelf);grid.Hide();grid.Show(new Olca.Core.Logic.Battle.BattleField(),3.7f);grid.ShowTelegraphs(new[]{new Olca.Core.Domain.Vector2Int(2,0)});NUnit.Framework.Assert.AreSame(marker,root.transform.Find("EnemyAttackTelegraph_2"));NUnit.Framework.Assert.AreEqual(count,root.transform.childCount);NUnit.Framework.Assert.AreEqual(5,marker.childCount);
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        [NUnit.Framework.Test]
        public void 描画直前に最新予告を読み中断した同フレームに古い枠を残さない()
        {
            var root=new UnityEngine.GameObject("TelegraphLateRead");
            try{
                var grid=root.AddComponent<Olca.Presentation.Field.WorldBattleGridView>();typeof(Olca.Presentation.Field.WorldBattleGridView).GetMethod("Awake",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(grid,null);
                var player=new Olca.Core.Domain.PlayerCharacter(100,new Olca.Core.Domain.Vector2Int(1,0));var enemy=new Olca.Core.Domain.Enemy("e","テスト",100,Olca.Core.Domain.ElementType.None,new Olca.Core.Domain.Vector2Int(3,0),poiseDefinition:new Olca.Core.Domain.EnemyPoiseDefinition(30,3));var battle=new Olca.Core.Logic.Battle.BattleSystem(player,new System.Collections.Generic.List<Olca.Core.Domain.Enemy>{enemy},new Olca.Core.Domain.Deck());
                var card=new Olca.Core.Domain.Card("fixture","テスト",1,Olca.Core.Domain.CardRarity.Normal,Olca.Core.Domain.CardCategory.Attack,Olca.Core.Domain.ElementType.None,Olca.Core.Domain.CardSeries.Sword,7,"",startupFrames:6,poiseDamage:0);
                battle.TrySwitchEnemyActionPattern(enemy,new System.Collections.Generic.List<Olca.Core.Logic.Battle.IEnemyAIAction>{new Olca.Core.Logic.Battle.EnemyCardAction(card,1000)});grid.Show(battle.Field,0);grid.BindTelegraphs(battle);battle.TickFrame(17);grid.Refresh();var marker=root.transform.Find("EnemyAttackTelegraph_1");NUnit.Framework.Assert.IsTrue(marker.gameObject.activeSelf);
                enemy.TakeDamage(40,Olca.Core.Domain.ElementType.None);grid.Refresh();NUnit.Framework.Assert.IsFalse(marker.gameObject.activeSelf);
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}

namespace Olca.Tests
{
    public sealed class CustomCardDetailResizeTests
    {
        [TestCase(1f)] [TestCase(.4f)] [TestCase(0f)]
        public void 詳細の狭幅往復は読取位置と操作を保持し本文切替と再表示は先頭へ戻る(float position)
        {
            var root=new GameObject("CustomDetailsResize",typeof(RectTransform),typeof(Canvas));
            var rootRect=(RectTransform)root.transform;rootRect.sizeDelta=new Vector2(1920,1080);
            var template=new GameObject("Template",typeof(RectTransform),typeof(Image),typeof(Button));template.transform.SetParent(root.transform,false);
            var label=new GameObject("Label",typeof(RectTransform),typeof(Text));label.transform.SetParent(template.transform,false);
            var font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");label.GetComponent<Text>().font=font;
            CustomCardDetailsDialog dialog=null;
            try {
                dialog=CustomCardDetailsDialog.Create(root.transform,font,template.GetComponent<Button>());
                var text=string.Concat(Enumerable.Repeat("ナガイ ショウサイ ノ ヨミトリ カクニン\n",80));
                dialog.SetText(text);Assert.IsTrue(dialog.Open(null,null,()=>true,()=>true));
                var refresh=typeof(CustomCardDetailsDialog).GetMethod("RefreshPresentation",BindingFlags.Instance|BindingFlags.NonPublic);
                void Settle(){Canvas.ForceUpdateCanvases();refresh.Invoke(dialog,null);Canvas.ForceUpdateCanvases();refresh.Invoke(dialog,null);}
                Settle();var scroll=dialog.Scroll;Assert.Greater(scroll.content.rect.height,scroll.viewport.rect.height+100,"実overflowを前提に読取位置を比較する");
                // 初回UGUI layoutでnormalized getter/setterがCanvas更新へ再入する経路を、深さを制限して検証する。
                var direct=(Canvas.WillRenderCanvases)System.Delegate.CreateDelegate(typeof(Canvas.WillRenderCanvases),dialog,refresh);Canvas.preWillRenderCanvases-=direct;
                int depth=0,maxDepth=0;void Reenter(){maxDepth=System.Math.Max(maxDepth,++depth);try{if(depth<4)dialog.ConfigureLayout(0,false);}finally{depth--;}}
                Canvas.preWillRenderCanvases+=Reenter;
                try {typeof(ScrollRect).GetField("m_HasRebuiltLayout",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(scroll,false);Canvas.ForceUpdateCanvases();Assert.Greater(maxDepth,0);Assert.LessOrEqual(maxDepth,2,"Canvas callbackを再帰的にlayoutへ戻さない");}
                finally {Canvas.preWillRenderCanvases-=Reenter;}
                var scrollField=typeof(CustomCardDetailsDialog).GetField("padDetailsScroll",BindingFlags.Instance|BindingFlags.NonPublic);scrollField.SetValue(dialog,null);
                try {Assert.Throws<TargetInvocationException>(()=>refresh.Invoke(dialog,null));}finally{scrollField.SetValue(dialog,scroll);}
                Assert.IsFalse((bool)typeof(CustomCardDetailsDialog).GetField("refreshingPresentation",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(dialog),"例外後も次の正常更新を許す");
                Assert.DoesNotThrow(()=>Settle());
                scroll.verticalNormalizedPosition=position;Settle();Assert.AreEqual(position,scroll.verticalNormalizedPosition,.002f);
                foreach(float narrow in new[]{1f,0f}){dialog.ConfigureLayout(narrow,false);Settle();Assert.Greater(scroll.content.rect.height,scroll.viewport.rect.height+100);Assert.AreEqual(position,scroll.verticalNormalizedPosition,.002f,"狭幅変更で位置を読み替えない");Assert.AreEqual(text,dialog.Body.text);}
                dialog.HandlePad(position>.8f?Olca.Unity.CustomPadCommand.Down:Olca.Unity.CustomPadCommand.Up);float afterPad=scroll.verticalNormalizedPosition;Assert.AreNotEqual(position,afterPad);Settle();dialog.ConfigureLayout(1,false);Settle();Assert.AreEqual(afterPad,scroll.verticalNormalizedPosition,.002f,"安定時のpad操作を次layoutへ反映する");
                scroll.OnScroll(new UnityEngine.EventSystems.PointerEventData(null){scrollDelta=new Vector2(0,-1)});float afterWheel=scroll.verticalNormalizedPosition;Assert.AreNotEqual(afterPad,afterWheel);Settle();dialog.ConfigureLayout(0,false);Settle();Assert.AreEqual(afterWheel,scroll.verticalNormalizedPosition,.002f,"安定時のwheel操作を次layoutへ反映する");
                dialog.SetText(text+"アタラシイ ホンブン");Settle();Assert.AreEqual(1,scroll.verticalNormalizedPosition,.002f,"別内容は以前の読取位置を引き継がない");
                scroll.verticalNormalizedPosition=.3f;Settle();dialog.Abort();dialog.SetText(text);Assert.IsTrue(dialog.Open(null,null,()=>true,()=>true));Settle();Assert.AreEqual(1,scroll.verticalNormalizedPosition,.002f,"閉鎖後の再表示は先頭");
            } finally {if(dialog!=null)typeof(CustomCardDetailsDialog).GetMethod("OnDestroy",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(dialog,null);Object.DestroyImmediate(root);}
        }
    }
}

namespace Olca.Tests
{
    public sealed class InlineCardDescriptionResizeTests
    {
        [TestCase(1f)] [TestCase(.4f)] [TestCase(0f)]
        public void 同じ通常ソードの説明は全文fitを挟んでも位置を保ち別本文だけ先頭へ戻る(float position)
        {
            var root=new GameObject("InlineDescriptionResize",typeof(RectTransform),typeof(Canvas));var view=root.AddComponent<CustomScreenView>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var obj=new GameObject("Description",typeof(RectTransform),typeof(Text));obj.transform.SetParent(root.transform,false);var text=obj.GetComponent<Text>();text.font=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");text.fontSize=28;text.rectTransform.sizeDelta=new Vector2(380,270);
            try {
                typeof(CustomScreenView).GetField("selectedCardDescription",flags).SetValue(view,text);typeof(CustomScreenView).GetMethod("EnsureCardDescriptionScroll",flags).Invoke(view,null);
                var factory=new Olca.Application.Battle.SimpleCardFactory();var sword=factory.CreateById("sword");var other=factory.CreateById("shield");typeof(CustomScreenView).GetField("inputHand",flags).SetValue(view,new List<Card>{sword,other});
                var display=typeof(CustomScreenView).GetMethod("UpdateCursorCardDisplay",flags);var refresh=typeof(CustomScreenView).GetMethod("RefreshKana",flags);display.Invoke(view,new object[]{0});
                void Settle(){Canvas.ForceUpdateCanvases();refresh.Invoke(view,null);Canvas.ForceUpdateCanvases();refresh.Invoke(view,null);}
                Settle();var scroll=obj.GetComponentInParent<ScrollRect>();string original=text.text;Assert.Greater(scroll.content.rect.height,scroll.viewport.rect.height+1,"通常swordを長文化せずoverflowする");
                scroll.verticalNormalizedPosition=position;Settle();Assert.AreEqual(position,scroll.verticalNormalizedPosition,.002f);
                void RoundTrip(float expected){view.ApplyNarrowLayout(1);Settle();Assert.LessOrEqual(scroll.content.rect.height,scroll.viewport.rect.height+.1f,"狭幅用の縦長枠では全文fitする");view.ApplyNarrowLayout(0);Settle();Assert.Greater(scroll.content.rect.height,scroll.viewport.rect.height+1);Assert.AreEqual(expected,scroll.verticalNormalizedPosition,.002f,"同じ本文の幅変更をfocus変更と扱わない");Assert.AreEqual(original,text.text);}
                RoundTrip(position);
                scroll.OnScroll(new UnityEngine.EventSystems.PointerEventData(null){scrollDelta=new Vector2(0,position>.5f?-1:1)});float afterWheel=scroll.verticalNormalizedPosition;Assert.AreNotEqual(position,afterWheel);Settle();RoundTrip(afterWheel);
                var direct=(Canvas.WillRenderCanvases)System.Delegate.CreateDelegate(typeof(Canvas.WillRenderCanvases),view,refresh);Canvas.preWillRenderCanvases-=direct;int depth=0,maxDepth=0;
                void Reenter(){maxDepth=System.Math.Max(maxDepth,++depth);try{if(depth<4)refresh.Invoke(view,null);}finally{depth--;}}
                Canvas.preWillRenderCanvases+=Reenter;try{typeof(ScrollRect).GetField("m_HasRebuiltLayout",flags).SetValue(scroll,false);Canvas.ForceUpdateCanvases();Assert.Greater(maxDepth,0);Assert.LessOrEqual(maxDepth,2);}finally{Canvas.preWillRenderCanvases-=Reenter;}
                var viewport=scroll.viewport;scroll.viewport=null;try{Assert.Throws<TargetInvocationException>(()=>refresh.Invoke(view,null));}finally{scroll.viewport=viewport;}
                Assert.IsFalse((bool)typeof(CustomScreenView).GetField("refreshingCardDescription",flags).GetValue(view),"例外で次の更新を封鎖しない");Assert.DoesNotThrow(()=>Settle());
                display.Invoke(view,new object[]{1});Settle();Assert.AreNotEqual(original,text.text);Assert.AreEqual(1,scroll.verticalNormalizedPosition,.002f,"別本文へのfocus切替は従来通り先頭");
            } finally {typeof(CustomScreenView).GetMethod("OnDestroy",flags).Invoke(view,null);Object.DestroyImmediate(root);}
        }
    }
}


namespace Olca.Tests
{
    public sealed class CustomDisplayNoMatchTests
    {
        private static readonly Dictionary<string,string> readings=(Dictionary<string,string>)typeof(CustomDisplay).GetField("readings",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        [Test]
        public void 変換対象のない文字列とnull空は元の参照を保持する()
        {
            foreach(var input in new[]{null,string.Empty,new string("カード / HP 100 ひらがな Latin🙂㐀".ToCharArray()),"\u4dff","\ua000","\u3004","\u3006","\ud800","\udfff"}){
                var actual=CustomDisplay.Katakana(input);Assert.AreEqual(LegacyKatakana(input),actual);Assert.AreSame(input,actual);
            }
        }
        [Test]
        public void 文字集合の境界と既知未知混在と文脈と再変換は旧実装に一致する()
        {
            foreach(var input in new[]{"\u4dff\u4e00","\u9fff\ua000","\u3004\u3005\u3006","使用予定の選択と使用","一つ","支払い","全て","未知漢字：龘々 HP 1.25 ひらがな","カード／Attack ？？？"}){
                var expected=LegacyKatakana(input);var actual=CustomDisplay.Katakana(input);Assert.AreEqual(expected,actual,input);Assert.AreEqual(ReferenceEquals(input,expected),ReferenceEquals(input,actual),input);Assert.AreEqual(LegacyKatakana(expected),CustomDisplay.Katakana(actual),input);Assert.AreEqual(actual,CustomDisplay.Katakana(actual),input);
            }
            Assert.AreEqual("ヒトつ",CustomDisplay.Katakana("一つ"));Assert.AreEqual("シハラい",CustomDisplay.Katakana("支払い"));Assert.AreEqual("スベて",CustomDisplay.Katakana("全て"));
        }
        [Test]
        public void 全UTF16単文字の出力と戻り参照の同一性は旧実装に一致する()
        {
            int checkedCount=0;
            for(int value=0;value<=char.MaxValue;value++){
                string input=new string((char)value,1);string expected=LegacyKatakana(input),actual=CustomDisplay.Katakana(input);
                if(!string.Equals(expected,actual,System.StringComparison.Ordinal)||ReferenceEquals(input,expected)!=ReferenceEquals(input,actual))Assert.Fail("U+"+value.ToString("X4")+" の出力または参照同一性が異なる");
                checkedCount++;
            }
            Assert.AreEqual(65536,checkedCount);
        }
        private static string LegacyKatakana(string text)
        {
            if(string.IsNullOrEmpty(text))return text;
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

namespace Olca.Tests
{
    public sealed class CardEffectRequestOwnershipTests
    {
        private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
        private sealed class Fixture
        {
            private readonly GameObject parent = new GameObject("inactive-card-effect-fixture");
            private readonly Olca.Tests.Mocks.PresentationClockScope clock = new Olca.Tests.Mocks.PresentationClockScope();
            public readonly Image Image;
            public readonly Olca.Presentation.Effects.CardEffectView Effect;
            public readonly Color Original = new Color(.3f, .4f, .5f, 1);
            private readonly System.Threading.CancellationTokenSource deadline = new System.Threading.CancellationTokenSource(5000);
            private readonly List<System.Threading.CancellationTokenSource> linked = new List<System.Threading.CancellationTokenSource>();
            private readonly List<System.Threading.Tasks.Task> tasks = new List<System.Threading.Tasks.Task>();
            public Fixture()
            {
                try
                {
                    Assert.IsFalse(Olca.Unity.GameplayPause.IsPaused); Assert.Greater(Olca.Unity.GameplayPause.DeltaTime, 0f, "Animation clock prerequisite; do not replace positive duration with zero");
                    parent.SetActive(false); var go = new GameObject("effect", typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent.transform, false); Image = go.GetComponent<Image>(); Image.color = Original;
                    Effect = go.AddComponent<Olca.Presentation.Effects.CardEffectView>(); typeof(Olca.Presentation.Effects.CardEffectView).GetField("targetImage", F).SetValue(Effect, Image); Effect.InitializeIfNeeded();
                    Assert.AreEqual(.15f, (float)typeof(Olca.Presentation.Effects.CardEffectView).GetField("scaleDuration", F).GetValue(Effect));
                }
                catch { UnityEngine.Object.DestroyImmediate(parent); deadline.Dispose(); clock.Dispose(); throw; }
            }
            public bool Highlighted => (bool)typeof(Olca.Presentation.Effects.CardEffectView).GetField("isHighlighted", F).GetValue(Effect);
            private System.Threading.CancellationToken Token(System.Threading.CancellationToken external)
            { if (!external.CanBeCanceled) return deadline.Token; var c = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(external, deadline.Token); linked.Add(c); return c.Token; }
            private System.Threading.Tasks.Task Track(UniTask value) { var t = value.AsTask(); tasks.Add(t); return t; }
            public System.Threading.Tasks.Task Show(System.Threading.CancellationToken ct = default) => Track(Effect.ShowHighlightAsync(Token(ct)));
            public System.Threading.Tasks.Task Hide(System.Threading.CancellationToken ct = default) => Track(Effect.HideHighlightAsync(Token(ct)));
            public System.Threading.Tasks.Task Flash(System.Threading.CancellationToken ct = default) => Track(Effect.PlayConfirmFlashAsync(Token(ct)));
            public async System.Threading.Tasks.Task Wait(params System.Threading.Tasks.Task[] values)
            {
                var all = System.Threading.Tasks.Task.WhenAll(values); var winner = await System.Threading.Tasks.Task.WhenAny(all, System.Threading.Tasks.Task.Delay(5000));
                if (winner != all) { deadline.Cancel(); Assert.Fail("Positive-duration effect did not complete before bounded deadline"); } await all;
                Assert.IsFalse(deadline.IsCancellationRequested, "Animation clock/deadline prerequisite failed");
            }
            public async System.Threading.Tasks.Task Stop()
            {
                deadline.Cancel(); var all = System.Threading.Tasks.Task.WhenAll(tasks); await System.Threading.Tasks.Task.WhenAny(all, System.Threading.Tasks.Task.Delay(1000));
                bool completed = all.IsCompleted;
                try { if (completed) await all; }
                finally { typeof(Olca.Presentation.Effects.CardEffectView).GetMethod("OnDestroy", F).Invoke(Effect, null); UnityEngine.Object.DestroyImmediate(parent); foreach (var c in linked) c.Dispose(); deadline.Dispose(); clock.Dispose(); }
                Assert.IsTrue(completed, "Cancelled effect awaits must drain before next case");
            }
        }
        [Test] public async System.Threading.Tasks.Task 二つのShow後も現要求が選択を保持してHideで元へ戻す()
        {
            var f = new Fixture(); try { var a = f.Show(); var b = f.Show(); await f.Wait(a, b); Assert.IsTrue(f.Highlighted); Assert.AreEqual(Vector3.one * 1.1f, f.Image.rectTransform.localScale); await f.Wait(f.Hide()); Assert.IsFalse(f.Highlighted); Assert.AreEqual(f.Original, f.Image.color); Assert.AreEqual(Vector3.one, f.Image.rectTransform.localScale); } finally { await f.Stop(); }
        }
        [Test] public async System.Threading.Tasks.Task 古いHideの取消は置換後Showの色と選択を戻さない()
        {
            var f = new Fixture(); try { await f.Wait(f.Show()); var a = f.Hide(); var b = f.Show(); await f.Wait(a, b); Assert.IsTrue(f.Highlighted); Assert.AreEqual(Vector3.one * 1.1f, f.Image.rectTransform.localScale); Assert.AreNotEqual(f.Original, f.Image.color); } finally { await f.Stop(); }
        }
        [Test] public async System.Threading.Tasks.Task 現Flashは色だけを戻し古いShowから選択とscaleを壊されない()
        {
            var f = new Fixture(); try { await f.Wait(f.Show()); var a = f.Show(); var b = f.Flash(); await f.Wait(a, b); Assert.AreEqual(f.Original, f.Image.color); Assert.IsTrue(f.Highlighted); Assert.AreEqual(Vector3.one * 1.1f, f.Image.rectTransform.localScale); } finally { await f.Stop(); }
        }
        [TestCase("show")] [TestCase("hide")] [TestCase("flash")]
        public async System.Threading.Tasks.Task 現要求の外部取消は従来の復帰範囲を維持する(string kind)
        {
            var f = new Fixture(); using (var external = new System.Threading.CancellationTokenSource()) try
            {
                if (kind != "show") await f.Wait(f.Show());
                var task = kind == "show" ? f.Show(external.Token) : kind == "hide" ? f.Hide(external.Token) : f.Flash(external.Token);
                Assert.IsFalse(task.IsCompleted); external.Cancel(); await f.Wait(task); Assert.AreEqual(f.Original, f.Image.color);
                Assert.AreEqual(kind == "flash", f.Highlighted); Assert.AreEqual(kind == "flash" ? Vector3.one * 1.1f : Vector3.one, f.Image.rectTransform.localScale);
            } finally { await f.Stop(); }
        }
    }
}
namespace Olca.Tests
{
    public sealed class ManagementJapanese506Tests
    {
        private const string Mixed="回復の剣かな Latin e\u0301★ ";
        private static Card Card(string name)=>new Card("same-id",name,1,CardRarity.Normal,CardCategory.Attack,ElementType.None,CardSeries.Sword,30,string.Concat(Enumerable.Repeat("攻撃を確認します。かな Latin 123。\n",40)),properties:AttackProperty.Sword);
        private static ClearReturnView View(GameObject root){var v=root.AddComponent<ClearReturnView>();v.Initialize(Resources.Load<Font>("OlcaUI/MenuText"),_=>{},()=>{},()=>{},()=>{});return v;}
        private static void Dispose(GameObject root,ClearReturnView v){if(v!=null)typeof(ClearReturnView).GetMethod("OnDestroy",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(v,null);Object.DestroyImmediate(root);}
        [TestCase(1920,true)] [TestCase(1440,true)] [TestCase(1920,false)] [TestCase(1440,false)]
        public void カード付き全文506は自然表示だけ原文をアイコン後にも保持し旧経路とスクロールを保つ(int width,bool natural)
        {
            var root=new GameObject("Readonly506",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,1080);Olca.Presentation.Management.ReadOnlyDetailsDialog dialog=null;
            try{var card=Card(Mixed);string value=CollectionDisplay.PerformanceText(card);dialog=Olca.Presentation.Management.ReadOnlyDetailsDialog.Create(root.transform,Resources.Load<Font>("OlcaUI/MenuText"),card.Name,value,true,card,natural);Canvas.ForceUpdateCanvases();dialog.RefreshLayout();
                var body=dialog.GetComponentsInChildren<Text>().Single(t=>t.name=="ReadonlyCardPerformance");string expected=natural?value:CustomDisplay.Katakana(value);Assert.AreEqual("\n\n"+expected,body.text);Assert.AreEqual(natural?card.Name:CustomDisplay.Katakana(card.Name),dialog.GetComponentsInChildren<Text>().Single(t=>t.name=="ReadonlyCardTitle").text);
                Assert.AreEqual(1,body.GetComponentInChildren<CardAttackPropertyIcons>().VisibleCount);Assert.AreEqual(new Vector2(48,48),((RectTransform)body.GetComponentInChildren<CardAttackPropertyIcons>().transform.GetChild(0)).sizeDelta);Assert.IsFalse(body.GetComponentInChildren<Image>().raycastTarget);
                Assert.Greater(dialog.Scroll.content.rect.height,dialog.Scroll.viewport.rect.height);dialog.Scroll.verticalNormalizedPosition=.2f;dialog.RefreshLayout();Assert.AreEqual(.2f,dialog.Scroll.verticalNormalizedPosition,.001f);Assert.AreEqual("\n\n"+expected,body.text);
                if(natural){Assert.AreEqual(1f,body.lineSpacing);using(var glyphs=new TextGenerator()){glyphs.Populate("分類を確認\n属性を確認\n前方への攻撃",body.GetGenerationSettings(new Vector2(1500,300)));Assert.AreEqual(3,glyphs.lineCount);var boxes=new List<Rect>();var verts=glyphs.verts;for(int i=0;i+3<verts.Count;i+=4){var quad=verts.Skip(i).Take(4).Select(v=>v.position).ToArray();var box=Rect.MinMaxRect(quad.Min(v=>v.x),quad.Min(v=>v.y),quad.Max(v=>v.x),quad.Max(v=>v.y));if(box.width>.01f&&box.height>.01f)boxes.Add(box);}var rows=new List<List<Rect>>();foreach(var box in boxes.OrderByDescending(b=>b.center.y)){if(rows.Count==0||rows.Last()[0].center.y-box.center.y>body.fontSize*.5f)rows.Add(new List<Rect>());rows.Last().Add(box);}Assert.AreEqual(3,rows.Count);for(int i=1;i<rows.Count;i++)Assert.Greater(rows[i-1].Min(b=>b.yMin)-rows[i].Max(b=>b.yMax),.1f,"全文の実グリフを行間で接触させない");}}
                Assert.AreEqual(Mixed,card.Name);Assert.AreEqual("same-id",card.Id);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920)] [TestCase(1440)]
        public void 図鑑レシピ506は長い混在名と全文の原文を保ち戻りfocusと未入手の秘匿を維持する(int width)
        {
            var root=new GameObject("Collection506",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,1080);var v=View(root);int calls=0;
            try{string name=string.Concat(Enumerable.Repeat(Mixed,20));var card=Card(name);var row=(CollectionRecipeRow)System.Activator.CreateInstance(typeof(CollectionRecipeRow),BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{"公開済み：素材かな → "+name,card,CollectionDisplay.PerformanceText(card)},null);
                v.RenderCollection(new[]{name,"？？？　未入手"},new[]{row},false,null,()=>calls++,()=>calls++,cardDetails:new[]{card,null});Button B(string n)=>root.GetComponentsInChildren<Button>().Single(b=>b.name==n);Text T(string n)=>root.GetComponentsInChildren<Text>().Single(t=>t.name==n);
                Assert.AreEqual("カード図鑑",T("CollectionTitle").text);Assert.AreEqual(name,T("CollectionRow_0").text);Assert.IsFalse(root.GetComponentsInChildren<Button>().Any(b=>b.name=="CollectionCardDetails_1"));B("CollectionCardDetails_0").onClick.Invoke();Canvas.ForceUpdateCanvases();var dialog=root.GetComponentInChildren<Olca.Presentation.Management.ReadOnlyDetailsDialog>();dialog.RefreshLayout();StringAssert.EndsWith(CollectionDisplay.PerformanceText(card),T("ReadonlyCardPerformance").text);Assert.Greater(dialog.Scroll.content.rect.height,dialog.Scroll.viewport.rect.height);dialog.Scroll.verticalNormalizedPosition=0;B("CloseReadonlyCardDetails").onClick.Invoke();Assert.IsFalse(v.HasMenuModal);Assert.AreEqual("CollectionCardDetails_0",((Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v)).FocusName);
                B("RecipeCollectionTab").onClick.Invoke();B("RecipeDetails_0").onClick.Invoke();Assert.AreEqual("融合結果の性能",T("RecipeDetailsTitle").text);Assert.AreEqual(CollectionDisplay.PerformanceText(card),T("RecipePerformance").text);B("CloseRecipeDetails").onClick.Invoke();Assert.IsNotNull(root.transform.Find("CardCollectionContents"));Assert.AreEqual(name,card.Name);Assert.AreEqual(0,calls);
            }finally{Dispose(root,v);}
        }
        [TestCase(1920,false)] [TestCase(1440,false)] [TestCase(1920,true)] [TestCase(1440,true)]
        public void 訪問ショップ506は商品と不足残高と保存待ちの再表示でも原文と無効状態を保つ(int width,bool shop)
        {
            var root=new GameObject("Visit506",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,1080);var v=View(root);int calls=0;
            try{var card=Card("回復の剣かな Latin");var options=new[]{new DungeonVisitOption("same",3,card),new DungeonVisitOption("heal",2,heal:25)};void Render(bool blocked,long balance)=>v.RenderDungeonVisit("訪問・取引を確認",options.Select(x=>x.Label).ToArray(),new[]{true,false},0,blocked,!blocked&&balance>=3,_=>calls++,()=>calls++,()=>calls++,()=>calls++,()=>calls++,details:options,purchased:new[]{false,false},balance:balance,shop:shop);Text T(string n)=>root.GetComponentsInChildren<Text>().Single(t=>t.name==n);Button B(string n)=>root.GetComponentsInChildren<Button>().Single(t=>t.name==n);
                Render(false,0);Canvas.ForceUpdateCanvases();Assert.AreEqual("訪問・取引を確認",T("VisitTitle").text);Assert.AreEqual(card.Name,T("VisitOption_0Label").text);Assert.IsFalse(B("ConfirmVisit").interactable);Assert.IsFalse(B("VisitOption_1").interactable);if(shop){StringAssert.Contains("不足",T("VisitPurchaseBalance").text);StringAssert.Contains("商品選択",T("VisitOperationGuide").text);}Render(false,4);Assert.IsTrue(B("ConfirmVisit").interactable);Render(true,4);Assert.IsFalse(B("ConfirmVisit").interactable);StringAssert.Contains("保存",T("VisitHelp").text);if(shop)StringAssert.Contains("保存待ち",T("VisitOperationGuide").text);Assert.AreEqual("same",options[0].Id);Assert.AreEqual(3,options[0].Price);Assert.AreEqual(0,calls);
            }finally{Dispose(root,v);}
        }
        [TestCase(1920)] [TestCase(1440)]
        public void 訪問削除506はカード名と履歴の案内だけを自然表示し削除や支払を行わない(int width)
        {
            var root=new GameObject("Removal506",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,1080);var v=View(root);int calls=0;
            try{var card=Card(Mixed);v.RenderVisitRemoval("削除対象を選ぶ",new[]{card.Name},new[]{false},1,3,false,false,_=>calls++,()=>calls++,()=>calls++,()=>calls++,cards:new[]{card},obtained:new[]{true});Assert.AreEqual(card.Name,root.GetComponentsInChildren<Text>().Single(t=>t.name=="RemovalCard_0Label").text);StringAssert.Contains("履歴は保持",root.GetComponentsInChildren<Text>().Single(t=>t.name=="RemovalOrigin_0").text);Assert.IsFalse(root.GetComponentsInChildren<Button>().Single(b=>b.name=="ConfirmVisitRemoval").interactable);Assert.AreEqual(0,calls);
            }finally{Dispose(root,v);}
        }
        [TestCase(1920)] [TestCase(1440)]
        public void 長い混在短縮名506は原文の文字要素を壊さず全文と戻りfocusを維持する(int width)
        {
            var root=new GameObject("MixedName506",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,1080);var v=View(root);int calls=0;
            try{string name=string.Concat(Enumerable.Repeat(Mixed,30));v.RenderStyleSelection(new[]{name},new[]{true},0,_=>calls++,()=>calls++,()=>calls++,false,null,()=>calls++,current:0);var method=typeof(ClearReturnView).GetMethod("ManagementShortName",BindingFlags.Instance|BindingFlags.NonPublic);var elements=System.Globalization.StringInfo.ParseCombiningCharacters(name);Assert.AreEqual(name.Substring(0,elements[18])+"…",method.Invoke(v,new object[]{name,18}));var b=root.GetComponentsInChildren<Button>().Single(x=>x.name=="StyleSelectionSummaryDetails");b.onClick.Invoke();var text=root.GetComponentsInChildren<Text>().Single(x=>x.name=="ReadonlyCardPerformance");StringAssert.Contains(name,text.text);root.GetComponentsInChildren<Button>().Single(x=>x.name=="CloseReadonlyCardDetails").onClick.Invoke();Assert.IsFalse(v.HasMenuModal);Assert.AreEqual("StyleSelectionSummaryDetails",((Olca.Unity.MenuPadScope)typeof(ClearReturnView).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(v)).FocusName);Assert.AreEqual(0,calls);
            }finally{Dispose(root,v);}
        }
    }
}

namespace Olca.Tests
{
    public sealed class ManagementJapanese507Tests
    {
        [TestCase(true)] [TestCase(false)]
        public void 進行確認507は漢字の実グリフを行間で接触させず共有factoryを変えない(bool title)
        {
            var root=new GameObject("Progress507",typeof(RectTransform));var factory=new Olca.Presentation.Management.GameplayPanelFactory(root.transform,Resources.Load<Font>("OlcaUI/MenuText"),_=>{});var panel=new GameObject("Dialog",typeof(RectTransform),typeof(Image));panel.transform.SetParent(root.transform,false);var dialog=panel.AddComponent<Olca.Presentation.Management.ProgressActionDialog>();
            try{dialog.Initialize(factory);if(title)dialog.ConfigureTitlePresentation(factory);else dialog.ConfigureProgressPresentation(factory);var text=dialog.Message;Assert.AreEqual("LINESeedJP-Bold",text.font.name);Assert.AreEqual(1f,text.lineSpacing);using(var g=new TextGenerator()){g.Populate("進行を初期化\n所持カードを確認\n操作設定を保持",text.GetGenerationSettings(new Vector2(1300,430)));Assert.AreEqual(3,g.lineCount);var rows=new List<List<Rect>>();var boxes=new List<Rect>();for(int i=0;i+3<g.verts.Count;i+=4){var q=g.verts.Skip(i).Take(4).Select(v=>v.position).ToArray();var b=Rect.MinMaxRect(q.Min(v=>v.x),q.Min(v=>v.y),q.Max(v=>v.x),q.Max(v=>v.y));if(b.width>.01f&&b.height>.01f)boxes.Add(b);}foreach(var b in boxes.OrderByDescending(b=>b.center.y)){if(rows.Count==0||rows.Last()[0].center.y-b.center.y>text.fontSize*.5f)rows.Add(new List<Rect>());rows.Last().Add(b);}Assert.AreEqual(3,rows.Count);for(int i=1;i<3;i++)Assert.Greater(rows[i-1].Min(b=>b.yMin)-rows[i].Max(b=>b.yMax),.1f);}
                var legacy=factory.Label("OtherLabel",root.transform,Vector2.zero,Vector2.zero,new Vector2(100,100));Assert.AreSame(factory.Font,legacy.font);
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1920,true)] [TestCase(1440,true)] [TestCase(1920,false)] [TestCase(1440,false)]
        public void 保存デッキ507は原文と使用中を保持し切れる名前だけ全文から読める(int width,bool exploration)
        {
            var root=new GameObject("Saved507",typeof(RectTransform));((RectTransform)root.transform).sizeDelta=new Vector2(width,1080);var v=root.AddComponent<ClearReturnView>();v.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),_=>{},()=>{},()=>{},()=>{});int calls=0;
            try{
                if(exploration)v.ConfigureExplorationDeckLibrary();string name=new string('ヴ',16);bool accepted=v.CanUseDeckName(name);Assert.IsTrue(accepted,"既存の16文字要素・680計測で受理される名前");var p=new ClearReturnProfile{SavedDecks=new[]{new SavedDepartureDeck{Id="same",Name=name}},EquippedDeckId="same"};
                v.RenderSavedDeckMenu(p,null,false,()=>calls++,_=>calls++,_=>calls++,_=>calls++,_=>calls++,()=>calls++,()=>calls++);Canvas.ForceUpdateCanvases();
                var row=root.GetComponentsInChildren<Text>().Single(t=>t.name=="SavedDeckRow_same");StringAssert.Contains(name,row.text);StringAssert.Contains(exploration?"使用中":"装備中",row.text);Assert.AreEqual("LINESeedJP-Bold",row.font.name);Assert.AreEqual(accepted,v.CanUseDeckName(name));
                using(var generator=new TextGenerator()){var settings=row.GetGenerationSettings(row.rectTransform.rect.size);generator.Populate(row.text,settings);if(generator.characterCountVisible<row.text.Length){var details=root.GetComponentsInChildren<Button>().Single(b=>b.name=="SavedDeckName_sameDetails");details.onClick.Invoke();var scroll=root.GetComponentInChildren<ScrollRect>();StringAssert.Contains(name,scroll.content.GetComponent<Text>().text);root.GetComponentsInChildren<Button>().Single(b=>b.name=="CloseReadonlyCardDetails").onClick.Invoke();Assert.IsFalse(v.HasMenuModal);}}
                Assert.AreEqual(name,p.SavedDecks[0].Name);Assert.AreEqual("same",p.EquippedDeckId);Assert.AreEqual(0,calls);
            }finally{typeof(ClearReturnView).GetMethod("OnDestroy",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(v,null);Object.DestroyImmediate(root);}
        }
        [Test] public void タイトル507の操作案内は割当キーを保ち確認と取消を漢字で表示する()
        {
            var bindings=new Dictionary<(string,string,string),string>{{("gamepad","menu","Decide"),"North"},{("gamepad","menu","Cancel"),"West"}};var profile=new InputBindingProfile(bindings,bindings.Keys);
            string guide=Olca.Presentation.Management.BootstrapTitleView.InputGuideText(profile,true);StringAssert.Contains("確認画面で",guide);StringAssert.Contains(Olca.Unity.UnityInputProvider.GamepadBindingLabel("North"),guide);StringAssert.Contains(Olca.Unity.UnityInputProvider.GamepadBindingLabel("West"),guide);StringAssert.Contains("Esc : 取消",Olca.Presentation.Management.BootstrapTitleView.InputGuideText(profile,false,true));StringAssert.DoesNotContain("取消",Olca.Presentation.Management.BootstrapTitleView.InputGuideText(profile,true,true,false));
        }
    }
}

namespace Olca.Tests
{
    public sealed class CustomTap512Tests
    {
        private const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic;
        private static GameObject Fixture(out Olca.Presentation.Battle.BattleView battle,out Olca.Presentation.Battle.CombatStatusIconStrip strip)
        {
            var root=new GameObject("CustomTap512",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            battle=root.AddComponent<Olca.Presentation.Battle.BattleView>();
            var hp=new GameObject("HP",typeof(RectTransform),typeof(Text));hp.transform.SetParent(root.transform,false);var text=hp.GetComponent<Text>();text.rectTransform.anchoredPosition=new Vector2(-200,130);text.rectTransform.sizeDelta=new Vector2(100,40);typeof(Olca.Presentation.Battle.BattleView).GetField("playerHpText",F).SetValue(battle,text);
            var icons=new GameObject("Icons",typeof(RectTransform));icons.transform.SetParent(root.transform,false);var rect=(RectTransform)icons.transform;rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(20,80);strip=icons.AddComponent<Olca.Presentation.Battle.CombatStatusIconStrip>();strip.Configure(4);typeof(Olca.Presentation.Battle.BattleView).GetField("statusIcons",F).SetValue(battle,strip);return root;
        }
        [TestCase(2,24,-24,true)] [TestCase(2,78,-24,true)] [TestCase(2,51,-24,false)]
        [TestCase(5,24,-78,true)] [TestCase(5,78,-78,false)] [TestCase(0,24,-24,false)]
        public void Custom512の詳細対象は表示アイコンだけで間隔と空セルを含めない(int count,float x,float y,bool expected)
        {
            var root=Fixture(out var battle,out var strip);
            try{strip.Show(Enumerable.Range(0,count).Select(n=>new Olca.Presentation.Battle.CombatIconEntry("entry"+n,Olca.Presentation.Battle.CombatIconId.Guard)).ToArray());Canvas.ForceUpdateCanvases();var point=RectTransformUtility.WorldToScreenPoint(null,strip.transform.TransformPoint(new Vector3(x,y,0)));Assert.AreEqual(expected,(bool)typeof(Olca.Presentation.Battle.BattleView).GetMethod("ContainsPlayerStatusPoint",F).Invoke(battle,new object[]{point}));}
            finally{Object.DestroyImmediate(root);}
        }
        [TestCase(false,false,false)] [TestCase(true,false,false)] [TestCase(false,true,false)] [TestCase(true,true,false)] [TestCase(true,true,true)]
        public void Custom536はパネル内タップ後のドラッグ座標へタップを転用しない(bool sameUpdate,bool outsideTap,bool reset)
        {
            var root=Fixture(out var battle,out var strip);var previous=UnityEngine.EventSystems.EventSystem.current;var events=new GameObject("Tap536Events",typeof(Olca.Tests.Application.BattleSessionControllerTests.TouchTestEventSystem));var es=events.GetComponent<Olca.Tests.Application.BattleSessionControllerTests.TouchTestEventSystem>();es.Register();UnityEngine.EventSystems.EventSystem.current=es;
            var manager=typeof(UnityEngine.InputSystem.InputSystem).GetField("s_Manager",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);var mode=manager.GetType().GetProperty("runPlayerUpdatesInEditMode");var oldMode=mode.GetValue(manager);mode.SetValue(manager,true);var touch=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Touchscreen>();
            try{
                var panel=new GameObject("BgCustom",typeof(RectTransform));panel.transform.SetParent(root.transform,false);var rect=(RectTransform)panel.transform;rect.anchoredPosition=new Vector2(-150,0);rect.sizeDelta=new Vector2(100,100);var view=panel.AddComponent<CustomScreenView>();var model=new CustomScreenSystem(new Deck(new List<Card>()));model.Open(new Card[0],new MockRandomProvider(0));typeof(CustomScreenView).GetField("customScreen",F).SetValue(view,model);typeof(CustomScreenView).GetMethod("OnEnable",F).Invoke(view,null);Canvas.ForceUpdateCanvases();
                var inside=RectTransformUtility.WorldToScreenPoint(null,rect.position);var outside=new Vector2(Screen.width-30,Screen.height*.5f);var tapPoint=outsideTap?outside:inside;var dragStart=outsideTap?inside:outside;var dragEnd=dragStart+Vector2.up*(outsideTap?40:100);Assert.IsTrue(RectTransformUtility.RectangleContainsScreenPoint(rect,inside));Assert.IsFalse(RectTransformUtility.RectangleContainsScreenPoint(rect,outside));Assert.AreEqual(outsideTap,RectTransformUtility.RectangleContainsScreenPoint(rect,dragEnd));Assert.IsFalse((bool)typeof(Olca.Presentation.Battle.BattleView).GetMethod("ContainsPlayerStatusPoint",F).Invoke(battle,new object[]{outside}));Assert.IsFalse((bool)typeof(Olca.Presentation.Battle.BattleView).GetMethod("ContainsPlayerStatusPoint",F).Invoke(battle,new object[]{dragEnd}));
                void Send(int id,UnityEngine.InputSystem.TouchPhase phase,Vector2 point){UnityEngine.InputSystem.InputSystem.QueueStateEvent(touch,new UnityEngine.InputSystem.LowLevel.TouchState{touchId=id,phase=phase,position=point});}
                void UpdateInput(){typeof(UnityEngine.InputSystem.InputSystem).GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(UnityEngine.InputSystem.LowLevel.InputUpdateType)},null).Invoke(null,new object[]{UnityEngine.InputSystem.LowLevel.InputUpdateType.Dynamic});}
                bool Handle()=>(bool)typeof(CustomScreenView).GetMethod("HandleCustomTap",F).Invoke(view,null);
                Assert.IsFalse(Handle(),"通常Updateと同様に初回イベント前からtapフラグを追跡する");
                Send(1,UnityEngine.InputSystem.TouchPhase.Began,tapPoint);Send(1,UnityEngine.InputSystem.TouchPhase.Ended,tapPoint);if(!sameUpdate){UpdateInput();Assert.AreEqual(outsideTap,Handle(),"最初のタップ自身の座標で処理する");}
                Send(2,UnityEngine.InputSystem.TouchPhase.Began,dragStart);Send(2,UnityEngine.InputSystem.TouchPhase.Moved,dragEnd);Send(2,UnityEngine.InputSystem.TouchPhase.Ended,dragEnd);UpdateInput();Assert.AreEqual(UnityEngine.InputSystem.TouchPhase.Ended,touch.primaryTouch.phase.ReadValue());if(reset){typeof(CustomScreenView).GetMethod("OnDisable",F).Invoke(view,null);typeof(CustomScreenView).GetMethod("OnEnable",F).Invoke(view,null);}
                Assert.AreEqual(sameUpdate&&outsideTap&&!reset,Handle(),"先のタップを後続ドラッグの座標として扱わない");Assert.AreEqual(outsideTap&&!reset,view.IsCustomPresentationHidden);Assert.IsFalse(Handle(),"処理済みタップを再演しない");Assert.IsTrue(model.IsOpen);
            }finally{var activeView=root.GetComponentInChildren<CustomScreenView>(true);if(activeView!=null)typeof(CustomScreenView).GetMethod("OnDisable",F).Invoke(activeView,null);UnityEngine.InputSystem.InputSystem.RemoveDevice(touch);mode.SetValue(manager,oldMode);es.Unregister();if(previous!=null)UnityEngine.EventSystems.EventSystem.current=previous;Object.DestroyImmediate(events);Object.DestroyImmediate(root);}
        }
        [TestCase(false,false)] [TestCase(true,false)] [TestCase(false,true)] [TestCase(true,true)]
        public void Custom512の短いタッチはEndedだけを受理しCanceledを捨てる(bool hp,bool canceled)
        {
            var root=Fixture(out var battle,out var strip);var previous=UnityEngine.EventSystems.EventSystem.current;var events=new GameObject("TapEvents",typeof(Olca.Tests.Application.BattleSessionControllerTests.TouchTestEventSystem));var eventSystem=events.GetComponent<Olca.Tests.Application.BattleSessionControllerTests.TouchTestEventSystem>();eventSystem.Register();UnityEngine.EventSystems.EventSystem.current=eventSystem;var manager=typeof(UnityEngine.InputSystem.InputSystem).GetField("s_Manager",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);var mode=manager.GetType().GetProperty("runPlayerUpdatesInEditMode");var previousMode=mode.GetValue(manager);mode.SetValue(manager,true);var touch=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Touchscreen>();
            try{var panel=new GameObject("BgCustom",typeof(RectTransform));panel.transform.SetParent(root.transform,false);var rect=(RectTransform)panel.transform;rect.anchoredPosition=new Vector2(-150,0);rect.sizeDelta=new Vector2(100,100);var view=panel.AddComponent<CustomScreenView>();var model=new CustomScreenSystem(new Deck(new List<Card>()));model.Open(new Card[0],new MockRandomProvider(0));typeof(CustomScreenView).GetField("customScreen",F).SetValue(view,model);typeof(CustomScreenView).GetMethod("OnEnable",F).Invoke(view,null);Canvas.ForceUpdateCanvases();var point=hp?RectTransformUtility.WorldToScreenPoint(null,root.transform.Find("HP").position):new Vector2(Screen.width-30,Screen.height/2);
                _=touch.primaryTouch.tap.wasPressedThisFrame; // InputSystemの瞬間tapフラグを先に追跡する陽性対照。
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(touch,new UnityEngine.InputSystem.LowLevel.TouchState{touchId=1,phase=UnityEngine.InputSystem.TouchPhase.Began,position=point});typeof(UnityEngine.InputSystem.InputSystem).GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(UnityEngine.InputSystem.LowLevel.InputUpdateType)},null).Invoke(null,new object[]{UnityEngine.InputSystem.LowLevel.InputUpdateType.Dynamic});Assert.IsFalse((bool)typeof(CustomScreenView).GetMethod("HandleCustomTap",F).Invoke(view,null),"Beganでは実行せず、生タップ経路で初回フラグ追跡を開始する");UnityEngine.InputSystem.InputSystem.QueueStateEvent(touch,new UnityEngine.InputSystem.LowLevel.TouchState{touchId=1,phase=canceled?UnityEngine.InputSystem.TouchPhase.Canceled:UnityEngine.InputSystem.TouchPhase.Ended,position=point});typeof(UnityEngine.InputSystem.InputSystem).GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(UnityEngine.InputSystem.LowLevel.InputUpdateType)},null).Invoke(null,new object[]{UnityEngine.InputSystem.LowLevel.InputUpdateType.Dynamic});Assert.IsTrue(touch.primaryTouch.tap.wasPressedThisFrame,"終了/取消ともInputSystemの短いtapフラグが立つ陽性対照");bool handled=(bool)typeof(CustomScreenView).GetMethod("HandleCustomTap",F).Invoke(view,null);Assert.AreEqual(!canceled,handled);Assert.AreEqual(!hp&&!canceled,view.IsCustomPresentationHidden);Assert.IsTrue(model.IsOpen);
            }finally{var activeView=root.GetComponentInChildren<CustomScreenView>(true);if(activeView!=null)typeof(CustomScreenView).GetMethod("OnDisable",F).Invoke(activeView,null);UnityEngine.InputSystem.InputSystem.RemoveDevice(touch);mode.SetValue(manager,previousMode);eventSystem.Unregister();if(previous!=null)UnityEngine.EventSystems.EventSystem.current=previous;Object.DestroyImmediate(events);Object.DestroyImmediate(root);}
        }
    }
}
