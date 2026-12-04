using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using ReusableAccess.Application.Errors;

namespace ReusableAccess.Infrastructure.Academics;

// The same private location is used for transfer, validation of selected assets and authorized downloads.
internal sealed class LmsPrivateStorage(IConfiguration? config = null, IHostEnvironment? environment = null)
{
    internal string Root
    {
        get
        {
            var set = config?["Lms:PrivateFilesPath"];
            if (environment is null || string.IsNullOrWhiteSpace(set) && !environment.IsDevelopment())
                throw new UseCaseException(503, "محل خصوصی فایل پیکربندی نشده است.");
            if (!string.IsNullOrWhiteSpace(set) && !Path.IsPathFullyQualified(set))
                throw new UseCaseException(503, "مسیر خصوصی باید مطلق باشد.");
            var path = Path.GetFullPath(string.IsNullOrWhiteSpace(set) ? Path.Combine(environment.ContentRootPath, "App_Data", "Lms") : set);
            var web = Path.Combine(environment.ContentRootPath, "wwwroot");
            var relative = Path.GetRelativePath(web, path);
            if (relative == "." || (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
                throw new UseCaseException(503, "مخزن فایل باید خارج از پوشه عمومی باشد.");
            return path;
        }
    }

    internal string FilePath(Guid id) => Path.Combine(Root, id.ToString("N") + ".blob");
    internal string TempPath(Guid id) => Path.Combine(Root, id.ToString("N") + ".part");
    internal bool Exists(Guid id)
    {
        try { return File.Exists(FilePath(id)); }
        catch (UseCaseException) { return false; }
    }
}
