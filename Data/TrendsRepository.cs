using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace GarimpoDaVezStudio.Data;

/// <summary>Tendência consultada ou cadastrada manualmente, sem projeção de vendas.</summary>
public sealed class TrendSignal
{
    public string Key { get; set; } = "";
    public string Keyword { get; set; } = "";
    public string Source { get; set; } = "manual";
    [System.Text.Json.Serialization.JsonPropertyName("search_url")]
    public string SearchUrl { get; set; } = "";
    public string Group { get; set; } = "";
    public int Rank { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("published_utc")]
    public string PublishedUtc { get; set; } = "";
    public string ObservedUtc { get; set; } = "";
    public string Note { get; set; } = "";
    public string SourceLabel => Source switch {
        "google_rss" => "Google Trends · BR",
        "meli_trends" => "Mercado Livre · BR",
        "pinterest_manual" => "Pinterest · anotação manual",
        _ => "CSV/manual"
    };
    public string RankLabel => Rank > 0 ? Rank.ToString(CultureInfo.InvariantCulture) : "—";

    public static string MakeKey(string source, string keyword)
    {
        var normalized = Regex.Replace(keyword.Trim().Normalize(NormalizationForm.FormKC)
            .ToLowerInvariant(), @"\s+", " ");
        return Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes(source + "|" + normalized)))[..32];
    }
}

/// <summary>Armazena apenas dados públicos autorizados e notas escritas pelo usuário.</summary>
public sealed class TrendsRepository
{
    private readonly string _connection;
    public TrendsRepository(string path) =>
        _connection = new SqliteConnectionStringBuilder {
            DataSource = path, Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();

    private SqliteConnection Open()
    {
        var db = new SqliteConnection(_connection);
        db.Open();
        using var pragma = db.CreateCommand();
        pragma.CommandText = "PRAGMA busy_timeout=5000;";
        pragma.ExecuteNonQuery();
        return db;
    }

    public void Initialize()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS trend_signals(
                key TEXT PRIMARY KEY,
                keyword TEXT NOT NULL,
                source TEXT NOT NULL,
                search_url TEXT NOT NULL DEFAULT '',
                group_label TEXT NOT NULL DEFAULT '',
                rank INTEGER NOT NULL DEFAULT 0,
                published_utc TEXT NOT NULL DEFAULT '',
                observed_utc TEXT NOT NULL DEFAULT '',
                note TEXT NOT NULL DEFAULT ''
            );
            CREATE INDEX IF NOT EXISTS ix_trend_source ON trend_signals(source);
            CREATE INDEX IF NOT EXISTS ix_trend_keyword ON trend_signals(keyword COLLATE NOCASE);
            """;
        cmd.ExecuteNonQuery();
    }

    public int Upsert(IEnumerable<TrendSignal> signals)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO trend_signals(key,keyword,source,search_url,group_label,rank,
                                      published_utc,observed_utc,note)
            VALUES($key,$keyword,$source,$url,$group,$rank,$published,$observed,$note)
            ON CONFLICT(key) DO UPDATE SET
                search_url=CASE WHEN excluded.search_url!='' THEN excluded.search_url ELSE trend_signals.search_url END,
                group_label=CASE WHEN excluded.group_label!='' THEN excluded.group_label ELSE trend_signals.group_label END,
                rank=CASE WHEN excluded.rank>0 THEN excluded.rank ELSE trend_signals.rank END,
                published_utc=CASE WHEN excluded.published_utc!='' THEN excluded.published_utc ELSE trend_signals.published_utc END,
                observed_utc=excluded.observed_utc,
                note=CASE WHEN excluded.note!='' THEN excluded.note ELSE trend_signals.note END
            """;
        string[] args = ["$key","$keyword","$source","$url","$group","$rank",
            "$published","$observed","$note"];
        foreach (var arg in args) cmd.Parameters.Add(new SqliteParameter(arg, DBNull.Value));
        int affected = 0;
        string now = DateTime.UtcNow.ToString("O");
        foreach (var signal in signals)
        {
            if (string.IsNullOrWhiteSpace(signal.Keyword)) continue;
            var keyword = Regex.Replace(signal.Keyword.Trim(), @"\s+", " ");
            if (keyword.Length < 3 || keyword.Length > 180)
                throw new InvalidDataException("Termo de tendência deve ter entre 3 e 180 caracteres.");
            if (signal.Source is not ("google_rss" or "meli_trends" or
                "pinterest_manual" or "csv_manual"))
                throw new InvalidDataException("Fonte de tendência não permitida.");
            signal.Key = TrendSignal.MakeKey(signal.Source, keyword);
            object[] values = [signal.Key,keyword,signal.Source,signal.SearchUrl,
                signal.Group,Math.Clamp(signal.Rank,0,500),
                signal.PublishedUtc,now,signal.Note[..Math.Min(signal.Note.Length,600)]];
            for (int i=0;i<args.Length;i++) cmd.Parameters[args[i]].Value=values[i];
            cmd.ExecuteNonQuery();
            affected++;
            if (affected > 5000)
                throw new InvalidDataException("Limite de 5 mil tendências por importação.");
        }
        transaction.Commit();
        return affected;
    }

    public List<TrendSignal> Search(string term = "", int limit = 250)
    {
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText = """
            SELECT key,keyword,source,search_url,group_label,rank,published_utc,observed_utc,note
            FROM trend_signals
            WHERE keyword LIKE $term OR source LIKE $term OR group_label LIKE $term
            ORDER BY observed_utc DESC, CASE WHEN rank=0 THEN 9999 ELSE rank END
            LIMIT $limit
            """;
        cmd.Parameters.AddWithValue("$term", "%"+term.Trim()[..Math.Min(term.Trim().Length,100)]+"%");
        cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit,1,500));
        var result = new List<TrendSignal>();
        using var reader = cmd.ExecuteReader();
        while(reader.Read()) result.Add(new TrendSignal {
            Key=reader.GetString(0), Keyword=reader.GetString(1), Source=reader.GetString(2),
            SearchUrl=reader.GetString(3),Group=reader.GetString(4),
            Rank=reader.GetInt32(5),PublishedUtc=reader.GetString(6),
            ObservedUtc=reader.GetString(7),Note=reader.GetString(8)
        });
        return result;
    }

    public int Count()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText="SELECT count(*) FROM trend_signals";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }
}
