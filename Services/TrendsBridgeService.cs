using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GarimpoDaVezStudio.Data;

namespace GarimpoDaVezStudio.Services;

public sealed class TrendBridgeResponse
{
    public bool Ok { get; set; }
    public string Error { get; set; } = "";
    public string Origin { get; set; } = "";
    public string Warning { get; set; } = "";
    [JsonPropertyName("observed_utc")]
    public string ObservedUtc { get; set; } = "";
    public List<TrendSignal> Items { get; set; } = new();
}

public static class TrendsBridgeService
{
    private static readonly JsonSerializerOptions JsonOptions = new() {
        PropertyNameCaseInsensitive = true
    };

    public static Task<TrendBridgeResponse> GoogleBrazilAsync() =>
        ExecuteAsync("google", "", "");

    public static Task<TrendBridgeResponse> MercadoLivreBrazilAsync(string root, string category = "") =>
        ExecuteAsync("meli", root, category);

    private static async Task<TrendBridgeResponse> ExecuteAsync(
        string action, string repository, string category)
    {
        if (action == "meli" && !MercadoLivreBridgeService.ValidRepository(repository))
            throw new InvalidOperationException(
                "Configure a pasta Python garimpo-da-vez na aba 02 antes de consultar as tendências do Mercado Livre.");

        var script=Path.Combine(AppContext.BaseDirectory, "integration", "trends_bridge.py");
        if(!File.Exists(script))throw new FileNotFoundException("Coletor de tendências não instalado.",script);
        var python=action=="meli"
            ? Path.Combine(repository,".venv","Scripts","python.exe") : "";
        if(!File.Exists(python))python="python";
        var start=new ProcessStartInfo(python) {
            WorkingDirectory=action=="meli" ? repository : AppContext.BaseDirectory,
            RedirectStandardOutput=true,RedirectStandardError=true,
            UseShellExecute=false,CreateNoWindow=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
        };
        start.ArgumentList.Add("-X");start.ArgumentList.Add("utf8");
        start.ArgumentList.Add(script);
        start.ArgumentList.Add("--action");start.ArgumentList.Add(action);
        if(action=="meli"){
            start.ArgumentList.Add("--root");start.ArgumentList.Add(repository);
            if(category.Length>0){
                start.ArgumentList.Add("--category");start.ArgumentList.Add(category);
            }
        }
        using var process=Process.Start(start) ??
            throw new InvalidOperationException("Python não encontrado. Instale Python 3.12+.");
        using var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(50));
        try
        {
            var stdout=process.StandardOutput.ReadToEndAsync(cancel.Token);
            var stderr=process.StandardError.ReadToEndAsync(cancel.Token);
            await process.WaitForExitAsync(cancel.Token);
            var body=await stdout;
            _=await stderr; // Não exibir logs potencialmente sensíveis do OAuth.
            if(body.Length>250_000)
                throw new InvalidOperationException("Coletor retornou dados demais.");
            var response=JsonSerializer.Deserialize<TrendBridgeResponse>(body,JsonOptions) ??
                throw new InvalidOperationException("Coletor não retornou JSON válido.");
            if(!response.Ok || process.ExitCode!=0)
                throw new InvalidOperationException(response.Error.Length>0
                    ? response.Error : "Consulta de tendências não autorizada ou indisponível.");
            if(response.Items.Count>50)
                throw new InvalidOperationException("Limite de tendências excedido.");
            foreach(var item in response.Items)
            {
                if(item.Source is not ("google_rss" or "meli_trends"))
                    throw new InvalidOperationException("Coletor informou origem inválida.");
            }
            return response;
        }
        catch(OperationCanceledException)
        {
            if(!process.HasExited)process.Kill(entireProcessTree:true);
            throw new TimeoutException("Consulta excedeu 50 segundos; tente outra fonte.");
        }
    }
}
