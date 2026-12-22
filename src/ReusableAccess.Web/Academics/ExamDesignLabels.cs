using ReusableAccess.Contracts;

namespace ReusableAccess.Web.Academics;

internal static class ExamDesignLabels
{
    internal static string Level(ExamDesignLevel? x) => x switch { ExamDesignLevel.Easy=>"آسان",ExamDesignLevel.Medium=>"متوسط",ExamDesignLevel.Hard=>"سخت",ExamDesignLevel.VeryHard=>"دشوار",_=>"تعیین‌نشده" };
    internal static string Mode(ExamDesignMode x) => x switch { ExamDesignMode.Bank=>"طراحی بانک سؤال",ExamDesignMode.Electronic=>"انتشار در ارائهٔ درس (تستی)",ExamDesignMode.Written=>"آزمون تشریحی چاپی",_=>"مرکز آزمون" };
    internal static string State(ExamDesignState s) => s switch { ExamDesignState.Draft=>"پیش‌نویس / نزد استاد",ExamDesignState.Published=>"منتشرشده",ExamDesignState.Faculty=>"دایرهٔ دانشکده",ExamDesignState.Center=>"در بررسی مرکز",ExamDesignState.Finalized=>"نهایی‌شده",_=>"لغوشده" };
    internal static string Held(ExamDesignHeld s) => s switch { ExamDesignHeld.Held=>"برگزار شد",ExamDesignHeld.NotHeld=>"برگزار نشد",_=>"هنوز ثبت نشده" };
    internal static string Question(ExamDesignQuestion q,int position)
    {
        if(!string.IsNullOrWhiteSpace(q.Title))return q.Title;
        var prefix=$"سؤال {LmsPage.Fa(position)}";
        try
        {
            var text=RichDocument.IsRich(q.Stem)?RichDocument.Read(q.Stem,8000,false,out _,out _).Value:q.Stem;
            var preview=string.Join(" ",text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries)).Trim();
            if(preview.Length==0)return prefix;
            var starts=System.Globalization.StringInfo.ParseCombiningCharacters(preview);
            return prefix+" · "+(starts.Length>65?preview[..starts[65]]+"…":preview);
        }
        catch(Exception e) when(e is FormatException or System.Xml.XmlException or ArgumentException){return prefix;}
    }
}
