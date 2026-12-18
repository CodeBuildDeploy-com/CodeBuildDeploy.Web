using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using CodeBuildDeploy.Models;

namespace CodeBuildDeploy.Repositories;

public sealed record NavigationArticle(string Title, string UrlSlug, string? Badge);
public sealed record NavigationSection(string Name, string Description, NavigationArticle[] Articles);

public sealed class BlogNavigation(IBlogRepository repository, TimeProvider clock, ILogger<BlogNavigation> logger)
{
    private readonly SemaphoreSlim _refresh = new(1, 1);
    private IList<Post> _posts = [];
    private DateTimeOffset _refreshAt;

    public async Task<NavigationSection[]> GetSectionsAsync(CancellationToken cancellationToken)
    {
        await _refresh.WaitAsync(cancellationToken);
        try
        {
            if (clock.GetUtcNow() >= _refreshAt)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                try
                {
                    _posts = await repository.AllPostsAsync(timeout.Token);
                    _refreshAt = clock.GetUtcNow().AddMinutes(5);
                }
                catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException)
                {
                    logger.LogWarning(ex, "Could not refresh the blog menu. Using the last available posts.");
                    _refreshAt = clock.GetUtcNow().AddSeconds(30);
                }
            }
        }
        finally
        {
            _refresh.Release();
        }

        return BuildSections(_posts, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
    }

    public static NavigationSection[] BuildSections(IEnumerable<Post> posts, DateOnly today)
    {
        var cutoff = today.AddYears(-1);
        string? Badge(Post post)
        {
            if (DateOnly.FromDateTime(post.PostedOn) >= cutoff)
                return "New";

            if (post.Modified is DateTime modified)
            {
                var date = DateOnly.FromDateTime(modified);
                if (date >= cutoff && date <= today)
                    return "Updated";
            }

            return null;
        }

        return posts
            .Where(p => p.Published && DateOnly.FromDateTime(p.PostedOn) <= today
                && !string.IsNullOrWhiteSpace(p.Category?.Name)
                && !string.IsNullOrWhiteSpace(p.UrlSlug) && !string.IsNullOrWhiteSpace(p.Title))
            .GroupBy(p => p.Category.Name, StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.First().Category.Rank == null)
            .ThenBy(group => group.First().Category.Rank)
            .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => new NavigationSection(group.Key, group.First().Category.Description,
                group.OrderBy(p => p.Rank == null)
                    .ThenBy(p => p.Rank)
                    .ThenByDescending(p => p.PostedOn)
                    .ThenBy(p => p.Title, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(p => p.UrlSlug, StringComparer.Ordinal)
                    .Select(p => new NavigationArticle(p.Title, p.UrlSlug, Badge(p)))
                    .ToArray()))
            .ToArray();
    }
}
