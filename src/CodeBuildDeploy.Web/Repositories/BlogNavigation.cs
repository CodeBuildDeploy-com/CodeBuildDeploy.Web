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
public sealed record RecentArticle(Post Post, DateTime Date, string? Badge);

public sealed class BlogNavigation(IBlogRepository repository, TimeProvider clock, ILogger<BlogNavigation> logger)
{
    private readonly SemaphoreSlim _refresh = new(1, 1);
    private IList<Post> _posts = [];
    private DateTimeOffset _refreshAt;

    public async Task<NavigationSection[]> GetSectionsAsync(CancellationToken cancellationToken)
    {
        var posts = await GetPostsAsync(cancellationToken);
        return BuildSections(posts, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
    }

    public async Task<RecentArticle[]> GetRecentArticlesAsync(CancellationToken cancellationToken)
    {
        var posts = await GetPostsAsync(cancellationToken);
        return BuildRecentArticles(posts, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
    }

    public async Task<RecentArticle[]> GetRelatedArticlesAsync(Post currentPost, CancellationToken cancellationToken)
    {
        var posts = await GetPostsAsync(cancellationToken);
        return BuildRelatedArticles(currentPost, posts, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
    }

    private async Task<IList<Post>> GetPostsAsync(CancellationToken cancellationToken)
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
                    logger.LogWarning(ex, "Could not refresh the blog posts. Using the last available posts.");
                    _refreshAt = clock.GetUtcNow().AddSeconds(30);
                }
            }

            return _posts;
        }
        finally
        {
            _refresh.Release();
        }
    }

    public static NavigationSection[] BuildSections(IEnumerable<Post> posts, DateOnly today)
    {
        return PublishedArticles(posts, today)
            .Where(p => !string.IsNullOrWhiteSpace(p.Category?.Name))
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
                    .Select(p => new NavigationArticle(p.Title, p.UrlSlug, GetBadge(p, today)))
                    .ToArray()))
            .ToArray();
    }

    public static RecentArticle[] BuildRecentArticles(IEnumerable<Post> posts, DateOnly today)
    {
        return PublishedArticles(posts, today)
            .Select(p => new RecentArticle(p, GetLatestDate(p, today), GetBadge(p, today)))
            .OrderByDescending(article => article.Date)
            .ThenByDescending(article => article.Post.PostedOn)
            .ThenBy(article => article.Post.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(article => article.Post.UrlSlug, StringComparer.Ordinal)
            .Take(12)
            .ToArray();
    }

    public static RecentArticle[] BuildRelatedArticles(Post currentPost, IEnumerable<Post> posts, DateOnly today)
    {
        var tags = currentPost.Tags?.Select(tag => tag.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
        var categoryName = currentPost.Category?.Name;

        return PublishedArticles(posts, today)
            .Where(post => !string.Equals(post.UrlSlug, currentPost.UrlSlug, StringComparison.OrdinalIgnoreCase))
            .Select(post => new
            {
                Post = post,
                MatchingTags = post.Tags?.Select(tag => tag.Name).Intersect(tags, StringComparer.OrdinalIgnoreCase).Count() ?? 0,
                SameCategory = !string.IsNullOrWhiteSpace(categoryName)
                    && string.Equals(post.Category?.Name, categoryName, StringComparison.OrdinalIgnoreCase),
                Date = GetLatestDate(post, today)
            })
            .Where(article => article.MatchingTags > 0 || article.SameCategory)
            .OrderByDescending(article => article.MatchingTags)
            .ThenByDescending(article => article.Date)
            .ThenByDescending(article => article.Post.PostedOn)
            .ThenBy(article => article.Post.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(article => article.Post.UrlSlug, StringComparer.Ordinal)
            .DistinctBy(article => article.Post.UrlSlug, StringComparer.OrdinalIgnoreCase)
            .Take(3)
            .Select(article => new RecentArticle(article.Post, article.Date, GetBadge(article.Post, today)))
            .ToArray();
    }

    private static IEnumerable<Post> PublishedArticles(IEnumerable<Post> posts, DateOnly today)
    {
        return posts.Where(p => p.Published && DateOnly.FromDateTime(p.PostedOn) <= today
            && !string.IsNullOrWhiteSpace(p.UrlSlug) && !string.IsNullOrWhiteSpace(p.Title));
    }

    private static DateTime GetLatestDate(Post post, DateOnly today)
    {
        return post.Modified is DateTime modified && modified > post.PostedOn
            && DateOnly.FromDateTime(modified) <= today ? modified : post.PostedOn;
    }

    private static string? GetBadge(Post post, DateOnly today)
    {
        var cutoff = today.AddYears(-1);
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
}
