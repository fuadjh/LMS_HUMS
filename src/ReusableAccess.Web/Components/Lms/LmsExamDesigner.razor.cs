using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using MudBlazor;
using ReusableAccess.Contracts;
using ReusableAccess.Web.Academics;

namespace ReusableAccess.Web.Components.Lms;

public partial class LmsExamDesigner
{
    [Parameter] public Guid Offering { get; set; }
    [Parameter] public bool ReadOnly { get; set; }
    private static readonly string[] Steps=["مشخصات کلی","سؤال‌ها","تنظیم و ترتیب","پیش‌نمایش و ثبت","پیگیری مرکز"];
    private readonly CancellationTokenSource _life=new();
    private ExamDesignHome? _home;
    private ExamDesignDetail? _detail;
    private ExamDesignSaved? _summary;
    private ExamDesignQuestion? _comparison;
    private ExamDesignForm _form=new();
    private List<ExamDesignQuestion> _items=[];
    private ExamDesignQuestion? _editor;
    private ExamDesignQuestion? _editingItem;
    private LmsRichEditor? _stemEditor;
    private List<ExamDesignQuestion> _suggestions=[];
    private bool _editAi,_open,_dirty,_library,_acceptUnknown,_actionConfirm;
    private bool _includeScenarios=true,_consent;
    private int _step,_levelFilter=-1,_total=20;
    private int[] _quotas=[3,7,5,5];
    private string _starts="",_last="",_ends="",_tool="",_filter="",_topic="",_quickTopic="",_excerpt="",_sourceExam="",_libraryFilter="",_scenarioFilter="all",_originFilter="";
    private ExamDesignImport? _import;
    private ExamDesignQuickResult? _quick;
    private ExamDesignBankPage? _bank;
    private string? _aiMessage;
    private ExamDesignQuestion[] _copy=[];
    private string Root=>$"exam-design/offering/{Offering:D}";
    private bool Locked=>ReadOnly || (_detail is {} d && d.Row.State!=ExamDesignState.Draft);
    private string OfferingLabel=>_home is {} h?$"{h.Course} · {h.Group} · {Fa(h.Term)}":"ارائهٔ جاری";
    private string? LatestEnd { get { try{return _form.Minutes is >=1 and <=240 && DateOrNull(_last) is {} t ? DateText(t.AddMinutes(_form.Minutes.Value)):null;}catch(ArgumentException){return null;} } }
    protected override Task OnInitializedAsync()=>Run(Refresh);
    private async Task Refresh()=>_home=await Get<ExamDesignHome>(Root,_life.Token);
    private Task<T> Send<T>(string path,object body)=>Api.PostAsync<T>($"api/lms/{Root}/{path}",body,_life.Token);
    private static string PrintLink(Guid offering,Guid exam)=>$"/lms/exam-print/{offering:D}/{exam:D}";
    private IEnumerable<ExamDesignRow> LibraryRows(ExamDesignHome h)=>_library?h.Library.Where(x=>string.IsNullOrWhiteSpace(_libraryFilter)||$"{x.Title} {x.Course} {x.Group} {x.Term}".Contains(_libraryFilter,StringComparison.OrdinalIgnoreCase)):h.Drafts;
    private static string BankReason(string s)=>s switch{"conflict"=>"تعارض کلید یا سناریو","duplicate"=>"تکراری","similar"=>"مشابه؛ به بانک افزوده نشد",_=>"ظرفیت بانک پر است"};
    private Task CompareWithBank(Guid id)=>Run(async()=>_comparison=await Get<ExamDesignQuestion>($"{Root}/bank/{id:D}",_life.Token));
    private void LoadForm(ExamDesignForm f,ExamDesignDetail? detail,int step)
    {
        _form=f;_detail=detail;_items=f.Items.ToList();_open=true;_step=step;_dirty=detail is null;
        _starts=DateInput(f.StartsUtc)??"";_ends=DateInput(f.EndsUtc)??"";_last=DateInput(f.LastStartUtc)??"";
        _tool="";_quick=null;_suggestions=[];_excerpt="";_aiMessage=null;_consent=false;_actionConfirm=false;_editor=null;_import=null;_copy=[];
    }
    private void New(){ClearError();LoadForm(new(){Id=Guid.NewGuid(),Mode=ExamDesignMode.Electronic,Minutes=45},null,0);}
    private Task Open(ExamDesignRow row)=>Run(async()=>{var x=await Get<ExamDesignDetail>($"{Root}/exam/{row.Id:D}",_life.Token);LoadForm(x.Form,x,row.Mode==ExamDesignMode.Center && row.State!=ExamDesignState.Draft?4:3);},inlineErrors:true);
    private Task NewCopy(Guid source)=>Run(async()=>LoadForm((await Get<ExamDesignDetail>($"{Root}/copy/{source:D}",_life.Token)).Form,null,0),inlineErrors:true);
    private void Close(bool open)
    {
        if(open||Busy)return;
        _open=false;_editor=null;_editingItem=null;_detail=null;_form=new();_items=[];_import=null;_bank=null;_suggestions=[];_copy=[];_quick=null;_excerpt="";_consent=false;_actionConfirm=false;ClearError();
    }
    private void Step(int index)
    {
        if(Busy||_editor is not null)return;
        _actionConfirm=false;_step=index;if(!Locked && index<3)_dirty=true;ClearError();
    }
    private void Mode(ExamDesignMode mode){_form.Mode=mode;_tool="";_dirty=true;_actionConfirm=false;}
    private void Tool(string id){_tool=id;_import=null;_quick=null;_copy=[];ClearError();}
    private void Move(ExamDesignQuestion q,int step)
    {int from=_items.IndexOf(q);int to=from+step;if(from<0||to<0||to>=_items.Count)return;(_items[from],_items[to])=(_items[to],_items[from]);_dirty=true;}
    private void NewItem()=>Edit(new(){Id=Guid.NewGuid()},false);
    private void ReviewAi(ExamDesignQuestion q)=>Edit(q,true);
    private void Edit(ExamDesignQuestion q,bool ai)
    {
        ClearError();_editAi=ai;_editingItem=q;_stemEditor=null;
        _editor=new(){Id=q.Id,BankId=q.BankId,OriginalNumber=q.OriginalNumber,Stem=q.Stem,Options=q.Options.ToArray(),Key=q.Key,Level=q.Level,Topic=q.Topic,
            ScenarioTitle=q.ScenarioTitle,Scenario=q.Scenario,KeepScenarioTogether=q.KeepScenarioTogether,Seconds=q.Seconds,Source=q.Source,Rationale=q.Rationale,TeacherEvidence=q.TeacherEvidence,
            Weight=q.Weight,Penalty=q.Penalty,Ai=q.Ai,AiReviewed=q.AiReviewed};
    }
    private void AddOption(){if(_editor is {} q && q.Options.Length<12)q.Options=[..q.Options,null];}
    private void RemoveOption(){if(_editor is {} q && q.Options.Length>4){q.Options=q.Options[..^1];if(q.Key>q.Options.Length)q.Key=null;}}
    private Task SaveItem()=>Run(async()=>
    {
        if(_editor is not {} q||_stemEditor is null)throw new ArgumentException("ویرایشگر آماده نیست.");
        q.Stem=await _stemEditor.ReadAsync();
        if(string.IsNullOrWhiteSpace(q.Stem)||q.Options.Count(x=>!string.IsNullOrWhiteSpace(x))<2||q.Key is not int key||key<1||key>q.Options.Length||string.IsNullOrWhiteSpace(q.Options[key-1]))
            throw new ArgumentException("تنه، حداقل دو گزینه و کلید روی گزینهٔ پر الزامی‌اند.");
        if(_editAi){q.Ai=true;q.AiReviewed=true;}
        var i=_editingItem is {} prior ? _items.IndexOf(prior) : -1;
        if(_editingItem is {} old && i>=0)
        {
            foreach(var member in _items.Where(x=>!ReferenceEquals(x,old) && old.ScenarioTitle is not null && x.ScenarioTitle==old.ScenarioTitle && x.Scenario==old.Scenario))
            {if(string.Equals(q.ScenarioTitle,old.ScenarioTitle,StringComparison.Ordinal)){member.Scenario=q.Scenario;member.KeepScenarioTogether=q.KeepScenarioTogether;}}
            _items[i]=q;
        }
        else Append([q]);
        if(_editAi && _editingItem is {} ai)_suggestions.Remove(ai);
        _editor=null;_stemEditor=null;_editingItem=null;_dirty=true;
    },inlineErrors:true);
    private void Append(IEnumerable<ExamDesignQuestion> source)
    {
        var batch=source.ToArray(); if(batch.Length+_items.Count>200)throw new ArgumentException("تعداد سؤال‌های طرح بیشتر از ۲۰۰ می‌شود.");
        _items.AddRange(batch);_dirty=true;_actionConfirm=false;
    }
    private static async Task<byte[]> Bytes(IBrowserFile file,CancellationToken ct)
    {
        if(file.Size is <=0 or >2_097_152)throw new ArgumentException("فایل باید بین یک بایت و ۲ مگابایت باشد.");
        try{await using var stream=file.OpenReadStream(2_097_152,ct);using var b=new MemoryStream();await stream.CopyToAsync(b,ct);return b.ToArray();}
        catch (IOException){throw new ArgumentException("خواندن فایل کامل نشد؛ دوباره انتخاب کنید.");}
    }
    private Task ReadWord(InputFileChangeEventArgs e)=>Run(async()=>{_import=null;_acceptUnknown=false;
        if(!e.File.Name.EndsWith(".docx",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("فقط DOCX قابل ورود است.");
        _import=await Send<ExamDesignImport>("word",new ExamDesignUpload{Bytes=await Bytes(e.File,_life.Token)});},inlineErrors:true);
    private Task AddWord()=>Run(()=>{if(_import is {} i&&(i.UnresolvedTitles.Length==0||_acceptUnknown)){Append(i.Items);_import=null;}return Task.CompletedTask;},inlineErrors:true);
    private Task OpenBank(){Tool("bank");return LoadBank(1);}
    private Task FilterBank()=>LoadBank(1);
    private Task LoadBank(int page)=>Run(async()=>
    {
        var qp=$"page={page}&term={Q(_filter)}&topic={Q(_topic)}";
        if(_levelFilter>=0)qp+=$"&difficulty={_levelFilter}";
        if(_scenarioFilter!="all")qp+=$"&scenario={(_scenarioFilter=="yes"?"true":"false")}";
        if(Guid.TryParse(_originFilter,out var origin))qp+=$"&origin={origin:D}";
        _bank=await Get<ExamDesignBankPage>($"{Root}/bank?{qp}",_life.Token);
    },inlineErrors:true);
    private Task AddBank(Guid id)=>Run(async()=>
    {
        if(_items.Any(x=>x.BankId==id))return;
        var batch=await Get<ExamDesignQuestion[]>($"{Root}/bank/{id:D}/pick",_life.Token);
        Append(batch.Where(q=>!_items.Any(x=>x.BankId==q.BankId)));
    },inlineErrors:true);
    private Task InspectCopy()=>Run(async()=>{if(!Guid.TryParse(_sourceExam,out var id))throw new ArgumentException("آزمون مبدأ را انتخاب کنید.");_copy=(await Get<ExamDesignDetail>($"{Root}/copy/{id:D}",_life.Token)).Form.Items;},inlineErrors:true);
    private Task AddAllCopy()=>Run(()=>{Append(_copy);_copy=[];return Task.CompletedTask;},inlineErrors:true);
    private Task AddFromCopy(ExamDesignQuestion q)=>Run(()=>
    {
        var set=q.KeepScenarioTogether && q.ScenarioTitle is not null ? _copy.Where(x=>x.ScenarioTitle==q.ScenarioTitle && x.Scenario==q.Scenario).ToArray():new[]{q};
        Append(set);_copy=_copy.Except(set).ToArray();return Task.CompletedTask;
    },inlineErrors:true);
    private ExamDesignQuotas Quota()=>new(_quotas[0],_quotas[1],_quotas[2],_quotas[3]);
    private Task Quick()=>Run(async()=>{_quick=null;_quick=await Send<ExamDesignQuickResult>("quick",new ExamDesignQuickInput(_total,Quota(),_items.Where(q=>q.BankId.HasValue).Select(q=>q.BankId!.Value).Distinct().ToArray(),_quickTopic,_includeScenarios));},inlineErrors:true);
    private Task AddQuick()=>Run(()=>{if(_quick is {} q){Append(q.Items);_quick=null;}return Task.CompletedTask;},inlineErrors:true);
    private void AiTextChanged(ChangeEventArgs e){_excerpt=e.Value?.ToString()??"";_consent=false;}
    private Task ReadAi(InputFileChangeEventArgs e)=>Run(async()=>
    {
        _consent=false; _excerpt="";string kind=Path.GetExtension(e.File.Name).ToLowerInvariant() switch{".docx"=>"docx",".pdf"=>"pdf",_=>throw new ArgumentException("فایل منبع باید فرمت مجاز داشته باشد.")};
        string raw=await Send<string>("ai/source",new ExamDesignUpload{Bytes=await Bytes(e.File,_life.Token),Kind=kind});
        _excerpt=raw.Length<=16000?raw:"";
        if(raw.Length>16000)throw new ArgumentException("منبع بیش از سقف ۱۶هزار نویسه است؛ بخش کوچک‌تر بارگذاری کنید یا گزیده را دستی وارد کنید.");
    },inlineErrors:true);
    private Task Suggest()=>Run(async()=>
    {
        if(_suggestions.Count+_total>30)throw new ArgumentException("پیشنهادهای قبلی را ابتدا تأیید یا رد کنید.");
        var batch=await Send<ExamDesignQuestion[]>("ai/suggest",new ExamDesignAiInput{Excerpt=_excerpt,Total=_total,Quotas=Quota(),AcceptExternalTransfer=_consent});
        _suggestions.AddRange(batch);_aiMessage=batch.Length==_total?$"{Fa(batch.Length)} پیشنهاد آمادهٔ بازبینی است.":$"از {Fa(_total)} سؤال، {Fa(batch.Length)} پیشنهاد معتبر رسید. کمبود را دوباره درخواست کنید.";
    },inlineErrors:true);
    private Task Save()=>Run(async()=>
    {
        if(Locked)return;
        if(_suggestions.Count>0)throw new ArgumentException("پیشنهادهای بازبینی‌نشده را ابتدا تأیید یا رد کنید.");
        _form.Items=_items.ToArray(); _form.StartsUtc=_form.Mode==ExamDesignMode.Bank?null:DateOrNull(_starts);
        _form.LastStartUtc=_form.Mode==ExamDesignMode.Electronic?DateOrNull(_last):null;
        _form.EndsUtc=_form.Mode==ExamDesignMode.Electronic&&_form.Timing==ExamDesignTiming.CommonEnd?DateOrNull(_ends):null;
        var saved=await Send<ExamDesignSaved>("save",_form); _summary=saved;_comparison=null;
        if(_form.Mode==ExamDesignMode.Bank) {CloseAfterCommit();}
        else
        {
            // A successful commit must not be replayed if the separate refresh fails.
            _form.ExpectedRevision=saved.Revision;
            _detail=null;
            var d=await Get<ExamDesignDetail>($"{Root}/exam/{saved.Id:D}",_life.Token); LoadForm(d.Form,d,3);_dirty=false;
        }
        Snack.Add("ثبت انجام شد.",Severity.Success);await Refresh();
    },inlineErrors:true);
    private void CloseAfterCommit(){_open=false;_items=[];_form=new();_detail=null;_editor=null;_suggestions=[];_excerpt="";_consent=false;}
    private void ConfirmAction(){_actionConfirm=true;}
    private Task Act()=>Run(async()=>
    {
        if(_detail is not {} d || _dirty || !_actionConfirm || ReadOnly)return;
        string action=d.Row.Mode==ExamDesignMode.Center?"submit":"publish";
        await Send<ExamDesignRow>($"exam/{d.Row.Id:D}/action",new ExamDesignDecision(d.Form.ExpectedRevision!.Value,action));
        _actionConfirm=false;_detail=null;
        var newer=await Get<ExamDesignDetail>($"{Root}/exam/{d.Row.Id:D}",_life.Token);LoadForm(newer.Form,newer,d.Row.Mode==ExamDesignMode.Center?4:3);_dirty=false;await Refresh();
    },inlineErrors:true);
    public void Dispose(){_life.Cancel();_life.Dispose();}
}
