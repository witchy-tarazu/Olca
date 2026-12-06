using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Olca.Application.Management;
using Olca.Core.Domain;
using Olca.Core.Logic.Battle;
using Olca.Presentation.Field;
using Olca.Presentation.Management;
using Olca.Tests.Mocks;
using Olca.Unity;
namespace Olca.Tests.Application
{
    public sealed class WorldPresentationManagementTests
    {
        const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic;
        static object Get(object o,string n)=>o.GetType().GetField(n,F).GetValue(o);
        [Test] public void WorldPrefab_非active生成で内部参照と材質を供給し表示だけを返却する()
        {
            var host=new GameObject("WorldHost");var resources=new ResourceManager();var dialogs=new DialogManager(()=>Time.frameCount);var views=new ViewManager(resources,dialogs);var cameraObject=new GameObject("WorldCamera",typeof(Camera));cameraObject.SetActive(false);
            try{
                var binding=new WorldPresentationBinding(new object(),resources,views,host.transform);var field=binding.Field;var backgrounds=binding.Backgrounds;int children=field.GetComponentsInChildren<Transform>(true).Length;
                Assert.AreEqual(7,children);Assert.IsFalse(field.gameObject.activeSelf);Assert.IsNull(field.PresentationCamera);Assert.AreEqual(2,backgrounds.Length);Assert.AreEqual(1,resources.OwnedInstanceCount);Assert.AreEqual("dungeon-world",views.GetLayer("world").CurrentKey);
                foreach(var name in new[]{"playerTransform","playerSprite","playerAnimator","battleGridView","worldDamageNumberPool"}){var value=Get(field,name);Assert.NotNull(value,name);Assert.IsTrue(((Component)value).transform.IsChildOf(field.transform),name);}
                var renderers=field.GetComponentsInChildren<SpriteRenderer>(true);Assert.AreSame(resources.GetShared<Material>("OlcaSystem/WorldGround"),renderers.Single(x=>x.name=="Ground").sharedMaterial);Assert.AreSame(resources.GetShared<Material>("OlcaSystem/WorldDungeonBackground"),renderers.Single(x=>x.name=="DungeonBackground").sharedMaterial);
                var camera=cameraObject.GetComponent<Camera>();binding.ConfigureCamera(camera);Assert.AreSame(camera,field.PresentationCamera);Assert.IsTrue(backgrounds.All(x=>x.PresentationCamera==camera));
                binding.Dispose();binding.Dispose();Assert.IsNull(binding.Field);Assert.IsEmpty(binding.Backgrounds);Assert.IsNull(field.PresentationCamera);Assert.IsTrue(backgrounds.All(x=>x.PresentationCamera==null));Assert.AreEqual(0,resources.OwnedInstanceCount);Assert.AreEqual(0,views.GetLayer("world").RegisteredCount);Assert.IsTrue(field==null);
            }finally{views.Dispose();dialogs.Dispose();resources.Dispose();UnityEngine.Object.DestroyImmediate(cameraObject);UnityEngine.Object.DestroyImmediate(host);}
        }
        [Test] public void 素材resolver_未登録nullと必須拒否を区別し共有importを破棄しない()
        {
            var resources=new ResourceManager();var assets=new WorldVisualResources(resources);var material=assets.Ground;Assert.NotNull(material);Assert.AreSame(material,assets.Ground);Assert.IsNull(assets.Find<Texture2D>("OlcaSystem/does-not-exist"));Assert.Throws<InvalidOperationException>(()=>resources.GetShared<Texture2D>("OlcaSystem/does-not-exist"));resources.Dispose();Assert.IsTrue(material!=null);Assert.Throws<ObjectDisposedException>(()=>assets.Find<Texture2D>("OlcaSystem/does-not-exist"));
        }
        [Test] public void World返却_召喚と被弾購読とCamera参照を外し未初期化Viewで子を作らない()
        {
            var root=new GameObject("ReleaseWorld");var field=root.AddComponent<GameFieldView>();var battle=new BattleSystem(new PlayerCharacter(100),new List<Enemy>{new Enemy("slime","スライム",50,ElementType.None,new Olca.Core.Domain.Vector2Int(3,0))},new Deck(new List<Card>()),2f,new MockRandomProvider(0),new MockLogger());
            try{
                field.OnBattleStarted(battle,0);typeof(GameFieldView).GetMethod("BindPlayerDamage",F).Invoke(field,new object[]{battle.Player});Assert.AreSame(battle,Get(field,"currentBattle"));
                int children=field.GetComponentsInChildren<Transform>(true).Length;field.ReleasePresentation();field.ReleasePresentation();Assert.AreEqual(children,field.GetComponentsInChildren<Transform>(true).Length);foreach(string name in new[]{"currentBattle","dungeonSystem","cameraObservedDungeon","damageTrackedPlayer","fieldCamera","visualResources"})Assert.IsNull(Get(field,name),name);
                foreach(string name in new[]{"OnSummonAdded","OnBattleEnd"})Assert.IsFalse(((Delegate)Get(battle,name))?.GetInvocationList().Any(d=>ReferenceEquals(d.Target,field))??false,name);
                Assert.AreEqual(100,battle.Player.CurrentHp);Assert.AreEqual(0,battle.LogicalFrame);
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}

namespace Olca.Tests.Application
{
    public sealed class OutsideWorldProjection504Tests
    {
        private static Olca.Presentation.Exploration.OutsideWorldProjection504 Projection(Camera camera,Func<IDisposable> lease=null)
            =>new Olca.Presentation.Exploration.OutsideWorldProjection504(camera,Resources.Load<Material>("OlcaSystem/WorldDungeonBackground"),5,lease);
        private sealed class Release:IDisposable{private Action action;public Release(Action action){this.action=action;}public void Dispose(){var next=action;action=null;next?.Invoke();}}
        [Test] public void 独立区画504は親HUDだけを隠し元の透明度と操作状態を復元する()
        {
            var root=new GameObject("Outside",typeof(RectTransform));var view=root.AddComponent<Olca.Presentation.Exploration.OutsideExplorationView>();var hud=new GameObject("Hud",typeof(RectTransform),typeof(CanvasGroup));hud.transform.SetParent(root.transform,false);var group=hud.GetComponent<CanvasGroup>();group.alpha=.6f;group.interactable=false;group.blocksRaycasts=true;
            var method=view.GetType().GetMethod("SetParentHud504",BindingFlags.Instance|BindingFlags.NonPublic);
            try{method.Invoke(view,new object[]{true});Assert.AreEqual(0,group.alpha);Assert.IsFalse(group.blocksRaycasts);method.Invoke(view,new object[]{true});method.Invoke(view,new object[]{false});Assert.AreEqual(.6f,group.alpha);Assert.IsFalse(group.interactable);Assert.IsTrue(group.blocksRaycasts);}finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        [TestCase(16f/9)] [TestCase(4f/3)]
        public void 外界504はCanvas倍率でなく実カメラ投影へ足元と一worldの形状を置く(float aspect)
        {
            var cameraObject=new GameObject("WorldCamera",typeof(Camera));cameraObject.SetActive(false);cameraObject.GetComponent<Camera>().orthographic=true;var ui=new GameObject("Hud",typeof(RectTransform),typeof(Canvas),typeof(UnityEngine.UI.CanvasScaler));
            using(var world=Projection(cameraObject.GetComponent<Camera>()))try{
                var camera=cameraObject.GetComponent<Camera>();camera.orthographic=true;camera.aspect=aspect;camera.pixelRect=new Rect(0,0,640,360);
                var shape=new GameObject("OutsideEntryPlayer",typeof(RectTransform),typeof(UnityEngine.UI.Image));shape.transform.SetParent(ui.transform,false);var image=shape.GetComponent<UnityEngine.UI.Image>();var rect=image.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(0,.21f);rect.pivot=Vector2.zero;rect.sizeDelta=Vector2.one*108;
                world.Adopt(rect);world.Show();rect.anchoredPosition=new Vector2((8-12+world.ViewportWidth*.5f)*108,(3-2)*108);world.Sync(12,2);
                Assert.IsNull(image.canvas);Assert.IsFalse(rect.IsChildOf(ui.transform));Assert.AreEqual("Sprites/Default",world.Material.shader.name);Assert.AreNotSame(Resources.Load<Material>("OlcaSystem/WorldDungeonBackground"),world.Material);var renderer=rect.GetComponentInChildren<MeshRenderer>();Assert.IsTrue(renderer.enabled);Assert.AreEqual(4,renderer.GetComponent<MeshFilter>().sharedMesh.vertexCount);
                Assert.AreEqual(8,renderer.bounds.min.x,.001);Assert.AreEqual(3,renderer.bounds.min.y,.001);Assert.AreEqual(1,renderer.bounds.size.x,.001);Assert.AreEqual(1,renderer.bounds.size.y,.001);Assert.AreEqual(5,camera.orthographicSize);
                var before=renderer.bounds;ui.GetComponent<Canvas>().scaleFactor=3;ui.GetComponent<UnityEngine.UI.CanvasScaler>().referenceResolution=new Vector2(500,500);((RectTransform)ui.transform).sizeDelta=new Vector2(8000,6000);world.Sync(12,2);Assert.AreEqual(before,renderer.bounds);
                var owned=renderer.GetComponent<MeshFilter>().sharedMesh;Assert.AreNotSame(image.canvasRenderer.GetMesh(),owned);image.canvasRenderer.Clear();Assert.IsNotNull(owned);Assert.AreEqual(4,owned.vertexCount);world.Sync(12,2);Assert.AreSame(owned,renderer.GetComponent<MeshFilter>().sharedMesh);Assert.AreEqual(before,renderer.bounds);
                float delta=camera.WorldToScreenPoint(Vector3.right).x-camera.WorldToScreenPoint(Vector3.zero).x;Assert.AreEqual(camera.pixelWidth/world.ViewportWidth,delta,.01);
            }finally{UnityEngine.Object.DestroyImmediate(ui);UnityEngine.Object.DestroyImmediate(cameraObject);}
        }
        [Test] public void 外界504は親と独立区間を同時描画せず非activeの親からカメラを書かない()
        {
            var go=new GameObject("Camera",typeof(Camera));go.SetActive(false);var camera=go.GetComponent<Camera>();camera.orthographic=true;camera.aspect=16f/9;
            using(var parent=Projection(camera))using(var child=Projection(camera))try{
                parent.Show();parent.Sync(6,0);parent.SetChildVisible(true);child.Show();child.Sync(20,1);var position=camera.transform.position;parent.Sync(2,4);Assert.AreEqual(position,camera.transform.position);Assert.IsFalse(parent.Layout.gameObject.activeSelf);Assert.IsTrue(child.Layout.gameObject.activeSelf);
                child.Hide();parent.SetChildVisible(false);Assert.AreEqual(2,camera.transform.position.x,.001);Assert.IsTrue(parent.Layout.gameObject.activeSelf);
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test] public void 外界504は表示停止でworldを消さず明示退出で貸出を一度だけ返す()
        {
            var go=new GameObject("Camera",typeof(Camera));go.SetActive(false);go.GetComponent<Camera>().orthographic=true;int acquire=0,release=0;
            using(var world=Projection(go.GetComponent<Camera>(),()=>{acquire++;return new Release(()=>release++);}))try{world.Show();world.Show();world.Sync(6,0);var at=world.Layout.position;world.Sync(6,0);Assert.AreEqual(at,world.Layout.position);Assert.AreEqual(1,acquire);Assert.AreEqual(0,release);Assert.IsTrue(world.Layout.gameObject.activeSelf);world.Hide();world.Hide();Assert.AreEqual(1,release);Assert.IsFalse(world.Layout.gameObject.activeSelf);}finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        private sealed class CountedLease515:IDisposable{public int DisposeCalls;public void Dispose(){DisposeCalls++;}}
        [TestCase(false)][TestCase(true)]
        public void 外界515は先に破棄されたLayoutでも貸出を一度返して繰返し破棄できる(bool disposeFirst)
        {
            var go=new GameObject("ShutdownCamera",typeof(Camera));go.SetActive(false);go.GetComponent<Camera>().orthographic=true;var lease=new CountedLease515();int acquired=0;
            var world=Projection(go.GetComponent<Camera>(),()=>{acquired++;return lease;});
            try{
                var shape=new GameObject("ShutdownShape",typeof(RectTransform),typeof(UnityEngine.UI.Image));shape.GetComponent<RectTransform>().sizeDelta=Vector2.one*108;world.Adopt(shape.transform);world.Show();world.Show();world.Sync(6,0);
                var mesh=shape.GetComponentInChildren<MeshFilter>().sharedMesh;var material=world.Material;Assert.AreEqual(1,acquired);Assert.AreEqual(0,lease.DisposeCalls);Assert.IsTrue(mesh!=null&&material!=null);
                UnityEngine.Object.DestroyImmediate(world.Layout.gameObject);Assert.IsTrue(world.Layout==null);
                if(disposeFirst)Assert.DoesNotThrow(()=>world.Dispose());else Assert.DoesNotThrow(()=>world.Hide());
                Assert.AreEqual(1,lease.DisposeCalls);Assert.IsFalse(world.IsVisible);Assert.DoesNotThrow(()=>world.Hide());Assert.DoesNotThrow(()=>world.Dispose());Assert.DoesNotThrow(()=>world.Dispose());Assert.AreEqual(1,lease.DisposeCalls);
                Assert.IsTrue(mesh==null&&material==null,"worldが所有した描画資産も返す");
            }finally{world.Dispose();UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test] public void 外界504の矩形壁クリップはCanvas外でも同じ端でUVを保ち切る()
        {
            var go=new GameObject("Camera",typeof(Camera));go.SetActive(false);go.GetComponent<Camera>().orthographic=true;
            using(var world=Projection(go.GetComponent<Camera>()))try{
                var wrapper=new GameObject("TrialOutsideBombClip",typeof(RectTransform),typeof(UnityEngine.UI.RectMask2D));var area=(RectTransform)wrapper.transform;area.sizeDelta=new Vector2(108,108);
                var shape=new GameObject("Blast",typeof(RectTransform),typeof(UnityEngine.UI.Image));shape.transform.SetParent(area,false);var image=shape.GetComponent<UnityEngine.UI.Image>();image.rectTransform.sizeDelta=new Vector2(324,108);world.Adopt(area);world.Show();world.Sync(0,0);
                var mesh=shape.GetComponentInChildren<MeshFilter>().sharedMesh;Assert.IsNotNull(mesh);Assert.Greater(mesh.vertexCount,0);Assert.AreEqual(108,mesh.bounds.size.x,.01);Assert.IsNull(image.canvas);Assert.IsTrue(mesh.uv.All(uv=>uv.x>=0&&uv.x<=1&&uv.y>=0&&uv.y<=1));
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [TestCase(false)] [TestCase(true)] public void 外界504の貸出はダンジョン全体とカメラ書込を止め新画面先行の成功と取消で元へ戻す(bool commit)
        {
            var host=new GameObject("WorldHost");var resources=new ResourceManager();var dialogs=new DialogManager(()=>Time.frameCount);var views=new ViewManager(resources,dialogs);var go=new GameObject("Camera",typeof(Camera));go.SetActive(false);var camera=go.GetComponent<Camera>();camera.orthographic=true;
            using(var binding=new WorldPresentationBinding(new object(),resources,views,host.transform))try{
                binding.ConfigureCamera(camera);binding.Activate();camera.transform.position=new Vector3(3,4,-10);camera.orthographicSize=2;
                var lease=binding.SuspendForOutside();Assert.IsFalse(binding.Field.gameObject.activeInHierarchy);Assert.IsTrue(binding.Field.GetComponentsInChildren<Renderer>(true).All(r=>!r.gameObject.activeInHierarchy));camera.transform.position=new Vector3(6,3,-10);camera.orthographicSize=5;var next=binding.SuspendForOutside();
                camera.transform.position=new Vector3(20,6,-10);camera.orthographicSize=4;
                if(commit){lease.Dispose();Assert.IsFalse(binding.Field.gameObject.activeSelf);Assert.AreEqual(new Vector3(20,6,-10),camera.transform.position);Assert.AreEqual(4,camera.orthographicSize);next.Dispose();}
                else{next.Dispose();Assert.IsFalse(binding.Field.gameObject.activeSelf);Assert.AreEqual(new Vector3(6,3,-10),camera.transform.position);Assert.AreEqual(5,camera.orthographicSize);lease.Dispose();}
                lease.Dispose();next.Dispose();Assert.AreEqual(new Vector3(3,4,-10),camera.transform.position);Assert.AreEqual(2,camera.orthographicSize);Assert.IsTrue(binding.Field.gameObject.activeSelf);
            }finally{views.Dispose();resources.Dispose();UnityEngine.Object.DestroyImmediate(host);UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}
