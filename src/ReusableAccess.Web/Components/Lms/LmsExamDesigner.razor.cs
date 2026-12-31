using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using MudBlazor;
using ReusableAccess.Contracts;
using ReusableAccess.Web.Academics;

namespace ReusableAccess.Web.Components.Lms;

public partial class LmsExamDesigner
{
    [Parameter] public Guid Offering { get; set; }
    [Parameter] public bool ReadOnly { get; set; }
    [Parameter] public bool MayPublish { get; set; }
    [Parameter] public Guid? ResumeExam { get; set; }
    [Parameter] public Guid? CopyExam { get; set; }
    [Parameter] public RenderFragment? OfferingField { get; set; }
    [Inject] private IJSRuntime Js { get; set; } = default!;
    internal static readonly string[] Steps=["مشخصات آزمون","طراحی سؤال","چیدمان و کنترل بارم","تحلیل سؤال","گردش تأیید"];
    private const int LayoutStage=2, FinalStage=4;
    private static readonly ExamDesignMode[] Routes=[ExamDesignMode.Center,ExamDesignMode.Electronic];
    private readonly CancellationTokenSource _life=new();
    private ExamDesignContext? _context;
    // A null value means the library has not loaded (an empty array is a successful response).
    private ExamDesignRow[]? _library;
    private ExamDesignDetail? _detail;
    private ExamDesignSaved? _summary;
    private ExamDesignQuestion? _comparison,_editor,_editingItem,_removing;
    private LmsExamQuestionEditor? _stemEditor;
    private ExamDesignForm _form=new();
    private List<ExamDesignQuestion> _items=[];
    private List<ExamDesignQuestion> _suggestions=[];
    private bool _withdrawConfirm;
    private bool _editAi,_open,_dirty,_acceptUnknown,_actionConfirm,_preview,_printPreview,_readQuestion;
    private bool _includeScenarios=true,_consent,_rememberStage,_stepTouched;
    private Guid? _reloadId;
    private decimal? _suggestedPoints;
    private int _step,_levelFilter=-1,_total=20;
    private int[] _quotas=[3,7,5,5];
    private string _starts="",_last="",_ends="",_tool="",_filter="",_quickTopic="",_excerpt="",_sourceExam="",_scenarioFilter="all",_originFilter="";
    private ExamDesignImport? _import;
    private ExamDesignQuickResult? _quick;
    private ExamDesignBankPage? _bank;
    private string _bankTab = "";
    private int _bankCheckVersion;
    private string? _aiMessage;
    private ExamDesignQuestion[] _copy=[];
    private string Root=>$"exam-design/offering/{Offering:D}";
    private bool Locked=>ReadOnly || _reloadId.HasValue || (_detail is {} d && !d.CanRevise);
    private bool RouteLocked=>Locked || _form.ExpectedRevision.HasValue;
    private bool Written=>_form.Mode==ExamDesignMode.Written;
    private bool CenterFour => _form.Mode==ExamDesignMode.Center &&
        (_form.CenterPaperVersion==ExamDesignCenterPaper.FourChoice || !_form.ExpectedRevision.HasValue && _detail is null);
    private decimal AllocatedPoints=>_items.Sum(q=>q.Points??0m);
    private string? CenterIssue=>!CenterFour?null:_items.Count==0?"آزمون دست‌کم به یک سؤال نیاز دارد.":
        _items.Any(q=>ExamDesignCenterPaper.QuestionIssue(q) is not null)?"فهرست سؤال‌های نیازمند اصلاح را در گام «چیدمان و کنترل بارم» ببینید.":
        _items.Any(q=>q.ScenarioTitle is null && q.WordLabel is not null && _items.Any(x=>x.ScenarioTitle is not null && Normalize(x.ScenarioTitle)==Normalize(q.WordLabel)))
            ?"عنوان Word یک سؤال مستقل با عنوان سناریو یکسان است."
            :ExamDesignCenterPaper.TotalIssue(_form.TargetPoints,_items);
    private static string BloomLabel(ExamDesignBloom bloom)=>bloom switch
    {
        ExamDesignBloom.Remember=>"یادآوری",ExamDesignBloom.Understand=>"فهم",ExamDesignBloom.Apply=>"کاربرد",
        ExamDesignBloom.Analyze=>"تحلیل",ExamDesignBloom.Evaluate=>"ارزشیابی",_=>"آفرینش"
    };
    private void FillPoints()
    {
        if(Busy || Locked || !CenterFour || _suggestedPoints is not decimal amount || !ExamDesignCenterPaper.ValidPoints(amount))return;
        foreach(var q in _items.Where(q=>!q.Points.HasValue)){q.Points=amount;MarkDirty();}
    }
    private bool BankOnly=>_form.Mode==ExamDesignMode.Bank;
    private bool Returned=>_detail?.QuestionIssue is not null;
    private bool ModalOpen=>_withdrawConfirm || _editor is not null || _removing is not null || _preview || _actionConfirm || _tool.Length>0;
    internal bool HasUnsavedWork=>_open && !Locked && (_editor is not null || _suggestions.Count>0 ||
        (_dirty && (_detail is not null || _items.Count>0 || !string.IsNullOrWhiteSpace(_form.Title) || !string.IsNullOrWhiteSpace(_form.ArchiveNote))));
    private string OfferingLabel=>_context is {} h?$"{h.Course} · گروه {Fa(h.Group)} · {Fa(h.Term)}":"ارائهٔ جاری";
    private string ExamTitle=>BankOnly?"ثبت سؤال در بانک":string.IsNullOrWhiteSpace(_form.Title)?"آزمون جدید":_form.Title;
    private string PrimaryAction=>_form.Mode==ExamDesignMode.Center?(Returned?"ارسال اصلاحیه به مرکز آزمون":"ارسال به دایرهٔ آزمون دانشکده"):"انتشار در ارائهٔ درس";
    private bool HasAction=>_form.Mode is ExamDesignMode.Electronic or ExamDesignMode.Center;
    private string? LatestEnd { get { try{return _form.Minutes is >=1 and <=240 && DateOrNull(_last) is {} t ? DateText(t.AddMinutes(_form.Minutes.Value)):null;}catch(ArgumentException){return null;} } }
    private string StageKey=>$"ra.exam-design.five-steps.{Offering:N}.{_form.Id:N}";

    protected override Task OnInitializedAsync()=>Initialize();
    private Task Initialize()=>Run(async()=>
    {
        var ct=_life.Token;
        try
        {
            _context=await Get<ExamDesignContext>($"{Root}/context",ct);
            if (ct.IsCancellationRequested || !_context.Enabled) return;
            if (ResumeExam is Guid id)
            {
                var d=await Get<ExamDesignDetail>($"{Root}/exam/{id:D}",ct);
                if (ct.IsCancellationRequested) return;
                LoadForm(d.Form,d,d.CanRevise && !ReadOnly?1:FinalStage);
                _rememberStage=d.CanRevise && !ReadOnly;
            }
            else if (!ReadOnly && CopyExam is Guid source)
            {
                var copy=await Get<ExamDesignDetail>($"{Root}/copy/{source:D}",ct);
                if (!ct.IsCancellationRequested) LoadForm(copy.Form,null,0);
            }
            else if (!ReadOnly) New();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
    },inlineErrors:true);
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_rememberStage)return;
        _rememberStage=false;
        try
        {
            var key=StageKey;
            var value=await Js.InvokeAsync<string?>("sessionStorage.getItem",_life.Token,key);
            if (!_stepTouched && key==StageKey && !Busy && !ModalOpen && int.TryParse(value,out var step) && step>=0 && step<Steps.Length && step!=_step)
            { _step=step;StateHasChanged(); }
        }
        catch (Exception e) when (e is JSException or InvalidOperationException or OperationCanceledException) { }
    }
    private async Task RememberStage()
    {
        if (_detail is null || Locked)return;
        try { await Js.InvokeVoidAsync("sessionStorage.setItem",_life.Token,StageKey,_step.ToString(System.Globalization.CultureInfo.InvariantCulture)); }
        catch (Exception e) when (e is JSException or InvalidOperationException or OperationCanceledException) { }
    }
    private Task<T> Send<T>(string path,object body)=>Api.PostAsync<T>($"api/lms/{Root}/{path}",body,_life.Token);
    private static string PrintLink(Guid offering,Guid exam)=>$"/lms/exam-print/{offering:D}/{exam:D}";
    private IEnumerable<ExamDesignRow> McqLibrary()=>_library ?? [];
    private Task OpenCopy()
    {
        if (Locked || Busy) return Task.CompletedTask;
        Tool("copy");
        return LoadLibrary();
    }
    private Task LoadLibrary()
    {
        if (Locked || Busy || _library is not null || _tool is not ("copy" or "bank")) return Task.CompletedTask;
        return Run(async()=>
        {
            var ct=_life.Token;
            try
            {
                var home=await Get<ExamDesignHome>(Root,ct);
                if (ct.IsCancellationRequested) return;
                if (!home.Enabled) throw new ArgumentException("طراح آزمون در تنظیمات API فعال نیست.");
                _library=home.Library.Where(x=>x.Mode!=ExamDesignMode.Written).ToArray();
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        },inlineErrors:true);
    }
    private string QuestionLabel(ExamDesignQuestion q)=>ExamDesignLabels.Question(q,_items.IndexOf(q)+1);
    private IEnumerable<ExamDesignQuestionRevision> QuestionHistory(Guid id)=>(_detail?.QuestionRevisions ?? []).Reverse().Where(x=>x.QuestionId==id);
    private static string RouteTitle(ExamDesignMode m)=>m switch
    {
        ExamDesignMode.Center=>"ارسال به دایرهٔ آزمون دانشکده",ExamDesignMode.Bank=>"فقط ثبت در بانک سؤال",ExamDesignMode.Written=>"نسخهٔ چاپی تشریحی",_=>"انتشار در ارائهٔ درس"
    };
    private string RouteExplanation(ExamDesignMode m)=>m switch
    {
        ExamDesignMode.Center=>Returned?"اصلاحیه مستقیماً برای بررسی به مرکز می‌رود؛ برای دانشجویان منتشر نمی‌شود.":"ابتدا دایرهٔ آزمون دانشکده پرونده را بررسی می‌کند و سپس آن را به مرکز ارجاع می‌دهد.",
        ExamDesignMode.Bank=>"فقط بانک خصوصی استاد و درس؛ پروندهٔ آزمون ایجاد نمی‌شود.",
        ExamDesignMode.Written=>"طرح برای چاپ ذخیره می‌شود؛ برای دانشجو منتشر و به مرکز ارسال نمی‌شود.",
        _=>"فقط برای دانشجویان همین گروه، در زمان‌بندی تعیین‌شده."
    };
    private void MarkDirty(){if(!Locked){_dirty=true;_actionConfirm=false;}}
    private static string BankReason(string s)=>s switch{"conflict"=>"تعارض کلید یا سناریو","duplicate"=>"تکراری","similar"=>"مشابه؛ به بانک افزوده نشد","retired"=>"نسخهٔ بانکی از رده خارج شده؛ دوباره وارد بانک نشد",_=>"ظرفیت بانک پر است"};
    private Task CompareWithBank(Guid id)=>Run(async()=>_comparison=await Get<ExamDesignQuestion>($"{Root}/bank/{id:D}",_life.Token),inlineErrors:true);
    private void LoadForm(ExamDesignForm f,ExamDesignDetail? detail,int step)
    {
        _withdrawConfirm=false;_form=f;_detail=detail;_items=f.Items.ToList();_open=true;_step=step;_dirty=detail is null;
        _starts=DateInput(f.StartsUtc)??"";_ends=DateInput(f.EndsUtc)??"";_last=DateInput(f.LastStartUtc)??"";
        _tool="";_quick=null;_bank=null;_suggestions=[];_excerpt="";_aiMessage=null;_consent=false;_actionConfirm=false;_preview=false;_editor=null;
        _editingItem=null;_stemEditor=null;_removing=null;_readQuestion=false;_import=null;_copy=[];_reloadId=null;_suggestedPoints=null;
    }
    private void New(){_summary=null;_comparison=null;_stepTouched=false;ClearError();LoadForm(new(){Id=Guid.NewGuid(),Mode=ExamDesignMode.Center,Minutes=45,TargetPoints=20m},null,0);}
    private async Task Step(int index)
    {
        if (Busy || ModalOpen || _reloadId.HasValue || index<0 || index>=Steps.Length)return;
        _stepTouched=true;
        if (index>0 && !Locked && !BankOnly && string.IsNullOrWhiteSpace(_form.Title))
        { _step=0;ShowInlineError("ابتدا نام کوتاه آزمون را وارد کنید.");return; }
        _step=index;ClearError();await RememberStage();
    }
    private void ChangeRoute(ChangeEventArgs args)
    {
        if(Enum.TryParse<ExamDesignMode>(args.Value?.ToString(),out var mode))ChooseRoute(mode);
    }
    private void ChooseRoute(ExamDesignMode mode)
    {
        if (RouteLocked || Written || !Routes.Contains(mode) || _form.Mode==mode)return;
        _form.Mode=mode;MarkDirty();ClearError();
    }
    private void CloseModal(bool open)
    {
        if(open || Busy)return;
        var back=_editAi && _editor is not null;
        ClearEditor();_withdrawConfirm=false;_tool=back?"ai":"";_actionConfirm=false;_preview=false;_removing=null;ClearError();
    }
    private void ClearEditor(){_editor=null;_editingItem=null;_stemEditor=null;_editAi=false;_readQuestion=false;}
    private void Tool(string id)
    {
        if(Locked)return;
        _tool=id;_import=null;_quick=null;_copy=[];
        if(id!="ai")_consent=false;
        else if(_total>10){_total=5;_quotas=[1,2,1,1];}
        ClearError();
    }
    private bool QuotasValid=>_total>0 && _total<=(_tool=="ai"?10:200) && _quotas.All(q=>q is >=0 and <=200) && _quotas.Sum()==_total;
    private void Move(ExamDesignQuestion q,int step)
    {
        if (Locked || Busy)return;
        int from=_items.IndexOf(q);int to=from+step;if(from<0||to<0||to>=_items.Count)return;
        (_items[from],_items[to])=(_items[to],_items[from]);MarkDirty();
    }
    private void AskRemove(ExamDesignQuestion q){if(!Locked && !Busy){ClearError();_removing=q;}}
    private void RemoveItem(){if(!Locked && !Busy && _removing is {} q && _items.Remove(q))MarkDirty();_removing=null;}
    private void NewItem(){if(!Locked && _items.Count<200)Edit(new(){Id=Guid.NewGuid(),Options=Written?[]:new string?[4]},false);}
    private void ReviewAi(ExamDesignQuestion q)=>Edit(q,true);
    private void OpenQuestion(ExamDesignQuestion q){if(!Locked)Edit(q,false);else{ClearError();_editor=q;_readQuestion=true;}}
    private void Edit(ExamDesignQuestion q,bool ai)
    {
        if(Locked)return;
        ClearError();_editAi=ai;_readQuestion=false;_editingItem=q;_stemEditor=null;
        _editor=new(){Id=q.Id,BankId=q.BankId,OriginalNumber=q.OriginalNumber,Title=q.Title,WordLabel=q.WordLabel,Points=q.Points,Bloom=q.Bloom,Stem=q.Stem,Options=q.Options.ToArray(),Key=q.Key,Level=q.Level,Topic=q.Topic,
            ScenarioTitle=q.ScenarioTitle,Scenario=q.Scenario,KeepScenarioTogether=q.KeepScenarioTogether,Seconds=q.Seconds,Source=q.Source,Rationale=q.Rationale,TeacherEvidence=q.TeacherEvidence,
            Weight=q.Weight,Penalty=q.Penalty,Ai=q.Ai,AiReviewed=q.AiReviewed,BankCluster=q.BankCluster,ClusterSize=q.ClusterSize,BankOrigin=q.BankOrigin,AiOriginProof=q.AiOriginProof};
    }
    private int OptionLimit => _form.Mode == ExamDesignMode.Electronic ? 6 : 12;
    private static string Normalize(string? text)=>string.Join(" ",(text??"").Normalize(System.Text.NormalizationForm.FormKC)
        .Replace('ي','ی').Replace('ى','ی').Replace('ك','ک').Replace('\u200c',' ').Replace("\u200e","").Replace("\u200f","").Replace("\u0640","")
        .Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
    private static bool HasStem(string s)
    {
        if (string.IsNullOrWhiteSpace(s))return false;
        try { return !RichDocument.IsRich(s) || !string.IsNullOrWhiteSpace(RichDocument.Read(s,8000,false,out _,out _).Value); }
        catch (Exception e) when (e is FormatException or System.Xml.XmlException or ArgumentException){return false;}
    }
    private string? Problem(ExamDesignQuestion q)
    {
        if(!HasStem(q.Stem))return "متن سؤال را تکمیل کنید.";
        if (!Written)
        {
            if(q.Options.Length > OptionLimit)return "تعداد گزینه‌ها از سقف این مسیر بیشتر است.";
            if(q.Key is not int key || key<1 || key>q.Options.Length || string.IsNullOrWhiteSpace(q.Options[key-1]))return "گزینهٔ درست مشخص نیست.";
            var distinct=q.Options.Where(x=>!string.IsNullOrWhiteSpace(x)).Select(Normalize).ToArray();
            if(distinct.Length<2)return "حداقل دو گزینه لازم است.";
            if(distinct.Distinct().Count()!=distinct.Length)return "گزینه‌های تکراری را اصلاح کنید.";
            if(q.Options.Skip(4).Any(string.IsNullOrWhiteSpace))return "گزینهٔ اضافهٔ خالی را پر یا حذف کنید.";
        }
        if (string.IsNullOrWhiteSpace(q.ScenarioTitle)!=string.IsNullOrWhiteSpace(q.Scenario))return "عنوان و متن سناریو باید با هم وارد شوند.";
        if (q.Seconds is <1 or >14400 || q.Weight is <=0 or >100 || q.Penalty is <0 or >100 || q.Penalty>(q.Weight??1))return "زمان، وزن یا نمرهٔ منفی سؤال معتبر نیست.";
        return null;
    }
    private sealed record QuestionRow(ExamDesignQuestion Item,int Number,string? Issue);
    private QuestionRow[] ReviewRows()=>_items.Select((q,i)=>new QuestionRow(q,i+1,Problem(q) ?? (CenterFour?ExamDesignCenterPaper.QuestionIssue(q):null))).ToArray();
    private Task SaveItem()=>CommitItem(false);
    private Task SaveAndNext()=>CommitItem(true);
    private Task CommitItem(bool next)=>Run(async()=>
    {
        if(Locked || _readQuestion || _editor is not {} q || _stemEditor is null)throw new ArgumentException("ویرایشگر آماده نیست.");
        q.Stem=await _stemEditor.ReadStemAsync();
        if(!HasStem(q.Stem))throw new ArgumentException("متن سؤال را وارد کنید.");
        if(q.Points is decimal points && !ExamDesignCenterPaper.ValidPoints(points))throw new ArgumentException("بارم باید مثبت و حداکثر دو رقم اعشار داشته باشد.");
        if(_editAi)
        {
            if(Problem(q) is {} problem)throw new ArgumentException(problem);
            q.Ai=true;q.AiReviewed=true;
        }
        var i=_editingItem is {} prior ? _items.IndexOf(prior) : -1;
        if(_editingItem is {} old && i>=0)
        {
            foreach(var member in _items.Where(x=>!ReferenceEquals(x,old) && old.ScenarioTitle is not null && x.ScenarioTitle==old.ScenarioTitle && x.Scenario==old.Scenario))
            {if(string.Equals(q.ScenarioTitle,old.ScenarioTitle,StringComparison.Ordinal)){member.Scenario=q.Scenario;member.KeepScenarioTogether=q.KeepScenarioTogether;}}
            _items[i]=q;
        }
        else Append([q]);
        var ai=_editAi;
        if(ai && _editingItem is {} suggestion)_suggestions.Remove(suggestion);
        ClearEditor();MarkDirty();
        if(!ai)_tool="";
        if(next && !ai && _items.Count<200)NewItem();
        Snack.Add(next?"سؤال به طرح اضافه شد.":"تغییر سؤال در طرح اعمال شد؛ برای ثبت در سامانه، پیش‌نویس را ذخیره کنید.",Severity.Success);
    },inlineErrors:true);
    private void Append(IEnumerable<ExamDesignQuestion> source)
    {
        if(Locked)return;
        var batch=source.ToArray(); if(batch.Length+_items.Count>200)throw new ArgumentException("تعداد سؤال‌های طرح بیشتر از ۲۰۰ می‌شود.");
        _items.AddRange(batch);if(batch.Length>0)MarkDirty();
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
    private Task AddWord()=>Run(()=>{if(_import is {} i&&(i.UnresolvedTitles.Length==0||_acceptUnknown)){Append(i.Items);_import=null;_tool="";}return Task.CompletedTask;},inlineErrors:true);
    private Task OpenBank() { if (Locked || Busy) return Task.CompletedTask; _bank = null; _bankTab = ""; Tool("bank"); return LoadBank(1); }
    private Task FilterBank() { if (Busy) return Task.CompletedTask; _bankTab = ""; return LoadBank(1); }
    private Task SelectBankTab(string tab) { if (Busy || tab == _bankTab) return Task.CompletedTask; _bankTab = tab; return LoadBank(1); }
    private Task LoadBank(int page) => Run(async () =>
    {
        _bank = null;
        var qp = $"page={page}&term={Q(_filter)}";
        if (_bankTab.Length > 0) qp += $"&tab={Q(_bankTab)}";
        if (_levelFilter >= 0) qp += $"&difficulty={_levelFilter}";
        if (_scenarioFilter != "all") qp += $"&scenario={(_scenarioFilter == "yes" ? "true" : "false")}";
        if (Guid.TryParse(_originFilter,out var origin)) qp += $"&origin={origin:D}";
        _bank = await Get<ExamDesignBankPage>($"{Root}/bank?{qp}",_life.Token);
    },inlineErrors:true);
    private async Task ToggleBank(Guid id, bool selected)
    {
        try
        {
            await Run(async () =>
            {
                if (Locked || _tool != "bank") return;
                var existing = _items.FirstOrDefault(q => q.BankId == id);
                if (!selected)
                {
                    if (existing is null) return;
                    if (existing.KeepScenarioTogether && existing.BankCluster is Guid cluster)
                        _items.RemoveAll(q => q.BankId.HasValue && q.KeepScenarioTogether && q.BankCluster == cluster);
                    else _items.Remove(existing);
                    MarkDirty();
                    return;
                }
                if (existing is not null) return;
                var batch = await Get<ExamDesignQuestion[]>($"{Root}/bank/{id:D}/pick",_life.Token);
                Append(batch.Where(q => !_items.Any(x => x.BankId == q.BankId)));
            }, inlineErrors:true);
        }
        finally { _bankCheckVersion++; } // Restore the actual selection after a failed request or capacity check.
    }
    private Task InspectCopy()=>Run(async()=>{if(!Guid.TryParse(_sourceExam,out var id)||!McqLibrary().Any(x=>x.Id==id))throw new ArgumentException("آزمون مبدأ را انتخاب کنید.");_copy=(await Get<ExamDesignDetail>($"{Root}/copy/{id:D}",_life.Token)).Form.Items;},inlineErrors:true);
    private Task AddAllCopy()=>Run(()=>{Append(_copy);_copy=[];_tool="";return Task.CompletedTask;},inlineErrors:true);
    private Task AddFromCopy(ExamDesignQuestion q)=>Run(()=>
    {
        var set=q.KeepScenarioTogether && q.ScenarioTitle is not null ? _copy.Where(x=>x.ScenarioTitle==q.ScenarioTitle && x.Scenario==q.Scenario).ToArray():new[]{q};
        Append(set);_copy=_copy.Except(set).ToArray();return Task.CompletedTask;
    },inlineErrors:true);
    private ExamDesignQuotas Quota()=>new(_quotas[0],_quotas[1],_quotas[2],_quotas[3]);
    private Task Quick()=>Run(async()=>{_quick=null;_quick=await Send<ExamDesignQuickResult>("quick",new ExamDesignQuickInput(_total,Quota(),_items.Where(q=>q.BankId.HasValue).Select(q=>q.BankId!.Value).Distinct().ToArray(),_quickTopic,_includeScenarios));},inlineErrors:true);
    private Task AddQuick()=>Run(()=>{if(_quick is {} q){Append(q.Items);_quick=null;_tool="";}return Task.CompletedTask;},inlineErrors:true);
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
    private static DateTimeOffset? EditedDate(string value,DateTimeOffset? stored)=>Fa(value)==(DateInput(stored)??"")?stored:DateOrNull(value);
    private void SetStarts(string? value){_starts=value??"";MarkDirty();}
    private void SetLast(string? value){_last=value??"";MarkDirty();}
    private void SetEnds(string? value){_ends=value??"";MarkDirty();}
    private string? TimingIssue()
    {
        if (!HasAction)return null;
        try
        {
            var start=EditedDate(_starts,_form.StartsUtc);
            if(start is null || _form.Minutes is not (>=1 and <=240))return "برای این اقدام، تاریخ و ساعت آغاز و مدت آزمون را مشخص کنید.";
            if(_form.Mode==ExamDesignMode.Electronic)
            {
                var last=EditedDate(_last,_form.LastStartUtc);
                var end=_form.Timing==ExamDesignTiming.CommonEnd?EditedDate(_ends,_form.EndsUtc):null;
                if(last is null || last<=start || (_form.Timing==ExamDesignTiming.CommonEnd && (end is null || end<=start || last>end)))
                    return "مهلت شروع و پایان مشترک را با ساعت آغاز هماهنگ کنید.";
                if(_items.Any(q => q.Options is not { Length: >= 4 and <= 6 } || q.Options.Any(string.IsNullOrWhiteSpace) || Problem(q) is not null))
                    return "برای انتشار آنلاین، هر سؤال باید ۴ تا ۶ گزینهٔ پُر و متفاوت و یک پاسخ درست داشته باشد.";
                if(last<=DateTimeOffset.UtcNow)return "مهلت شروع باید پس از زمان فعلی باشد.";
            }
            return null;
        }
        catch(ArgumentException e){return e.Message;}
    }
    private async Task RequestSave()
    {
        if (Locked || Busy)return;
        if (!BankOnly && string.IsNullOrWhiteSpace(_form.Title))
        { _step=0;ShowInlineError("نام کوتاه آزمون را وارد کنید.");return; }
        if (_items.Count==0 || _items.Any(q=>Problem(q) is not null) || _suggestions.Count>0)
        {
            await Step(LayoutStage);
            if(_step==LayoutStage)ShowInlineError("برای ذخیره، موارد بخش کنترل را تکمیل کنید.");
            return;
        }
        var originalStep=_step;
        if (HasAction && _step!=FinalStage)
        {
            // Incomplete scheduling is allowed in a draft; malformed input is not.
            try
            {
                _=EditedDate(_starts,_form.StartsUtc);
                if(_form.Mode==ExamDesignMode.Electronic)
                {
                    _=EditedDate(_last,_form.LastStartUtc);
                    if(_form.Timing==ExamDesignTiming.CommonEnd)_=EditedDate(_ends,_form.EndsUtc);
                }
            }
            catch(ArgumentException e){await Step(FinalStage);ShowInlineError(e.Message);return;}
        }
        await Run(async()=>
        {
            _form.Items=_items.ToArray();
            _form.StartsUtc=BankOnly?null:EditedDate(_starts,_form.StartsUtc);
            _form.LastStartUtc=_form.Mode==ExamDesignMode.Electronic?EditedDate(_last,_form.LastStartUtc):null;
            _form.EndsUtc=_form.Mode==ExamDesignMode.Electronic && _form.Timing==ExamDesignTiming.CommonEnd?EditedDate(_ends,_form.EndsUtc):null;
            var saved=await Send<ExamDesignSaved>("save",_form); _summary=saved;_comparison=null;
            _dirty=false;_form.ExpectedRevision=saved.Revision;_reloadId=saved.Id;
            Snack.Add("پیش‌نویس ذخیره شد.",Severity.Success);
            await ReadBack(saved.Id,originalStep);
            await RememberStage();
        },inlineErrors:true);
    }
    private async Task ReadBack(Guid id,int step)
    {
        var d=await Get<ExamDesignDetail>($"{Root}/exam/{id:D}",_life.Token);
        LoadForm(d.Form,d,step);
    }
    private Task ReloadCommitted()=>Run(async()=>{if(_reloadId is Guid id)await ReadBack(id,_step);},inlineErrors:true);
    private bool CanAct=>!Locked && HasAction && (_form.Mode!=ExamDesignMode.Electronic || MayPublish)
        && _detail is {Row.State:ExamDesignState.Draft, Form.ExpectedRevision: not null} && !_dirty && _suggestions.Count==0 && TimingIssue() is null && CenterIssue is null;
    private bool CanWithdraw=>!ReadOnly && MayPublish && _reloadId is null &&
        _detail is { CanWithdrawPublication:true, Row.Mode:ExamDesignMode.Electronic, Row.State:ExamDesignState.Published, Row.StartsUtc: {} start } && DateTimeOffset.UtcNow<start;
    private void AskWithdraw(){if(!Busy && CanWithdraw){ClearError();_withdrawConfirm=true;}}
    private Task WithdrawPublication()=>Run(async()=>
    {
        if(!_withdrawConfirm || _detail is not {} d || d.Form.ExpectedRevision is not Guid revision)return;
        if(!CanWithdraw)throw new ArgumentException("مهلت بازگشت به ویرایش پایان یافته است؛ وضعیت آزمون را بازخوانی کنید.");
        await Send<ExamDesignRow>($"exam/{d.Row.Id:D}/action",new ExamDesignDecision(revision,"unpublish"));
        _withdrawConfirm=false;_reloadId=d.Row.Id;
        Snack.Add("آزمون از انتشار خارج شد. پس از ویرایش، آن را دوباره منتشر کنید.",Severity.Success);
        await ReadBack(d.Row.Id,1);
    },inlineErrors:true);
    private void ShowPreview(){ClearError();_printPreview=false;_preview=true;}
    private void ShowPrintPreview(){ClearError();_printPreview=true;_preview=true;}
    private void ConfirmAction(){if(CanAct){ClearError();_actionConfirm=true;}}
    private Task Act()=>Run(async()=>
    {
        if (!CanAct || !_actionConfirm || _detail is not {} d || d.Form.ExpectedRevision is not Guid revision)return;
        string action=d.Row.Mode==ExamDesignMode.Center?"submit":"publish";
        await Send<ExamDesignRow>($"exam/{d.Row.Id:D}/action",new ExamDesignDecision(revision,action));
        _actionConfirm=false;_reloadId=d.Row.Id;
        Snack.Add(d.Row.Mode==ExamDesignMode.Center?"ارسال برای بررسی ثبت شد.":"انتشار آزمون ثبت شد.",Severity.Success);
        await ReadBack(d.Row.Id,FinalStage);
    },inlineErrors:true);
    private string ModalTitle=>_withdrawConfirm?"بازگشت آزمون به ویرایش":_editor is not null?(_readQuestion?"مشاهدهٔ سؤال":_editAi?"بازبینی پیشنهاد هوش مصنوعی":_items.Contains(_editingItem!)?"ویرایش سؤال":"سؤال جدید"):
        _removing is not null?"برداشتن سؤال":_preview?(_printPreview?"پیش‌نمایش برگهٔ چاپی":"پیش‌نمایش نسخهٔ داوطلب"):_actionConfirm?$"تأیید {PrimaryAction}":_tool switch
        {"word"=>"ورود از Word","bank"=>"بانک سؤال","copy"=>"افزودن از آزمون قبلی","quick"=>"طراحی سریع","ai"=>"پیشنهاد هوش مصنوعی",_=>"افزودن از منابع دیگر"};
    public void Dispose(){_life.Cancel();_life.Dispose();}
}
