using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using CodeBuildDeploy.Repositories;

namespace CodeBuildDeploy.Pages;

public class IndexModel(BlogNavigation navigation, IWebHostEnvironment environment) : PageModel
{
    [ViewData]
    public string Title { get; } = "CODE - BUILD - DEPLOY";

    [ViewData]
    public string Message { get; } = "Information source for software engineers and enthusiasts alike.\r\n";

    public RecentArticle[] Articles { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Articles = await navigation.GetRecentArticlesAsync(HttpContext.RequestAborted);
    }

    public string? GetCardImage(string content)
    {
        var files = environment.WebRootFileProvider;
        var directory = files.GetDirectoryContents("img/blog")
            .FirstOrDefault(file => file.IsDirectory && string.Equals(file.Name, content, StringComparison.OrdinalIgnoreCase));
        if (directory == null)
            return null;

        var images = files.GetDirectoryContents($"img/blog/{directory.Name}");
        var image = images.FirstOrDefault(file => !file.IsDirectory && string.Equals(file.Name, "card.png", StringComparison.OrdinalIgnoreCase))
            ?? images.FirstOrDefault(file => !file.IsDirectory && string.Equals(file.Name, "card.jpg", StringComparison.OrdinalIgnoreCase));

        return image == null ? null : $"~/img/blog/{directory.Name}/{image.Name}";
    }
}
