using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using GarimpoDaVezStudio.Data;

namespace GarimpoDaVezStudio.Services;

public sealed class TrendOpportunity
{
    public CatalogEntry Product { get; init; } = new();
    public int Relevance { get; init; }
    public string Explanation { get; init; } = "";
    public string ProductName => Product.Name;
    public string Category => Product.Category;
    public string Status => Product.Status;
    public string RelevanceLabel => Relevance + "/100";
}

/// <summary>
/// Nota editorial de RELEVÂNCIA TEXTUAL, não mede vendas, demanda ou comissão.
/// Não combina escalas heterogêneas de Google e Mercado Livre.
/// </summary>
public static class TrendOpportunityService
{
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal) {
        "para","de","do","da","dos","das","com","sem","em","no","na","nos","nas",
        "e","o","a","os","as","um","uma","mais","por","que","brasil",
        "melhor","melhores","como","qual","quais","2026","modelo","produto"
    };
    private static readonly Dictionary<string,string[]> Synonyms = new() {
        ["gamer"] = ["rgb", "setup", "jogos", "gaming"],
        ["decoracao"] = ["decorativo", "luminaria", "abajur", "quadros"],
        ["organizador"] = ["organizacao", "suporte", "prateleira"],
        ["quarto"] = ["cabeceira", "luminaria", "abajur"],
        ["cozinha"] = ["utensilio", "organizador"],
        ["led"] = ["iluminacao", "luminaria", "rgb"],
        ["beleza"] = ["maquiagem", "cosmetico", "perfume"],
        ["casa"] = ["lar", "domestico"],
    };

    private static string Normalize(string input)
    {
        var unicode = input.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(unicode.Length);
        foreach(var ch in unicode)
        {
            if(CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)continue;
            sb.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
        }
        return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
    }

    public static List<TrendOpportunity> Match(TrendSignal signal,
        CatalogRepository catalog, int limit=20)
    {
        var terms=Normalize(signal.Keyword).Split(' ',StringSplitOptions.RemoveEmptyEntries)
            .Where(x=>x.Length>=3 && !StopWords.Contains(x)).Distinct().Take(5).ToArray();
        if(terms.Length==0)return new();
        var synonyms=terms.SelectMany(x=>Synonyms.GetValueOrDefault(x) ?? [])
            .Distinct().ToArray();
        var allCandidates=new Dictionary<string,CatalogEntry>(StringComparer.OrdinalIgnoreCase);
        foreach(var word in terms.Concat(synonyms).Distinct().Take(12))
        {
            foreach(var entry in catalog.Search(word,45,includeHistorical:false))
                allCandidates.TryAdd(entry.Key,entry);
        }
        var matches=new List<TrendOpportunity>();
        foreach(var product in allCandidates.Values)
        {
            // O candidato existe localmente, mas pode ser apenas referência não verificada.
            var title=" "+Normalize(product.Name)+" ";
            var category=" "+Normalize(product.Category)+" ";
            var direct=terms.Count(t=>title.Contains(" "+t, StringComparison.Ordinal) ||
                title.Contains(" "+t+" ",StringComparison.Ordinal));
            var categoryMatches=terms.Count(t=>category.Contains(" "+t,StringComparison.Ordinal));
            var indirect=synonyms.Count(t=>title.Contains(" "+t,StringComparison.Ordinal));
            if(direct==0 && categoryMatches==0 && indirect==0)continue;
            int score=Math.Clamp((int)Math.Round(20.0+
                58.0*direct/terms.Length + 15.0*categoryMatches/terms.Length +
                Math.Min(12,indirect*4)),0,100);
            var reason=$"{direct} termo(s) do título, {categoryMatches} da categoria, "+
                $"{indirect} associação(ões) editorial(is).";
            matches.Add(new TrendOpportunity{Product=product,Relevance=score,Explanation=reason});
        }
        return matches.OrderByDescending(x=>x.Relevance)
            .ThenByDescending(x=>x.Product.LastVerifiedUtc.Length>0)
            .ThenBy(x=>x.Product.Name,StringComparer.OrdinalIgnoreCase)
            .Take(Math.Clamp(limit,1,100)).ToList();
    }
}
