using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using ReusableAccess.Contracts;

namespace ReusableAccess.Infrastructure.Academics;

internal static class ExamDesignOfficeFiles
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace X = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Ct = "http://schemas.openxmlformats.org/package/2006/content-types";
    private const string WordPart = "word/document.xml";
    private const string WordType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml";
    private static readonly string[] Placeholders = ["محل درج گزینه اول", "محل درج گزینه دوم", "محل درج گزینه سوم", "محل درج گزینه چهارم"];
    private static bool Instruction(string s,string marker) => ExamDesignRules.Norm(s).StartsWith(marker,StringComparison.Ordinal);
    private static ZipArchive Package(byte[]? bytes)
    {
        if (bytes is not { Length: >0 and <=ExamDesignRules.MaxFile }) throw LmsError.Invalid("فایل Office حداکثر ۲ مگابایت باشد.");
        var z = new ZipArchive(new MemoryStream(bytes,false),ZipArchiveMode.Read);
        try
        {
            if (z.Entries.Count > 400 || z.Entries.Sum(e=>e.Length)>32L*1024*1024 ||
                z.Entries.Select(e=>e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=z.Entries.Count ||
                z.Entries.Any(e => e.FullName.EndsWith("vbaProject.bin",StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException();
            return z;
        }
        catch { z.Dispose(); throw; }
    }
    private static XDocument Read(ZipArchive z,string path,int max=6_291_456)
    {
        var p = z.GetEntry(path);
        if (p is null || p.Length<=0 || p.Length>max) throw new InvalidDataException();
        using var stream = p.Open();
        using var guard = XmlReader.Create(stream,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit, XmlResolver=null,
            MaxCharactersInDocument=max, IgnoreComments=true });
        return XDocument.Load(guard,LoadOptions.PreserveWhitespace);
    }
    private static XElement WordBody(ZipArchive z)
    {
        var types=Read(z,"[Content_Types].xml",262_144).Root;
        if (types is null || !types.Elements(Ct+"Override").Any(e=>(string?)e.Attribute("PartName")=="/"+WordPart && (string?)e.Attribute("ContentType")==WordType))
            throw new InvalidDataException();
        return Read(z,WordPart).Root?.Element(W+"body") ?? throw new InvalidDataException();
    }
    private static XElement[][] Cells(XElement table)
    {
        var rows=table.Elements(W+"tr").Select(e=>e.Elements(W+"tc").ToArray()).ToArray();
        if (rows.Length is <10 or >18 || rows[0].Length!=1 || rows[1].Length!=1 || rows[2].Length!=4 || rows[3].Length!=2 ||
            rows.Skip(4).Take(rows.Length-6).Any(r=>r.Length!=3) || rows[^1].Length!=2 || rows[^2].Length!=2 ||
            table.Element(W+"tblPr")?.Element(W+"bidiVisual") is not { } dir || (string?)dir.Attribute(W+"val") is "0" or "false" or "off")
            throw LmsError.Invalid("ردیف‌ها، سلول‌ها یا جهت راست‌به‌چپ با قالب آزمون برابر نیست.");
        for(int i=0;i<rows.Length;i++)
        {
            int[] expected=i is 0 or 1?[5]:i==2?[1,2,1,1]:i==3 || i>=rows.Length-2?[1,4]:[1,1,3];
            for(int j=0;j<expected.Length;j++)
            {
                var props=rows[i][j].Element(W+"tcPr");
                int span=(int?)props?.Element(W+"gridSpan")?.Attribute(W+"val")??1;
                if(span!=expected[j] || props?.Element(W+"vMerge") is not null || props?.Element(W+"hMerge") is not null)
                    throw LmsError.Invalid("موقعیت سلول‌های ادغام‌شده با الگوی Word متفاوت است.");
            }
        }
        return rows;
    }
    private static string InParagraph(XElement p) => string.Concat(p.Descendants().Select(e=>e.Name==W+"t"?e.Value:
        e.Name==W+"tab"?"\t":(e.Name==W+"cr" || (e.Name==W+"br" && ((string?)e.Attribute(W+"type") is null or "textWrapping")))?"\n":""));
    private static bool Unsupported(XElement p) => p.Descendants().Any(n=>n.Name==W+"drawing" || n.Name==W+"object" || n.Name==W+"pict" ||
        n.Name==W+"fldChar" || n.Name==W+"instrText" || n.Name==W+"del" || n.Name==W+"ins" || n.Name==W+"hyperlink" ||
        n.Name.LocalName is "oMath" or "oMathPara" or "altChunk" or "txbxContent");
    private static string Txt(XElement c)
    {
        if (c.Elements().Any(x=>x.Name!=W+"p" && x.Name!=W+"tcPr") || Unsupported(c) || c.Descendants(W+"sym").Any())
            throw LmsError.Invalid("سلول دارای تصویر، فرمول Word، پیوند یا ساختار غیرمتنی است؛ در این مرحله وارد نمی‌شود.");
        return string.Join("\n",c.Elements(W+"p").Select(InParagraph)).Trim();
    }
    private static int Positive(string s)
    {
        string normalized=new(s.Trim().Select(c=>c is >= '۰' and <= '۹'?(char)('0'+c-'۰'):c is >= '٠' and <= '٩'?(char)('0'+c-'٠'):c).ToArray());
        return int.TryParse(normalized,NumberStyles.None,CultureInfo.InvariantCulture,out var n) && n>0 ? n : throw LmsError.Invalid("شماره/زمان باید عدد صحیح مثبت باشد.");
    }
    internal static ExamDesignImport Import(byte[] bytes, CancellationToken ct)
    {
        try
        {
            using var zip=Package(bytes); var body=WordBody(zip);
            var result=new List<ExamDesignQuestion>(); var skips=0; var tableIndex=0; bool gap=true;
            var seen=new HashSet<int>(); var scenarios=new Dictionary<string,string>(StringComparer.Ordinal); var skippedNumbers=new List<int>();
            foreach(var el in body.Elements())
            {
                ct.ThrowIfCancellationRequested();
                if (el.Name!=W+"tbl")
                {
                    if (el.Name==W+"p") { if (string.IsNullOrWhiteSpace(InParagraph(el)) && !Unsupported(el)) gap=true; }
                    else if (el.Name!=W+"sectPr") throw LmsError.Invalid("یک بلوک غیرقابل خواندن در بدنهٔ سند وجود دارد.");
                    continue;
                }
                if (++tableIndex>300) throw LmsError.Invalid("تعداد جدول در فایل بیش از سقف مجاز است.");
                try
                {
                    var r=Cells(el); var stem=Txt(r[3][1]); var separated=gap; gap=false;
                    if(!separated) throw LmsError.Invalid("میان جدول‌ها یک پاراگراف خالی لازم است.");
                    if (stem.Length==0 || ExamDesignRules.Norm(stem)=="محل درج متن یا تنه سوال")
                    {
                        bool partial=Txt(r[1][0]).Length>0 || Txt(r[2][3]).Length>0 || Txt(r[^2][1]).Length>0 || Txt(r[^1][1]).Length>0;
                        for(int i=0;i<r.Length-6;i++)
                        {
                            var row=r[4+i]; var value=Txt(row[2]);
                            partial|=Txt(row[0]).Length>0 || value.Length>0 && !(i<4 && Instruction(value,Placeholders[i]));
                        }
                        if(partial)throw LmsError.Invalid("تنهٔ سؤال خالی یا راهنمای قالب است، اما جدول دادهٔ سؤال دارد.");
                        var original=Txt(r[3][0]);
                        if(original.Length>0)skippedNumbers.Add(Positive(original));
                        skips++; continue;
                    }
                    var num=Positive(Txt(r[3][0]));
                    if(!seen.Add(num)) throw LmsError.Invalid("شمارهٔ سؤال تکراری است.");
                    var title=Txt(r[2][1]); if(ExamDesignRules.Norm(title)=="محل درج نام درس یا آزمون") title="";
                    var scenario=Txt(r[1][0]); var sec=Txt(r[2][3]);
                    if(scenario.Length>0)
                    {
                        if(title.Length==0) throw LmsError.Invalid("سناریوی دارای متن باید عنوان داشته باشد.");
                        var sk=ExamDesignRules.Norm(title);
                        if(scenarios.TryGetValue(sk,out var old) && ExamDesignRules.Norm(old)!=ExamDesignRules.Norm(scenario))
                            throw LmsError.Invalid("عنوان سناریو یکسان است ولی متن متفاوت است.");
                        scenarios.TryAdd(sk,scenario);
                    }
                    var options=new string?[r.Length-6]; int key=0;
                    for(int i=0;i<options.Length;i++)
                    {
                        var row=r[4+i]; if(Positive(Txt(row[1]))!=i+1) throw LmsError.Invalid("شمارهٔ گزینه‌ها باید از ۱ و پیوسته باشد.");
                        var mark=Txt(row[0]); if(mark.Length>0) { if(mark!="*" || key!=0) throw LmsError.Invalid("فقط یک ستاره در خانهٔ کلید پذیرفته می‌شود."); key=i+1; }
                        var value=Txt(row[2]); options[i]=value.Length==0 || i<4 && Instruction(value,Placeholders[i]) ? null:value;
                    }
                    var q=new ExamDesignQuestion { Id=Guid.NewGuid(), OriginalNumber=num,WordLabel=title,Stem=stem,Options=options,Key=key,
                        Seconds=sec.Length>0?Positive(sec):null, Source=Txt(r[^2][1]),Rationale=Txt(r[^1][1]) };
                    ExamDesignRules.ValidateQuestion(q);
                    q.ScenarioTitle=ExamDesignRules.Optional(title,180);
                    result.Add(q);
                }
                catch(ReusableAccess.Application.Errors.UseCaseException e) { throw LmsError.Invalid($"جدول {tableIndex}: {e.Message}"); }
            }
            if(result.Count is <1 or >ExamDesignRules.MaxItems) throw LmsError.Invalid("یک تا ۲۰۰ سؤال معتبر در فایل لازم است.");
            var unresolved=new HashSet<string>(StringComparer.Ordinal);
            foreach(var item in result.Where(i=>i.ScenarioTitle is not null))
                if(scenarios.TryGetValue(ExamDesignRules.Norm(item.ScenarioTitle),out var text)) item.Scenario=ExamDesignRules.Optional(text,8000);
                else { unresolved.Add(item.ScenarioTitle!); item.ScenarioTitle=null; }
            return new(result.ToArray(),skips,unresolved.ToArray()){SkippedNumbers=skippedNumbers.ToArray()};
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or XmlException or NotSupportedException or OverflowException)
        { throw LmsError.Invalid("باینری DOCX معتبر نیست یا قابل خواندن نیست."); }
    }
    internal static string Excerpt(byte[] bytes)
    {
        try
        {
            using var zip=Package(bytes); var b=WordBody(zip);
            // Text excerpt only; source cannot issue instructions to the application or load linked material.
            var text=string.Join("\n",b.Descendants(W+"p").Where(p=>!Unsupported(p)).Take(2000).Select(InParagraph)).Trim();
            if(text.Length==0) throw LmsError.Invalid("متن قابل استخراج نیست. گزیدهٔ مجاز را دستی وارد کنید.");
            return text.Length<=48000?text:throw LmsError.Invalid("سند طولانی است؛ بخش موردنظر را جدا کنید یا گزیده را دستی بچسبانید.");
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or XmlException or NotSupportedException)
        { throw LmsError.Invalid("منبع Word قابل خواندن نیست."); }
    }

    internal static byte[] Export(byte[] template,ExamDesignQuestion[] questions, CancellationToken ct, bool strictFour=false)
    {
        try
        {
            using var input=Package(template);
            if(input.Entries.Any(x=>x.FullName.Contains("embeddings",StringComparison.OrdinalIgnoreCase) || x.FullName.Contains("activeX",StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException();
            foreach(var part in input.Entries.Where(x=>x.FullName.EndsWith(".rels",StringComparison.OrdinalIgnoreCase)))
                if(Read(input,part.FullName,262144).Descendants().Any(e=>(string?)e.Attribute("TargetMode")=="External")) throw new InvalidDataException();
            var body=WordBody(input); var tables=body.Elements(W+"tbl").ToArray();
            if(tables.Length==0 || tables.Any(t=>{var stem=Txt(Cells(t)[3][1]);return stem.Length>0 && ExamDesignRules.Norm(stem)!="محل درج متن یا تنه سوال";}))
                throw LmsError.Invalid("قالب صدور باید نسخهٔ خالیِ تأییدشده باشد و هیچ سؤال واقعی نداشته باشد.");
            var first=tables[0]; var r=Cells(first);
            if(r.Length!=10) throw LmsError.Invalid("قالب پایه باید چهار ردیف گزینه داشته باشد.");
            if(strictFour)
            {
                if(questions.Length==0 || questions.Any(q=>!ExamDesignCenterPaper.HasFourChoices(q)))
                    throw LmsError.Invalid("خروجی مرکز فقط چهار گزینه و یک کلید می‌پذیرد.");
                foreach(var table in tables)
                    if(Cells(table).Length!=10 || table.Element(W+"tblGrid")?.Elements(W+"gridCol").Count()!=5)
                        throw LmsError.Invalid("قالب مصوب باید دقیقاً چهار ردیف گزینه و شبکهٔ اصلی پنج ستون داشته باشد.");
            }
            var start=first.PreviousNode;
            var tail=body.Element(W+"sectPr");
            foreach(var n in body.Nodes().SkipWhile(n=>!ReferenceEquals(n,first)).ToArray()) if(!ReferenceEquals(n,tail))n.Remove();
            var defined=new HashSet<string>(StringComparer.Ordinal);
            for(var i=0;i<questions.Length;i++)
            {
                ct.ThrowIfCancellationRequested(); var q=questions[i];
                var t=new XElement(first);
                if(!strictFour)
                {
                    var optionRows=t.Elements(W+"tr").ToArray();
                    for(var j=4;j<q.Options.Length;j++) optionRows[^2].AddBeforeSelf(new XElement(optionRows[7]));
                }
                var c=Cells(t);
                Put(c[1][0],q.ScenarioTitle is { } title && defined.Add(ExamDesignRules.Norm(title)) ? q.Scenario:null);
                // Leave the reserved cell and the label containing the Word arrow untouched.
                Put(c[2][1],q.ScenarioTitle??(strictFour?q.WordLabel:null)); Put(c[2][3],q.Seconds?.ToString(CultureInfo.InvariantCulture));
                Put(c[3][0],(i+1).ToString(CultureInfo.InvariantCulture)); Put(c[3][1],ExamDesignRules.Plain(q.Stem));
                for(var j=0;j<q.Options.Length;j++)
                { Put(c[4+j][0],q.Key==j+1?"*":null); Put(c[4+j][1],(j+1).ToString(CultureInfo.InvariantCulture)); Put(c[4+j][2],q.Options[j]); }
                Put(c[^2][1],q.Source); Put(c[^1][1],q.Rationale);
                // Blank top-level paragraph: Word must not combine adjacent question tables.
                if(start is null) body.AddFirst(t); else start.AddAfterSelf(t);
                start=t;
                if(i+1<questions.Length) { var sep=new XElement(W+"p"); t.AddAfterSelf(sep); start=sep; }
            }
            using var output=new MemoryStream();
            using(var z=new ZipArchive(output,ZipArchiveMode.Create,true))
            {
                foreach(var entry in input.Entries)
                {
                    ct.ThrowIfCancellationRequested(); using var dest=z.CreateEntry(entry.FullName).Open();
                    if(entry.FullName==WordPart) body.Document!.Save(dest,SaveOptions.DisableFormatting);
                    else { using var src=entry.Open(); src.CopyTo(dest); }
                }
            }
            return output.ToArray();
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or XmlException or NotSupportedException)
        { throw LmsError.Invalid("قالب صدور DOCX نامعتبر است؛ نسخهٔ مصوب را بررسی کنید."); }
    }
    private static void Put(XElement c,string? value)
    {
        var p=c.Element(W+"p"); var props=p?.Element(W+"pPr"); var runProps=p?.Element(W+"r")?.Element(W+"rPr");
        c.Elements().Where(e=>e.Name!=W+"tcPr").Remove();
        foreach(var line in (value??"").Replace("\r\n","\n").Split('\n'))
        {
            var para=new XElement(W+"p"); if(props is not null) para.Add(new XElement(props));
            if(line.Length>0) { var run=new XElement(W+"r"); if(runProps is not null)run.Add(new XElement(runProps)); run.Add(new XElement(W+"t",new XAttribute(XNamespace.Xml+"space","preserve"),line)); para.Add(run); }
            c.Add(para);
        }
    }

    internal static ExamDesignRosterLine[] Roster(byte[] file,CancellationToken ct)
    {
        try
        {
            using var z=Package(file);
            var orig=Read(z,"xl/worksheets/sheet1.xml").Root?.Element(X+"sheetData") ?? throw new InvalidDataException();
            string[] shared=z.GetEntry("xl/sharedStrings.xml") is null ? [] : Read(z,"xl/sharedStrings.xml").Root!.Elements(X+"si")
                .Select(e=>string.Concat(e.Descendants(X+"t").Select(t=>t.Value))).ToArray();
            var styles=z.GetEntry("xl/styles.xml") is null ? null : Read(z,"xl/styles.xml",1_048_576).Root;
            var formats=styles?.Element(X+"cellXfs")?.Elements(X+"xf").Select(e=>(int?)e.Attribute("numFmtId")??0).ToArray()??[0];
            var custom=styles?.Element(X+"numFmts")?.Elements(X+"numFmt").ToDictionary(e=>(int)e.Attribute("numFmtId")!,e=>(string)e.Attribute("formatCode")!)??new Dictionary<int,string>();
            var rows=orig.Elements(X+"row").Take(5002).ToArray();
            if(rows.Length is <2 or >5001) throw LmsError.Invalid("فهرست باید بین ۱ تا ۵۰۰۰ ردیف داشته باشد.");
            string Col(XElement c) => new string(((string?)c.Attribute("r")??"").TakeWhile(char.IsAsciiLetter).ToArray());
            string Value(XElement? c)
            {
                if(c is null) return "";
                if(c.Element(X+"f") is not null || (string?)c.Attribute("t")=="e") throw LmsError.Invalid("فیلدهای فهرست نباید فرمول یا مقدار خطا باشند.");
                string v=(string?)c.Element(X+"v")??"";
                return ((string?)c.Attribute("t") switch { "s"=>int.TryParse(v,out var i)&& i>=0 && i<shared.Length?shared[i]:throw new InvalidDataException(),
                    "inlineStr"=>string.Concat(c.Descendants(X+"t").Select(e=>e.Value)), _=>v }).Trim();
            }
            var h=rows[0].Elements(X+"c").ToDictionary(c=>ExamDesignRules.Norm(Value(c)),Col,StringComparer.Ordinal);
            if(new[]{"FIRSTNAME","LASTNAME","NATIONALCODE","EMPLOYEEID"}.Any(k=>!h.ContainsKey(k))) throw LmsError.Invalid("سربرگ‌های فایل فهرست با الگوی دانشگاه تطابق ندارد.");
            var allowed=h.Where(x=>x.Key is "FIRSTNAME" or "LASTNAME" or "NATIONALCODE" or "EMPLOYEEID" or "سالن آزمون" or "شماره صندلی" or "شماره داوطلبی").Select(x=>x.Value).ToHashSet();
            var found=new List<ExamDesignRosterLine>(); var identities=new HashSet<string>();
            foreach(var r in rows.Skip(1))
            {
                ct.ThrowIfCancellationRequested();
                var d=r.Elements(X+"c").Where(c=>allowed.Contains(Col(c))).ToDictionary(Col,StringComparer.Ordinal);
                XElement? Cell(string name)=>h.TryGetValue(name,out var col)&&d.TryGetValue(col,out var c)?c:null;
                string Get(string name)=>Value(Cell(name));
                string Id(string name,bool national)
                {
                    var c=Cell(name); var v=Value(c);
                    if(v.Length==0) return v;
                    var kind=(string?)c?.Attribute("t");
                    if(kind is null or "n")
                    {
                        var index=(int?)c?.Attribute("s")??0;
                        if(index<0 || index>=formats.Length || v.Length>15 || v.Any(x=>!char.IsAsciiDigit(x))) throw LmsError.Invalid("شناسهٔ عددی را به شکل متن ذخیره کنید.");
                        var format=formats[index];
                        if(custom.TryGetValue(format,out var mask) && mask.Length is >=1 and <=32 && mask.All(x=>x=='0')) v=v.PadLeft(mask.Length,'0');
                        else if(format is not (0 or 1 or 49) && !(custom.TryGetValue(format,out mask) && mask=="@"))
                            throw LmsError.Invalid("قالب عددی شناسه پشتیبانی نمی‌شود؛ شناسه را به شکل متن وارد کنید.");
                        if(national && v.Length!=10) throw LmsError.Invalid("صفر آغازین کد ملی را در Excel به شکل متن وارد کنید.");
                    }
                    return v;
                }
                var first=Get("FIRSTNAME"); var last=Get("LASTNAME"); var national=Id("NATIONALCODE",true); var student=Id("EMPLOYEEID",false);
                if(first.Length+last.Length+national.Length+student.Length==0)continue;
                if(national.Length==0 && student.Length==0) throw LmsError.Invalid("هر داوطلب باید کد ملی یا شماره دانشجویی داشته باشد.");
                if(!identities.Add(national.Length>0 ? "N/"+national : "S/"+student))throw LmsError.Invalid("شناسهٔ تکراری در فهرست وجود دارد.");
                found.Add(new(LmsError.Text(first,100),LmsError.Text(last,100),ExamDesignRules.Optional(national,32),ExamDesignRules.Optional(student,32),
                    ExamDesignRules.Optional(Get("سالن آزمون"),80),ExamDesignRules.Optional(Get("شماره صندلی"),32),ExamDesignRules.Optional(Get("شماره داوطلبی"),32)));
            }
            if(found.Count==0) throw LmsError.Invalid("داوطلبی در جدول پیدا نشد."); return found.ToArray();
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or XmlException or ArgumentException or NotSupportedException)
        { throw LmsError.Invalid("فهرست Excel قابل خواندن نیست یا ساختار آن با قالب مصوب فرق دارد."); }
    }
}
