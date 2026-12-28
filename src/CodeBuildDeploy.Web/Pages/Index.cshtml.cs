using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using CodeBuildDeploy.Repositories;

namespace CodeBuildDeploy.Pages;

public class IndexModel(BlogNavigation navigation) : PageModel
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
}
