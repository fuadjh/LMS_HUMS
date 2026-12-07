namespace ReusableAccess.Web.Academics;

internal static class OnlineClassLabels
{
    internal static string State(string state) => state switch
    {
        "waiting" => "در انتظار ورود استاد", "live" => "در حال برگزاری", "away" => "استاد موقتاً در کلاس نیست",
        "stale" => "وضعیت اتصال به‌روز نیست", "ending" => "در حال پایان", "ended" => "برگزارشده", "cancelled" => "لغو یا منقضی شده", _ => "نامشخص"
    };
    internal static string Recording(string state) => state switch
    {
        "ready" => "ضبط آمادهٔ پخش است.", "protected" => "پخش تا تأیید حفاظت زیرساخت در دسترس نیست.",
        "processing" => "هنوز ضبطی در دسترس نیست؛ در صورت ضبط، پس از پردازش نمایش داده می‌شود.",
        "expired" => "مدت دسترسی به ضبط پایان یافته است.", _ => "ضبطی در دسترس نیست."
    };
}
