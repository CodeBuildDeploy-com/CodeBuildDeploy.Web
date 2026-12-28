using System;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;

using CodeBuildDeploy.Models;
using CodeBuildDeploy.Repositories;

namespace CodeBuildDeploy.Pages.Blog;

public class ViewBlogEntryModel : PageModel
{
    private readonly ILogger<ViewBlogEntryModel> _logger;

    private readonly IBlogRepository _blogsRepository;
    private readonly BlogNavigation _navigation;
    private readonly TimeProvider _clock;

    [ViewData]
    public string Title { get; private set; } = "";

    [ViewData]
    public string Message { get; private set; }

    [BindProperty(SupportsGet = true)]
    public Post? Post { get; set; }

    public RecentArticle[] RelatedArticles { get; private set; } = [];

    public string? ModifiedAge
    {
        get
        {
            if (Post?.Modified is not { } modified)
                return null;

            var today = DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime);
            var modifiedDate = DateOnly.FromDateTime(modified);
            return modifiedDate <= today ? FormatModifiedAge(modifiedDate, today) : null;
        }
    }

    public ViewBlogEntryModel(ILogger<ViewBlogEntryModel> logger, IBlogRepository blogsRepository,
        BlogNavigation navigation, TimeProvider clock)
    {
        _logger = logger;
        _blogsRepository = blogsRepository;
        _navigation = navigation;
        _clock = clock;
    }

    public async Task<IActionResult> OnGetAsync(string urlSlug)
    {
        if (string.IsNullOrEmpty(urlSlug))
        {
            return RedirectToPage("/Index");
        }
        else
        {
            Post = await _blogsRepository.PostByUrlSlugAsync(urlSlug);
            if (Post == null)
            {
                return NotFound();
            }

            Title = Post.Title;
            Message = Post.Description;
            RelatedArticles = await _navigation.GetRelatedArticlesAsync(Post, HttpContext.RequestAborted);

            _logger.LogInformation("Viewing Blog: '{0}'", Post.Title);

            return Page();
        }
    }

    private static string FormatModifiedAge(DateOnly modified, DateOnly today)
    {
        if (modified == today)
            return "today";

        var totalMonths = (today.Year - modified.Year) * 12 + today.Month - modified.Month;
        if (modified.AddMonths(totalMonths) > today)
            totalMonths--;

        var (years, months) = Math.DivRem(totalMonths, 12);
        if (years > 0)
        {
            var yearLabel = FormatUnit(years, "year");
            return months == 0 ? $"{yearLabel} ago" : $"{yearLabel} and {FormatUnit(months, "month")} ago";
        }

        var days = today.DayNumber - modified.AddMonths(totalMonths).DayNumber;
        if (months == 0)
            return $"{FormatUnit(days, "day")} ago";

        var monthLabel = FormatUnit(months, "month");
        return days == 0 ? $"{monthLabel} ago" : $"{monthLabel} and {FormatUnit(days, "day")} ago";
    }

    private static string FormatUnit(int count, string unit) => $"{count} {unit}{(count == 1 ? "" : "s")}";
}
