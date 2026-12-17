using ReusableAccess.Contracts;

namespace ReusableAccess.Web.Academics;

internal static class ExamDesignLabels
{
    internal static string Level(ExamDesignLevel? x) => x switch { ExamDesignLevel.Easy=>"آسان",ExamDesignLevel.Medium=>"متوسط",ExamDesignLevel.Hard=>"سخت",ExamDesignLevel.VeryHard=>"دشوار",_=>"تعیین‌نشده" };
    internal static string Mode(ExamDesignMode x) => x switch { ExamDesignMode.Bank=>"طراحی بانک سؤال",ExamDesignMode.Electronic=>"آزمون الکترونیک در LMS",_=>"مرکز آزمون" };
    internal static string State(ExamDesignState s) => s switch { ExamDesignState.Draft=>"پیش‌نویس / نزد استاد",ExamDesignState.Published=>"منتشرشده",ExamDesignState.Faculty=>"دایرهٔ دانشکده",ExamDesignState.Center=>"در بررسی مرکز",ExamDesignState.Finalized=>"نهایی‌شده",_=>"لغوشده" };
    internal static string Held(ExamDesignHeld s) => s switch { ExamDesignHeld.Held=>"برگزار شد",ExamDesignHeld.NotHeld=>"برگزار نشد",_=>"هنوز ثبت نشده" };
}
