namespace DarAtlas.Core.Services;

/// <summary>Une page de résultats : les lignes affichées + les informations de pagination.</summary>
public class PagedResult<T>
{
    public List<T> Items { get; set; } = new List<T>();
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int Total { get; set; }

    public int TotalPages
    {
        get
        {
            int pages = (Total + PageSize - 1) / PageSize;
            return pages < 1 ? 1 : pages;
        }
    }

    public bool HasPrevious { get { return Page > 1; } }
    public bool HasNext { get { return Page < TotalPages; } }
    public int From { get { return Total == 0 ? 0 : (Page - 1) * PageSize + 1; } }
    public int To { get { return Math.Min(Total, Page * PageSize); } }
}

public static class Paging
{
    /// <summary>Découpe une liste en pages.</summary>
    public static PagedResult<T> ToPaged<T>(this IEnumerable<T> source, int page, int pageSize)
    {
        List<T> all = source.ToList();
        var result = new PagedResult<T> { PageSize = pageSize < 1 ? 1 : pageSize, Total = all.Count };

        if (page < 1) page = 1;
        if (page > result.TotalPages) page = result.TotalPages;
        result.Page = page;

        result.Items = all.Skip((page - 1) * result.PageSize).Take(result.PageSize).ToList();
        return result;
    }

    /// <summary>
    /// Trie une liste selon le nom d'une propriété (ex. "CheckIn").
    /// Utilisé quand on clique sur l'en-tête d'une colonne.
    /// </summary>
    public static List<T> SortBy<T>(List<T> rows, string propertyName, bool descending)
    {
        var property = typeof(T).GetProperty(propertyName);
        if (property == null) return rows;

        if (descending)
            return rows.OrderByDescending(r => property.GetValue(r)).ToList();
        return rows.OrderBy(r => property.GetValue(r)).ToList();
    }
}
