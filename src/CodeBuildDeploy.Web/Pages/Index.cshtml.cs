using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using CodeBuildDeploy.Repositories;

namespace CodeBuildDeploy.Pages;

public class IndexModel(BlogNavigation navigation) : PageModel
{
    private const int PageSize = 9;

    [ViewData]
    public string Title { get; } = "CODE - BUILD - DEPLOY";

    [ViewData]
    public string Message { get; } = "Information source for software engineers and enthusiasts alike.\r\n";

    public RecentArticle[] Articles { get; private set; } = [];
    public int PageNumber { get; private set; } = 1;
    public int TotalPages { get; private set; } = 1;

    public async Task OnGetAsync(int? pageNumber)
    {
        var articles = await navigation.GetRecentArticlesAsync(HttpContext.RequestAborted);
        TotalPages = Math.Max(1, (int)Math.Ceiling(articles.Length / (double)PageSize));
        PageNumber = Math.Clamp(pageNumber ?? 1, 1, TotalPages);
        Articles = articles.Skip((PageNumber - 1) * PageSize).Take(PageSize).ToArray();
    }
}
