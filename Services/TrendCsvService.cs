using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using GarimpoDaVezStudio.Data;
using Microsoft.VisualBasic.FileIO;

namespace GarimpoDaVezStudio.Services;

/// <summary>
/// Importação voluntária de termos: não atribui fonte oficial nem volume
/// de pesquisa a um CSV arbitrário.
/// </summary>
public static class TrendCsvService
{
    private static string Header(string text)
    {
        var normalized=text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        return new string(normalized.Where(c =>
            CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark &&
            char.IsLetterOrDigit(c)).ToArray());
    }

    public static int Import(TrendsRepository repo,string path)
    {
        if(!File.Exists(path) || Path.GetExtension(path).ToLowerInvariant()!=".csv")
            throw new InvalidDataException("Selecione um arquivo CSV existente.");
        var length=new FileInfo(path).Length;
        if(length==0 || length>4_000_000)
            throw new InvalidDataException("CSV vazio ou maior que 4 MB.");
        var entries=new List<TrendSignal>();
        using var input=new StreamReader(path,Encoding.UTF8,detectEncodingFromByteOrderMarks:true);
        var first=input.ReadLine() ?? "";
        char delimiter=first.Contains(';')?';':first.Contains('\t')?'\t':',';
        using var parser=new TextFieldParser(path,Encoding.UTF8,detectEncoding:true);
        parser.TextFieldType=FieldType.Delimited;
        parser.SetDelimiters(delimiter.ToString());
        parser.HasFieldsEnclosedInQuotes=true;
        var columns=parser.ReadFields() ?? [];
        int index=Array.FindIndex(columns,c=>new[]{
            "termo","palavrachave","keyword","title","nome","pesquisa",
            "pesquisasemalta","trendingsearches","searchterm","trend"
        }.Contains(Header(c)));
        if(index<0)throw new InvalidDataException(
            "O CSV precisa conter coluna Termo, Palavra-chave ou Keyword.");
        int noteIndex=Array.FindIndex(columns,c=>new[]{"observacao","nota","notes"}
            .Contains(Header(c)));
        while(!parser.EndOfData)
        {
            if(entries.Count>=2000)throw new InvalidDataException(
                "Limite de 2.000 linhas por arquivo de tendências.");
            var cells=parser.ReadFields() ?? [];
            if(index>=cells.Length || string.IsNullOrWhiteSpace(cells[index]))continue;
            var term=Regex.Replace(cells[index].Trim(),@"\s+"," ");
            if(term.Length<3 || term.Length>180)continue;
            var note=noteIndex>=0 && noteIndex<cells.Length
                ? cells[noteIndex].Trim() : "";
            entries.Add(new TrendSignal{
                Keyword=term,Source="csv_manual",
                Group="Importado pelo usuário",
                Note=note[..Math.Min(note.Length,600)]
            });
        }
        return repo.Upsert(entries);
    }
}
