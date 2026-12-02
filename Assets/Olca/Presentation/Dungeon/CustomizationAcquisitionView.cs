using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Olca.Core.Logic.Customization;
namespace Olca.Presentation.Dungeon
{
    /// <summary>保存済み候補の内容確認と受領結果。数量と可否は既存Plan/Availabilityを使う。</summary>
    public sealed class CustomizationAcquisitionView:MonoBehaviour
    {
        private Font font;private Action<string> claim;private Action close,retry;private Olca.Unity.MenuPadScope menu;private GameObject content;
        private readonly Dictionary<Text,int> sizes=new Dictionary<Text,int>();
        private CustomizationAcquisitionPlan plan;private CustomizationProgress progress;private CustomizationCatalog catalog;
        private const string ChoiceGuide="候補を選んで確定してください";
        private string selected,lastReceived,message;private int page;private bool pending;
        public Olca.Presentation.Management.ManagedScreenContext Context { get; private set; }
        private Action ensureManagedVisible,hideManaged;
        public bool CanInteract=>gameObject.activeInHierarchy&&(ensureManagedVisible==null||Context?.IsCurrent==true&&!Context.DialogBlocksInput);
        public void ConfigureManagement(Action show,Action hide){ensureManagedVisible=show;hideManaged=hide;}
        public void ShowManaged(Olca.Presentation.Management.ManagedScreenContext context){Context=context;gameObject.SetActive(true);}
        /// <summary>内容や焦点を変更せず、親を閉じる前に表示の寿命だけを確保する。</summary>
        public void PrepareManagedOpen()=>EnsureManaged();
        private void EnsureManaged(){if(ensureManagedVisible!=null&&Context?.IsCurrent!=true){ensureManagedVisible();if(Context?.IsCurrent!=true)throw new InvalidOperationException("装備画面の管理開始に失敗しました");}}
        public void HideManaged(){Context?.NotifyHidden();Context=null;menu?.Suspend();var selectedObject=UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;if(this!=null&&selectedObject!=null&&selectedObject.transform.IsChildOf(transform))UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);plan=null;progress=null;catalog=null;selected=lastReceived=null;sizes.Clear();if(this!=null)gameObject.SetActive(false);}
        public void ReleaseManagement(){HideManaged();menu?.Dispose();menu=null;ensureManagedVisible=hideManaged=null;claim=null;close=retry=null;font=null;content=null;}
        private Action Live(Action action){var context=Context;var owner=content;return()=>{if(this!=null&&CanInteract&&ReferenceEquals(Context,context)&&content==owner&&owner!=null&&owner.activeInHierarchy)action?.Invoke();};}
        public void Initialize(Font value,Action<string> receive,Action cancel,Action retrySave)
        {font=Resources.Load<Font>("OlcaUI/LINESeedJP-Bold")??value;claim=receive;close=cancel;retry=retrySave;var r=(RectTransform)transform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;Olca.Presentation.Management.LiquidGlassMenu.Backdrop(gameObject.AddComponent<Image>());menu=new Olca.Unity.MenuPadScope(()=>CanInteract&&Olca.Unity.MenuPadScope.IsTopmost(transform));gameObject.SetActive(false);}
        public void Open(CustomizationAcquisitionPlan value,CustomizationProgress state,bool saving=false)=>Open(value,state,saving,null);
        public void Open(CustomizationAcquisitionPlan value,CustomizationProgress state,bool saving,CustomizationCatalog definitions)
        {EnsureManaged();plan=value?.Copy();progress=state?.Copy();catalog=definitions;selected=lastReceived=null;page=0;pending=saving;message=saving?"保存を再試行してください":ChoiceGuide;gameObject.SetActive(true);transform.SetAsLastSibling();Render();}
        public void Saved(CustomizationAcquisitionPlan value,CustomizationProgress state)
        {lastReceived=selected;plan=value.Copy();progress=state.Copy();pending=false;selected=null;message="保存しました";Render();}
        public void Failed(bool saving){pending=saving;message=saving?"保存を再試行してください":"受け取りできません。戻って確認してください";Render();}
        public void Close(){if(ensureManagedVisible!=null&&Context?.IsCurrent==true)hideManaged();else HideManaged();}
        private void OnDisable(){Context?.NotifyHidden();Context=null;menu?.Suspend();plan=null;progress=null;catalog=null;}private void OnDestroy(){ReleaseManagement();}
        private void LateUpdate(){CustomizationMenuElements.FitReference(transform,content,sizes);menu?.Tick();}
        private Text Label(string name,string value,float x,float y,float width,float height,int size=26,bool white=false,TextAnchor align=TextAnchor.MiddleLeft)
        {var t=CustomizationMenuElements.Label(content.transform,font,name,value,x,y,width,height,size);Olca.Presentation.Management.LiquidGlassMenu.ReadingText(t);t.alignment=align;t.lineSpacing=1f;sizes[t]=size;return t;}
        private Button Button(string name,string text,float x,float y,float width,Action action,bool enabled)
        {var invoke=Live(action);var b=CustomizationMenuElements.Button(content.transform,name,x,y,width,80);b.interactable=enabled;b.onClick.AddListener(()=>{if(this!=null&&b!=null&&b.IsActive()&&b.IsInteractable())Olca.Presentation.Management.LiquidGlassMenu.RunMenuAction(b,transform,invoke);});var t=Label(name+"Label",text,0,0,width-24,72,28,false,TextAnchor.MiddleCenter);t.transform.SetParent(b.transform,false);t.rectTransform.anchoredPosition=Vector2.zero;UiLook.Button(b);Olca.Presentation.Management.LiquidGlassMenu.Button(b);return b;}
        private string Contents(CustomizationAcquisitionCandidate candidate,bool received,string idle)
        {
            if(candidate==null)return idle;
            var lines=new List<string>{candidate.DisplayName,"",received?"受取済み / 保存済み":"受取前 / 未実行"};
            if(candidate.Accessories.Length>0){lines.Add("装飾品");lines.AddRange(candidate.Accessories.Select(v=>"  "+v));}
            if(candidate.Parts.Length>0){lines.Add("パーツ");foreach(var p in candidate.Parts)lines.Add("  "+p.Id+" × "+p.Count+" / 所持 "+(progress.OwnedParts.SingleOrDefault(v=>v.Id==p.Id)?.Count??0));}
            if(candidate.UnlockItems.Length>0){lines.Add("マス解放アイテム");foreach(var p in candidate.UnlockItems)lines.Add("  "+p.Id+" × "+p.Count+" / 所持 "+(progress.OwnedUnlockItems.SingleOrDefault(v=>v.Id==p.Id)?.Count??0));}
            return string.Join("\n",lines);
        }
        private void Render()
        {
            menu.Suspend();sizes.Clear();content=CustomizationMenuElements.ReplaceContent(transform,content,"AcquisitionContent");
            CustomizationMenuElements.Face(content.transform,"AcquisitionHeader",0,460,1800,110,true);CustomizationMenuElements.Face(content.transform,"AcquisitionCandidates",-620,20,680,720);CustomizationMenuElements.Face(content.transform,"AcquisitionDetails",410,20,1040,720,true);CustomizationMenuElements.Face(content.transform,"AcquisitionFooter",0,-490,1800,100,true);
            Label("AcquisitionTitle","装備の受け取り",-600,465,540,60,36,true);Label("AcquisitionNotice","内容を確認して保存 / 装備は変更しません",330,465,1120,60,24,true);
            var availability=plan==null?null:new CustomizationAcquisitionAvailability(plan,progress);int received=availability?.ReceivedCount??0;
            Label("AcquisitionCount",plan==null?"保存完了を待っています":$"受け取り {received} / {plan.MaximumClaims}",-620,345,610,60,28);
            int count=plan?.Candidates.Length??0,pages=Math.Max(1,(count+3)/4);page=Math.Min(page,pages-1);
            bool limitReached=plan!=null&&received>=plan.MaximumClaims,receivable=plan!=null&&plan.Candidates.Any(v=>availability.ForCandidate(v.RequestId).CanReceive);
            string idle=pending||plan==null?"保存の完了を待っています":count==0?"受け取り候補はありません。\n\n戻るで閉じてください。":limitReached?"この入手元の受け取りは完了しています。\n\n戻るで閉じてください。":!receivable?"受け取れる候補はありません。\n\n所持済み・受取済みの状態を確認してください。":"候補を選ぶと内容を確認できます。\n\n選択だけでは受け取りません。";
            if(plan!=null)for(int i=0;i<4&&page*4+i<count;i++){
                var c=plan.Candidates[page*4+i];var status=availability.ForCandidate(c.RequestId);string badge=status.IsReceived?"受取済み":status.HasOwnedAccessory?"所持済み":status.LimitReached?"上限":selected==c.RequestId?"選択":"候補";float y=255-i*100;
                var b=Button("AcquisitionCandidate_"+c.RequestId,"",-620,y,620,()=>{selected=c.RequestId;Render();},!pending&&status.CanReceive);
                var t=Label(b.name+"Name",CustomizationMenuElements.ShortName(c.DisplayName,14,true),0,0,400,64,25);t.transform.SetParent(b.transform,false);t.rectTransform.anchoredPosition=new Vector2(-80,0);var state=Label(b.name+"State",badge,0,0,135,64,22,false,TextAnchor.MiddleCenter);state.transform.SetParent(b.transform,false);state.rectTransform.anchoredPosition=new Vector2(225,0);if(selected==c.RequestId)CustomizationMenuElements.SelectionMarker(b.transform,-300,60);
            }
            if(count==0)Label("NoAcquisitionCandidates",plan==null?"保存の完了を待っています":"受け取り候補はありません",-620,100,580,150,28);
            Button("AcquisitionPrevious","前へ",-790,-190,220,()=>{page--;Render();},!pending&&page>0);Button("AcquisitionNext","次へ",-450,-190,220,()=>{page++;Render();},!pending&&page+1<pages);Label("AcquisitionPage",$"{page+1}/{pages}",-620,-190,90,50,23,false,TextAnchor.MiddleCenter);
            var candidate=plan?.Candidates.FirstOrDefault(v=>v.RequestId==(selected??lastReceived));bool isReceived=candidate!=null&&availability.ForCandidate(candidate.RequestId).IsReceived;
            string previewTitle=pending?"保存未完了":isReceived?"受取済み":candidate!=null?"受け取り内容 / 未受領":plan==null?"保存完了待ち":count==0?"受け取り候補なし":limitReached?"受け取り完了":!receivable?"受け取り候補なし":"受け取り内容 / 未受領";
            Label("AcquisitionPreviewTitle",previewTitle,410,345,960,60,29,true);
            var shapes=new List<(string kind,string id,int count,IReadOnlyList<Olca.Core.Domain.Vector2Int> cells)>();if(candidate!=null&&catalog!=null&&catalog.BoardId==plan.BoardId){
                foreach(var p in candidate.Parts)if(catalog.Parts.TryGetValue(p.Id,out var shape))shapes.Add(("パーツ",p.Id,p.Count,shape.Cells));
                foreach(var p in candidate.UnlockItems)if(catalog.UnlockItems.TryGetValue(p.Id,out var cells))shapes.Add(("マス",p.Id,p.Count,cells));
            }
            int icons=Math.Min(4,shapes.Count);
            // 日本語書体と小画面の字体補正でも、形状名・個数を1行で欠けずに示す。
            Text ShapeLabel(string name,string value,float x,float y,float width,int size){var label=Label(name,value,x,y,width,34,size,true,TextAnchor.MiddleCenter);label.resizeTextForBestFit=true;label.resizeTextMinSize=16;label.resizeTextMaxSize=size+3;return label;}
            for(int i=0;i<icons;i++){var shape=shapes[i];float x=410+(i-(icons-1)/2f)*185;ShapeLabel("AcquisitionShapeKind_"+i,shape.kind,x,292,170,20);CustomizationMenuElements.Shape(content.transform,"AcquisitionShape_"+i,shape.cells,x,245,60);ShapeLabel("AcquisitionShapeName_"+i,CustomizationMenuElements.ShortName(shape.id,8,true),x,195,170,20);ShapeLabel("AcquisitionShapeCount_"+i,"× "+shape.count,x,162,150,22);}
            if(shapes.Count>icons)Label("AcquisitionMoreShapes","ほか "+(shapes.Count-icons)+" 種類",835,240,150,90,22,true,TextAnchor.MiddleCenter);
            var body=CustomizationMenuElements.ScrollText(content.transform,font,"AcquisitionPreviewInfo",Contents(candidate,isReceived,idle),410,icons>0?-40:50,960,icons>0?330:500,26);sizes[body]=26;
            string footer=message;if(!pending&&message==ChoiceGuide&&!receivable)footer=idle.Split('\n')[0];
            Label("AcquisitionMessage",footer,0,-405,1700,60,26,true,TextAnchor.MiddleCenter);
            Button(pending?"RetryCustomizationAcquisition":"ClaimCustomizationAcquisition",pending?"保存を再試行":"受け取って保存",-420,-485,700,()=>{if(pending)retry();else claim(selected);},pending||selected!=null);Button("CancelCustomizationAcquisition","戻る",420,-485,700,close,!pending);
            CustomizationMenuElements.FitReference(transform,content,sizes);menu.Bind(transform,pending?"RetryCustomizationAcquisition":selected!=null?"ClaimCustomizationAcquisition":"CancelCustomizationAcquisition",Live(()=>{if(!pending)close();}));
        }
    }
}
