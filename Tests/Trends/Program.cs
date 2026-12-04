using GarimpoDaVezStudio.Data;
using GarimpoDaVezStudio.Services;
using System.Text.Json;

var folder=Path.Combine(Path.GetTempPath(),"gdv-trends-tests-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(folder);
int checks=0;
void Check(bool assertion,string label)
{
    checks++;
    if(!assertion)throw new Exception("FALHA: "+label);
}
try
{
    var path=Path.Combine(folder,"radar.sqlite");
    var repo=new TrendsRepository(path);
    repo.Initialize();
    Check(repo.Count()==0,"Tabela independente, inicialização limpa.");
    repo.Upsert([
        new TrendSignal{Keyword="Decoração de quarto gamer",Source="pinterest_manual",
            Group="Observação manual"},
        new TrendSignal{Keyword="Luminária LED RGB",Source="meli_trends",
            Group="Maior crescimento",Rank=1,SearchUrl=
            "https://lista.mercadolivre.com.br/luminaria-led-rgb"},
        new TrendSignal{Keyword="Organizador de mesa",Source="google_rss",
            Group="Em alta",Rank=4}
    ]);
    Check(repo.Count()==3,"Três tendências de origens separadas.");
    repo.Upsert([new TrendSignal{Keyword="LUMINÁRIA LED RGB",Source="meli_trends",
        Group="Mais populares",Rank=42}]);
    Check(repo.Count()==3,"Deduplicação por origem e texto normalizado.");
    Check(repo.Search("RGB").Single().Rank==42,"Atualização de posição oficial.");
    Check(repo.Search("Pinterest").Single().Source=="pinterest_manual",
        "Fonte manual indicada sem métricas oficiais.");
    Check(repo.Search("LED").Single().SourceLabel.Contains("Mercado Livre"),
        "Rótulo humano identifica a origem.");
    var invalid=false;
    try{repo.Upsert([new TrendSignal{Keyword="Luminária",Source="pinterest_api"}]);}
    catch(InvalidDataException){invalid=true;}
    Check(invalid && repo.Count()==3,"Sem atribuir fonte Pinterest API não autorizada.");

    var catalogue=new CatalogRepository(path);
    catalogue.Initialize();
    catalogue.UpsertBatch([
        new CatalogEntry{Kind="offline",Origin="csv",Name="Luminária gamer LED RGB",
            Category="Iluminação",SourceFile="produtos_br.csv"},
        new CatalogEntry{Kind="offline",Origin="csv",Name="Organizador de cabos de mesa",
            Category="Acessórios"},
        new CatalogEntry{Kind="offline",Origin="csv",Name="Decoración gamer de pared",
            Category="MeLi 2019 / HOME",SourceFile="meli_2019_es_12000.csv"}
    ]);
    var trend=repo.Search("quarto").Single();
    var matches=TrendOpportunityService.Match(trend,catalogue);
    Check(matches.Any(x=>x.Product.Name=="Luminária gamer LED RGB"),
        "Cruza termos com sinônimos editoriais.");
    Check(matches.All(x=>!x.Product.Category.StartsWith("MeLi 2019")),
        "Não recomenda referências espanholas históricas.");
    Check(matches.All(x=>x.Relevance is >=0 and <=100),
        "Nota local de relevância entre 0 e 100.");
    Check(matches.All(x=>x.Explanation.Contains("termo(s)")),
        "Explicação transparente dos critérios.");
    var score=matches.Single(x=>x.Product.Name=="Luminária gamer LED RGB").Relevance;
    Check(score<100,"Não confunde semelhança textual com venda garantida.");
    var csv=Path.Combine(folder,"termos.csv");
    File.WriteAllText(csv,"Termo;Observação\nAbajur artesanal;Acompanhar no Pinterest\n"+
        "Luminária LED RGB;Outro termo sem métricas\n");
    Check(TrendCsvService.Import(repo,csv)==2,"Importa termos em CSV, separados por ponto e vírgula.");
    Check(repo.Count()==5,"CSV fica em fonte distinta de MeLi ou Google.");
    Check(repo.Search("Abajur")[0].Source=="csv_manual",
        "Importação nunca se passa por endpoint oficial.");
    Check(TrendCsvService.Import(repo,csv)==2 && repo.Count()==5,
        "Reimportação CSV sem duplicação.");
    var badCsv=Path.Combine(folder,"errado.csv");
    File.WriteAllText(badCsv,"Preço;Ano\n12;2026\n");
    invalid=false;
    try{TrendCsvService.Import(repo,badCsv);}
    catch(InvalidDataException){invalid=true;}
    Check(invalid && repo.Count()==5,"Cabeçalho CSV inválido não altera banco.");
    var json=JsonSerializer.Deserialize<TrendBridgeResponse>(
        """{"ok":true,"origin":"google_rss_br","items":[{"keyword":"Abajur","source":"google_rss","group":"Em alta","rank":1,"search_url":"https://trends.google.com/trending?geo=BR","published_utc":"2026-12-04T00:00:00+00:00"}]}""",
        new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;
    Check(json.Items[0].SearchUrl.StartsWith("https://trends.google.com"),
        "Contrato Python JSON: search_url.");
    Check(json.Items[0].PublishedUtc.StartsWith("2026-12-04"),
        "Contrato Python JSON: published_utc.");
    Console.WriteLine($"Radar de Tendências: {checks} verificações aprovadas.");
    return 0;
}
finally{try{Directory.Delete(folder,true);}catch(IOException){}}
