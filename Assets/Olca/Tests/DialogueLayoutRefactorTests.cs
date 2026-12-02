using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Olca.Core.Domain;
using Olca.Presentation.Field;

namespace Olca.Tests
{
    public class DialogueLayoutRefactorTests
    {
        private static void WithDialogue(System.Action<DialogueView,GameObject> action)
        {
            var root=new GameObject("DialogueReveal",typeof(RectTransform),typeof(Canvas));DialogueView view=null;
            try{root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;var panel=new GameObject("DialoguePanel",typeof(RectTransform));panel.transform.SetParent(root.transform,false);view=panel.AddComponent<DialogueView>();view.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),()=>{});action(view,panel);}
            finally{if(view!=null)typeof(DialogueView).GetMethod("OnDestroy",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(view,null);Object.DestroyImmediate(root);}
        }
        [TestCase(DialogueTextSpeed.Slow,4)][TestCase(DialogueTextSpeed.Normal,2)][TestCase(DialogueTextSpeed.Fast,1)]
        public void 会話の原文は元の速度で進み表示済み文字を置換しない(DialogueTextSpeed speed,int interval)
        {
            WithDialogue((view,panel)=>{
                const string source="選択したカードを確定します。";var session=new DialogueSession(new DialogueScript("reveal",new[]{new DialogueLine(source)}),speed);view.Bind(session);var body=panel.GetComponentsInChildren<Text>().Single(x=>x.name=="DialogueText");var font=body.font;string previous="",full=source;int count=System.Globalization.StringInfo.ParseCombiningCharacters(source).Length;
                for(int frame=0;frame<=count*interval;frame++){
                    if(frame>0)session.AdvanceFrame();view.Refresh();Assert.AreEqual(frame/interval,session.VisibleElements);Assert.AreEqual(session.VisibleText,body.text);Assert.IsTrue(body.text.StartsWith(previous),"表示済み本文を書き換えない");Assert.IsTrue(full.StartsWith(body.text));Assert.AreSame(font,body.font);
                    if(frame==interval)Assert.AreEqual("選",body.text);if(frame==2*interval)Assert.AreEqual("選択",body.text);previous=body.text;
                }
                Assert.AreEqual(full,body.text);Assert.AreEqual(source,session.VisibleText);Assert.IsTrue(session.TextComplete);Assert.AreEqual(0,session.Index);
            });
        }
        [TestCase("全ての選択を確定します。")][TestCase("一つ前のカードを選択します。")][TestCase("支払いを確認します。")][TestCase("あ\u3099😀選択したカード\nABC 123")]
        public void 会話の漢字とかな結合文字は原文の接頭辞だけを表示する(string source)
        {
            WithDialogue((view,panel)=>{var session=new DialogueSession(new DialogueScript("context",new[]{new DialogueLine(source)}),DialogueTextSpeed.Fast);view.Bind(session);var body=panel.GetComponentsInChildren<Text>().Single(x=>x.name=="DialogueText");string full=source,previous="";
                for(int n=0;n<System.Globalization.StringInfo.ParseCombiningCharacters(source).Length;n++){session.AdvanceFrame();view.Refresh();Assert.IsTrue(body.text.StartsWith(previous));Assert.IsTrue(full.StartsWith(body.text));Assert.IsFalse(body.text.Length>0&&char.IsHighSurrogate(body.text[body.text.Length-1]));previous=body.text;}
                Assert.AreEqual(full,body.text);Assert.AreEqual(source,session.VisibleText);
            });
        }
        [Test] public void 会話の最初の決定は全文表示し次の決定で進みログとInstantは従来の全文を保つ()
        {
            WithDialogue((view,panel)=>{const string source="選択したカードを確定します。";var script=new DialogueScript("decide",new[]{new DialogueLine(source,"A"),new DialogueLine("全ての説明です。","B")});var session=new DialogueSession(script,DialogueTextSpeed.Slow);view.Bind(session);for(int n=0;n<4;n++)session.AdvanceFrame();view.Refresh();var body=panel.GetComponentsInChildren<Text>().Single(x=>x.name=="DialogueText");
                panel.GetComponentsInChildren<Button>().Single(x=>x.name=="DialogueNext").onClick.Invoke();view.Refresh();Assert.AreEqual(0,session.Index);Assert.AreEqual(source,body.text);Assert.AreEqual("A\n"+source,session.Backlog.Single());
                panel.GetComponentsInChildren<Button>().Single(x=>x.name=="DialogueNext").onClick.Invoke();view.Refresh();Assert.AreEqual(1,session.Index);Assert.AreEqual("",body.text);
                session=new DialogueSession(script,DialogueTextSpeed.Instant);view.Bind(session);Assert.AreEqual(source,body.text);Assert.AreEqual("A\n"+source,session.Backlog.Single());
            });
        }
        [Test] public void 会話の早送りと同文の再Bindも原文の文字数で進みポーズ復帰で本文を変えない()
        {
            WithDialogue((view,panel)=>{const string source="選択したカードを確定します。";var script=new DialogueScript("rebind",new[]{new DialogueLine(source)});var session=new DialogueSession(script,DialogueTextSpeed.Slow);view.Bind(session);session.ToggleFastForward();session.AdvanceFrame();view.Refresh();Assert.AreEqual(4,session.VisibleElements);var body=panel.GetComponentsInChildren<Text>().Single(x=>x.name=="DialogueText");Assert.AreEqual("選択した",body.text);string before=body.text;view.SetPresentationPaused(true);view.SetPresentationPaused(false);Assert.AreEqual(before,body.text);
                session=new DialogueSession(script,DialogueTextSpeed.Slow);view.Bind(session);Assert.AreEqual("",body.text);for(int n=0;n<4;n++)session.AdvanceFrame();view.Refresh();Assert.AreEqual("選",body.text);Assert.AreEqual(1,session.VisibleElements);
            });
        }
        [TestCase(false,false)][TestCase(false,true)][TestCase(true,false)][TestCase(true,true)]
        public void 次の発言と別会話は同じ本文でも先頭から表示し慣性を持ち越さない(bool rebind,bool sameText)
        {
            var root=new GameObject("DialogueScrollReset",typeof(RectTransform),typeof(Canvas));DialogueView view=null;
            try{
                root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;var panel=new GameObject("DialoguePanel",typeof(RectTransform));panel.transform.SetParent(root.transform,false);view=panel.AddComponent<DialogueView>();view.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),()=>{});
                string first=string.Concat(Enumerable.Repeat("選択したカードを確定します。",300)),second=sameText?first:string.Concat(Enumerable.Repeat("次の説明を最初から読みます。",300));var session=new DialogueSession(new DialogueScript("scroll-reset",new[]{new DialogueLine(first,"A"),new DialogueLine(second,"B")}),DialogueTextSpeed.Instant);view.Bind(session);Canvas.ForceUpdateCanvases();var scroll=panel.GetComponentsInChildren<ScrollRect>(true).Single();Assert.Greater(scroll.content.rect.height,scroll.viewport.rect.height);scroll.verticalNormalizedPosition=.2f;scroll.velocity=new Vector2(0,100);Assert.That(scroll.verticalNormalizedPosition,Is.EqualTo(.2f).Within(.001f));
                if(rebind){session=new DialogueSession(new DialogueScript("other-dialogue",new[]{new DialogueLine(second,"C")}),DialogueTextSpeed.Instant);view.Bind(session);}else{panel.GetComponentsInChildren<Button>(true).Single(b=>b.name=="DialogueNext").onClick.Invoke();Assert.AreEqual(1,session.Index);view.Refresh();}
                Canvas.ForceUpdateCanvases();Assert.That(scroll.verticalNormalizedPosition,Is.EqualTo(1).Within(.001f));Assert.AreEqual(Vector2.zero,scroll.velocity);long version=session.Version;int index=session.Index;view.Refresh();Assert.AreEqual(version,session.Version);Assert.AreEqual(index,session.Index);
            }finally{if(view!=null)typeof(DialogueView).GetMethod("OnDestroy",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(view,null);Object.DestroyImmediate(root);}
        }
        [Test] public void 同じ発言の表示更新とポーズ復帰は読んでいた位置を保つ()
        {
            var root=new GameObject("DialogueScrollPreserve",typeof(RectTransform),typeof(Canvas));DialogueView view=null;
            try{
                root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;var panel=new GameObject("DialoguePanel",typeof(RectTransform));panel.transform.SetParent(root.transform,false);view=panel.AddComponent<DialogueView>();view.Initialize(UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf"),()=>{});var session=new DialogueSession(new DialogueScript("scroll-preserve",new[]{new DialogueLine(string.Concat(Enumerable.Repeat("選択したカードを確定します。",300)),"A")}),DialogueTextSpeed.Instant);view.Bind(session);Canvas.ForceUpdateCanvases();var scroll=panel.GetComponentInChildren<ScrollRect>();scroll.verticalNormalizedPosition=.2f;session.ToggleFastForward();view.Refresh();Canvas.ForceUpdateCanvases();Assert.That(scroll.verticalNormalizedPosition,Is.EqualTo(.2f).Within(.001f));view.SetPresentationPaused(true);view.SetPresentationPaused(false);Canvas.ForceUpdateCanvases();Assert.That(scroll.verticalNormalizedPosition,Is.EqualTo(.2f).Within(.001f));
            }finally{if(view!=null)typeof(DialogueView).GetMethod("OnDestroy",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(view,null);Object.DestroyImmediate(root);}
        }
        [TestCase(false)] [TestCase(true)]
        public void 会話とバックログは原文の最終本文でスクロール高を測る(bool backlog)
        {
            var root = new GameObject("DialogueLayoutTest", typeof(RectTransform), typeof(Canvas));
            DialogueView view = null;
            try
            {
                root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var panel = new GameObject("DialoguePanel", typeof(RectTransform));
                panel.transform.SetParent(root.transform, false);
                view = panel.AddComponent<DialogueView>();
                var font = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/JikiTourai.ttf");
                view.Initialize(font, () => { });
                var source = string.Concat(Enumerable.Repeat("選択したカードを確定します。", 300));
                var session = new DialogueSession(new DialogueScript("fixture-layout", new[] { new DialogueLine(source, "テスト") }), DialogueTextSpeed.Instant);
                if (backlog) Assert.IsTrue(session.ToggleBacklog());
                view.Bind(session);
                Canvas.ForceUpdateCanvases();
                var body = panel.GetComponentsInChildren<Text>().Single(v => v.name == "DialogueText");
                Assert.AreSame(Resources.Load<Font>("OlcaUI/LINESeedJP-Bold"), body.font);
                StringAssert.Contains("選択", body.text);
                StringAssert.Contains("したカードを", body.text);
                Assert.Greater(body.preferredHeight, 420);
                Assert.GreaterOrEqual(body.rectTransform.rect.height, body.preferredHeight + 19);
                long version = session.Version;
                var height = body.rectTransform.rect.height;
                view.Refresh();
                Canvas.ForceUpdateCanvases();
                Assert.AreEqual(version, session.Version);
                Assert.AreEqual(height, body.rectTransform.rect.height);
                Assert.GreaterOrEqual(body.rectTransform.rect.height, body.preferredHeight + 19);
            }
            finally
            {
                if (view != null) typeof(DialogueView).GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, null);
                Object.DestroyImmediate(root);
            }
        }
    }
}
namespace Olca.Tests
{
    public sealed class DialogueJapanese507Tests
    {
        private sealed class Fixture:System.IDisposable
        {
            public readonly GameObject Root,Panel;private readonly GameObject events;private readonly GameObject previous;
            private readonly Olca.Unity.ResourceManager resources=new Olca.Unity.ResourceManager();
            public readonly Olca.Presentation.Management.DialogManager Dialogs;public readonly Olca.Presentation.Management.ViewManager Views;
            public readonly DialogueView View;public readonly DialogueSession Session;public int Frame=1;
            public Fixture(DialogueScript script,int width=1920,DialogueTextSpeed speed=DialogueTextSpeed.Slow)
            {
                if(UnityEngine.EventSystems.EventSystem.current==null){events=new GameObject("Dialogue507Events",typeof(UnityEngine.EventSystems.EventSystem));typeof(UnityEngine.EventSystems.EventSystem).GetMethod("OnEnable",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(events.GetComponent<UnityEngine.EventSystems.EventSystem>(),null);UnityEngine.EventSystems.EventSystem.current=events.GetComponent<UnityEngine.EventSystems.EventSystem>();}
                previous=UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject;
                Root=new GameObject("Dialogue507",typeof(RectTransform),typeof(Canvas));Root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;((RectTransform)Root.transform).sizeDelta=new Vector2(width,1080);
                Panel=new GameObject("DialogueView",typeof(RectTransform));Panel.transform.SetParent(Root.transform,false);View=Panel.AddComponent<DialogueView>();View.Initialize(Resources.Load<Font>("OlcaUI/MenuText"),()=>{});Session=new DialogueSession(script,speed);
                Dialogs=new Olca.Presentation.Management.DialogManager(()=>Frame);Views=new Olca.Presentation.Management.ViewManager(resources,Dialogs);var layer=Views.GetLayer("dialogue");layer.Register(this,"dialogue",_=>System.Threading.Tasks.Task.FromResult(Panel),(p,c)=>View.BindManaged(Session,c,Dialogs),p=>View.HideManaged());Assert.IsTrue(layer.ShowAsync("dialogue").GetAwaiter().GetResult().Succeeded);
            }
            public Button B(string name)=>Panel.GetComponentsInChildren<Button>().Single(x=>x.name==name);
            public Text T(string name)=>Panel.GetComponentsInChildren<Text>().Single(x=>x.name==name);
            public void Tick(){Frame++;Dialogs.Tick();Session.AdvanceFrame();View.Refresh();}
            public void Dispose(){Views.Dispose();Dialogs.Dispose();resources.Dispose();if(UnityEngine.EventSystems.EventSystem.current!=null)UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(previous);Object.DestroyImmediate(Root);if(events!=null){typeof(UnityEngine.EventSystems.EventSystem).GetMethod("OnDisable",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(events.GetComponent<UnityEngine.EventSystems.EventSystem>(),null);Object.DestroyImmediate(events);}}
        }
        private static DialogueScript Plain()=>new DialogueScript("natural507",new[]{new DialogueLine("選択したカードを確定します。\nかな Latin e\u0301","案内役"),new DialogueLine("次の説明を確認します。","案内役")});
        [TestCase(1920)] [TestCase(1440)]
        public void 会話507のスキップ確認は原文で同じlayoutに出て取消で行とfocusへ戻る(int width)
        {
            using(var f=new Fixture(Plain(),width)){
                for(int i=0;i<4;i++)f.Tick();var body=f.T("DialogueText");string shown=body.text;Assert.AreEqual("選",shown);Assert.AreEqual("案内役",f.T("DialogueTitle").text);var entry=f.B("DialogueSkip");UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(entry.gameObject);int elements=f.Session.VisibleElements;entry.onClick.Invoke();f.View.Refresh();
                var popup=f.Panel.GetComponentInChildren<Olca.Presentation.Management.ConfirmationDialog>();Assert.NotNull(popup);Text T(string n)=>popup.GetComponentsInChildren<Text>().Single(x=>x.name==n);Assert.AreEqual("会話のスキップ確認",T("DialogueTitle").text);Assert.AreEqual("この会話を終了しますか？",T("DialogueText").text);Assert.AreEqual("LINESeedJP-Bold",T("DialogueText").font.name);Assert.AreEqual(new Vector2(1480,420),T("DialogueText").rectTransform.sizeDelta);Assert.AreEqual(new Vector2(0,100),T("DialogueText").rectTransform.anchoredPosition);
                var stale=popup.GetComponentsInChildren<Button>().Single(x=>x.name=="DialogueNext").onClick;f.Session.AdvanceFrame();Assert.AreEqual(elements,f.Session.VisibleElements);popup.GetComponentsInChildren<Button>().Single(x=>x.name=="DialogueHistory").onClick.Invoke();Assert.IsFalse(f.Session.SkipConfirmationOpen);Assert.AreEqual(0,f.Session.Index);Assert.AreEqual(shown,body.text);Assert.AreSame(entry.gameObject,UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject);long version=f.Session.Version;stale.Invoke();Assert.AreEqual(version,f.Session.Version);Assert.AreEqual(0,f.Dialogs.ActiveCount);
                Assert.AreEqual(Color.white,body.color);Assert.AreEqual(new Color(.025f,.075f,.105f,.98f),body.transform.parent.GetComponent<Image>().color);
            }
        }
        [TestCase(1920)] [TestCase(1440)]
        public void 会話507の原文選択肢とbacklogは分岐と読み位置を保持し分岐ありskipは不可(int width)
        {
            var source=string.Concat(Enumerable.Repeat("確認します。\nかな Latin e\u0301\n",35));var script=new DialogueScript("branch507",new[]{new DialogueLine(source,"案内役",new[]{new DialogueChoice("確認します",1),new DialogueChoice("後で選びます",2)}),new DialogueLine("次の行です。","案内役"),new DialogueLine("最後の行です。","案内役")});
            using(var f=new Fixture(script,width,DialogueTextSpeed.Instant)){
                Assert.IsTrue(f.Session.WaitingForChoice);Assert.AreEqual(source,f.T("DialogueText").text);Assert.AreEqual("確認します",f.B("DialogueChoice0").GetComponentInChildren<Text>().text);Assert.AreEqual("後で選びます",f.B("DialogueChoice1").GetComponentInChildren<Text>().text);Assert.IsFalse(f.B("DialogueSkip").interactable);f.B("DialogueSkip").onClick.Invoke();f.View.Refresh();Assert.IsFalse(f.Session.SkipConfirmationOpen);Assert.AreEqual(0,f.Dialogs.ActiveCount);
                var history=f.B("DialogueHistory");UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(history.gameObject);history.onClick.Invoke();f.View.Refresh();var backlog=f.Panel.GetComponentInChildren<Olca.Presentation.Management.DialogueBacklogDialog>();Assert.NotNull(backlog);Assert.AreEqual("案内役\n"+source,backlog.GetComponentsInChildren<Text>().Single(t=>t.name=="DialogueText").text);backlog.Scroll.verticalNormalizedPosition=.3f;backlog.RefreshLifetime();Assert.AreEqual(.3f,backlog.Scroll.verticalNormalizedPosition,.001f);backlog.GetComponentsInChildren<Button>().Single(b=>b.name=="DialogueHistory").onClick.Invoke();Assert.AreSame(history.gameObject,UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject);f.Frame++;f.Dialogs.Tick();f.B("DialogueChoice0").onClick.Invoke();f.View.Refresh();Assert.AreEqual(1,f.Session.Index);CollectionAssert.AreEqual(new[]{0},f.Session.SelectedChoices);Assert.AreEqual("次の行です。",f.T("DialogueText").text);
            }
        }
        [TestCase(DialogueTextSpeed.Slow,4)] [TestCase(DialogueTextSpeed.Normal,2)] [TestCase(DialogueTextSpeed.Fast,1)]
        public void 会話507の漢字かな改行結合文字は全論理frameで原文文字要素と一致する(DialogueTextSpeed speed,int interval)
        {
            const string text="確認します。\nかな Latin e\u0301";using(var f=new Fixture(new DialogueScript("elements507",new[]{new DialogueLine(text,"案内役")}),speed:speed)){
                int count=System.Globalization.StringInfo.ParseCombiningCharacters(text).Length;string previous="";for(int n=0;n<=count*interval;n++){if(n>0)f.Tick();var actual=f.T("DialogueText").text;Assert.AreEqual(f.Session.VisibleText,actual);Assert.AreEqual(n/interval,f.Session.VisibleElements);Assert.IsTrue(actual.StartsWith(previous));previous=actual;}Assert.AreEqual(text,previous);Assert.AreEqual("案内役\n"+text,f.Session.Backlog.Single());
            }
        }
        [Test] public void 会話507の原文スキップ確定は従来通り一回で終了する()
        {
            using(var f=new Fixture(Plain())){f.B("DialogueSkip").onClick.Invoke();f.View.Refresh();var popup=f.Panel.GetComponentInChildren<Olca.Presentation.Management.ConfirmationDialog>();var confirm=popup.GetComponentsInChildren<Button>().Single(x=>x.name=="DialogueNext").onClick;confirm.Invoke();Assert.IsFalse(f.Session.IsOpen);Assert.AreEqual(DialogueEndReason.Skipped,f.Session.EndReason);long version=f.Session.Version;confirm.Invoke();Assert.AreEqual(version,f.Session.Version);Assert.AreEqual(0,f.Dialogs.ActiveCount);}
        }
    }
}
