using System.Diagnostics;
using System.Text.RegularExpressions;
using GarimpoDaVezStudio.Data;
using GarimpoDaVezStudio.Services;

namespace GarimpoDaVezStudio.UI;

public sealed partial class MainForm
{
    private readonly TrendsRepository _trends = new(AppPaths.DatabaseFile);
    private readonly DataGridView _trendsGrid = new();
    private readonly DataGridView _trendsProducts = new();
    private readonly TextBox _trendsFilter = TextInput();
    private readonly CheckBox _trendsByCategory = new();
    private readonly Label _trendsStatus = new();
    private readonly Label _trendsMatchesStatus = new();
    private bool _trendsBusy;

    private TabPage BuildTrendsTab()
    {
        var page = Page("08 · Radar de tendências");
        var root = new TableLayoutPanel{
            Dock=DockStyle.Fill, BackColor=Surface, ColumnCount=1, RowCount=4,
            Padding=new Padding(12)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute,76));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute,126));
        root.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute,94));
        page.Controls.Add(root);

        var heading=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1};
        heading.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
        heading.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        heading.Controls.Add(new Label{
            Text="RADAR DE TENDÊNCIAS · BRASIL",Dock=DockStyle.Fill,ForeColor=Foreground,
            Font=new Font("Segoe UI Semibold",15f,FontStyle.Bold),
            TextAlign=ContentAlignment.MiddleLeft
        },0,0);
        heading.Controls.Add(new Label{
            Text="Google Trends + Mercado Livre + termos selecionados manualmente no Pinterest",
            Dock=DockStyle.Fill,ForeColor=Muted,Font=new Font("Segoe UI",9.2f),
            TextAlign=ContentAlignment.MiddleLeft
        },0,1);
        root.Controls.Add(heading,0,0);

        var controls=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1};
        controls.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
        controls.RowStyles.Add(new RowStyle(SizeType.Absolute,47));
        controls.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        _trendsFilter.PlaceholderText="Filtrar tendências por palavra, fonte ou categoria...";
        _trendsFilter.MaxLength=100;
        var search=CreateSearchControl(_trendsFilter);
        search.MaximumSize=new Size(650,50);
        controls.Controls.Add(search,0,0);
        var toolbar=new TableLayoutPanel{Name="TrendsSourcesToolbar",Dock=DockStyle.Fill,RowCount=1,ColumnCount=4};
        for(int i=0;i<4;i++)toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25f));
        AddAction(0,"Coletar Google Trends BR",async ()=>await FetchTrendsAsync("google"));
        AddAction(1,"Coletar Mercado Livre BR",async ()=>await FetchTrendsAsync("meli"));
        AddAction(2,"Anotar tendência Pinterest",AddPinterestTrend);
        AddAction(3,"Importar termos CSV",async ()=>await ImportTrendsCsvAsync());
        controls.Controls.Add(toolbar,0,1);

        var options=new FlowLayoutPanel{
            Dock=DockStyle.Fill,WrapContents=false,BackColor=Surface
        };
        _trendsByCategory.Text="Filtrar Mercado Livre pela categoria selecionada na aba 02";
        _trendsByCategory.AutoSize=true;
        _trendsByCategory.ForeColor=Muted;
        _trendsByCategory.BackColor=Surface;
        options.Controls.Add(_trendsByCategory);
        options.Controls.Add(ButtonOf("Abrir Pinterest Trends",()=>
            OpenBrowserUrl("https://trends.pinterest.com/?country=BR"),false,185));
        options.Controls.Add(ButtonOf("Abrir Google Trends",()=>
            OpenBrowserUrl("https://trends.google.com/trending?geo=BR"),false,170));
        controls.Controls.Add(options,0,2);
        root.Controls.Add(controls,0,1);

        var content=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,54f));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,46f));
        root.Controls.Add(content,0,2);
        var left=BuildTrendGridPanel();
        var right=BuildTrendProductsPanel();
        content.Controls.Add(left,0,0);
        content.Controls.Add(right,1,0);

        var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};
        footer.RowStyles.Add(new RowStyle(SizeType.Absolute,35));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        _trendsStatus.ForeColor=Muted;_trendsStatus.Dock=DockStyle.Fill;
        _trendsStatus.Text="Coleta somente de fontes públicas/autorizadas. Pinterest: anotação manual, sem scraping.";
        _trendsStatus.AutoEllipsis=true;
        footer.Controls.Add(_trendsStatus,0,0);
        var note=new Label{
            Dock=DockStyle.Fill,ForeColor=Muted,
            Text="Relevância = correspondência textual, NÃO previsão de vendas. Escolha um anúncio MLB real antes de divulgar.",
            AutoEllipsis=true
        };
        footer.Controls.Add(note,0,1);
        root.Controls.Add(footer,0,3);

        _trendsFilter.TextChanged+=(_,_)=>RefreshTrendsList();
        _trendsGrid.SelectionChanged+=(_,_)=>RefreshTrendMatches();
        page.Enter+=(_,_)=>RefreshTrendsList();
        RefreshTrendsList();
        return page;

        void AddAction(int column,string title,Action action)
        {
            var button=ButtonOf(title,action,column==0,155);
            button.Dock=DockStyle.Fill;
            button.Margin=new Padding(4);
            button.Font=new Font("Segoe UI Semibold",9f);
            toolbar.Controls.Add(button,column,0);
        }
    }

    private Control BuildTrendGridPanel()
    {
        var panel=new TableLayoutPanel{
            Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Padding=new Padding(0,4,7,4)
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        panel.Controls.Add(new Label{
            Text="TENDÊNCIAS IDENTIFICADAS",Dock=DockStyle.Fill,ForeColor=Foreground,
            TextAlign=ContentAlignment.MiddleLeft,
            Font=new Font("Segoe UI Semibold",11f,FontStyle.Bold)
        },0,0);
        SetupTrendGrid(_trendsGrid);
        _trendsGrid.Name="TrendsSignalsGrid";
        _trendsGrid.Columns.Add(new DataGridViewTextBoxColumn{
            HeaderText="Palavra-chave",DataPropertyName=nameof(TrendSignal.Keyword),
            FillWeight=39
        });
        _trendsGrid.Columns.Add(new DataGridViewTextBoxColumn{
            HeaderText="Fonte",DataPropertyName=nameof(TrendSignal.SourceLabel),FillWeight=25
        });
        _trendsGrid.Columns.Add(new DataGridViewTextBoxColumn{
            HeaderText="Grupo",DataPropertyName=nameof(TrendSignal.Group),FillWeight=25
        });
        _trendsGrid.Columns.Add(new DataGridViewTextBoxColumn{
            HeaderText="Posição",DataPropertyName=nameof(TrendSignal.RankLabel),FillWeight=11
        });
        panel.Controls.Add(_trendsGrid,0,1);
        return panel;
    }

    private Control BuildTrendProductsPanel()
    {
        var panel=new TableLayoutPanel{
            Dock=DockStyle.Fill,RowCount=3,ColumnCount=1,
            Padding=new Padding(7,4,0,4)
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute,110));
        panel.Controls.Add(new Label{
            Text="PRODUTOS DO CATÁLOGO RELACIONADOS",Dock=DockStyle.Fill,
            ForeColor=Foreground,TextAlign=ContentAlignment.MiddleLeft,
            Font=new Font("Segoe UI Semibold",11f,FontStyle.Bold)
        },0,0);
        SetupTrendGrid(_trendsProducts);
        _trendsProducts.Name="TrendsMatchesGrid";
        _trendsProducts.Columns.Add(new DataGridViewTextBoxColumn{
            HeaderText="Produto",DataPropertyName=nameof(TrendOpportunity.ProductName),FillWeight=56
        });
        _trendsProducts.Columns.Add(new DataGridViewTextBoxColumn{
            HeaderText="Relevância",DataPropertyName=nameof(TrendOpportunity.RelevanceLabel),FillWeight=20
        });
        _trendsProducts.Columns.Add(new DataGridViewTextBoxColumn{
            HeaderText="Situação",DataPropertyName=nameof(TrendOpportunity.Status),FillWeight=24
        });
        panel.Controls.Add(_trendsProducts,0,1);
        var bottom=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};
        bottom.RowStyles.Add(new RowStyle(SizeType.Absolute,51));
        bottom.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var actions=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};
        for(int i=0;i<3;i++)actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/3));
        var use=ButtonOf("Usar produto",UseTrendCatalogProduct,true,130);
        var search=ButtonOf("Buscar anúncios BR",async ()=>await SearchTrendListingsAsync(),false,165);
        var source=ButtonOf("Abrir fonte",OpenTrendSource,false,130);
        Control[] buttons=[use,search,source];
        for(int i=0;i<buttons.Length;i++){
            buttons[i].Dock=DockStyle.Fill;
            buttons[i].Margin=new Padding(3);
            actions.Controls.Add(buttons[i],i,0);
        }
        bottom.Controls.Add(actions,0,0);
        _trendsMatchesStatus.Dock=DockStyle.Fill;
        _trendsMatchesStatus.ForeColor=Muted;
        _trendsMatchesStatus.AutoEllipsis=true;
        _trendsMatchesStatus.Text="Selecione uma tendência para cruzar com o catálogo brasileiro.";
        bottom.Controls.Add(_trendsMatchesStatus,0,1);
        panel.Controls.Add(bottom,0,2);
        return panel;
    }

    private void SetupTrendGrid(DataGridView grid)
    {
        grid.Dock=DockStyle.Fill;
        grid.BackgroundColor=Card;
        grid.GridColor=Surface;
        grid.ReadOnly=true;
        grid.AllowUserToAddRows=false;
        grid.AllowUserToDeleteRows=false;
        grid.AutoGenerateColumns=false;
        grid.RowHeadersVisible=false;
        grid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect=false;
        grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;
        grid.BorderStyle=BorderStyle.None;
        grid.EnableHeadersVisualStyles=false;
        grid.ColumnHeadersDefaultCellStyle.BackColor=Background;
        grid.ColumnHeadersDefaultCellStyle.ForeColor=Foreground;
        grid.DefaultCellStyle.BackColor=Card;
        grid.DefaultCellStyle.ForeColor=Foreground;
        grid.DefaultCellStyle.SelectionBackColor=Accent;
        grid.DefaultCellStyle.SelectionForeColor=Color.White;
    }

    private TrendSignal? SelectedTrend() =>
        _trendsGrid.SelectedRows.Count==1
            ? _trendsGrid.SelectedRows[0].DataBoundItem as TrendSignal : null;

    private TrendOpportunity? SelectedOpportunity() =>
        _trendsProducts.SelectedRows.Count==1
            ? _trendsProducts.SelectedRows[0].DataBoundItem as TrendOpportunity : null;

    private void RefreshTrendsList()
    {
        var previous=SelectedTrend()?.Key;
        var items=_trends.Search(_trendsFilter.Text);
        _trendsGrid.DataSource=null;
        _trendsGrid.DataSource=items;
        _trendsGrid.ClearSelection();
        if(previous is not null){
            foreach(DataGridViewRow row in _trendsGrid.Rows)
            {
                if(row.DataBoundItem is TrendSignal trend && trend.Key==previous){
                    row.Selected=true;break;
                }
            }
        }
        if(SelectedTrend() is null) {
            _trendsProducts.DataSource=null;
            _trendsMatchesStatus.Text="Selecione uma palavra-chave para analisar o catálogo.";
        }
        _trendsStatus.Text=$"{_trends.Count()} tendência(s) armazenada(s). "+
            "Fontes oficiais: Google RSS e Mercado Livre OAuth. Pinterest: anotação humana.";
    }

    private void RefreshTrendMatches()
    {
        var selected=SelectedTrend();
        if(selected is null){
            _trendsProducts.DataSource=null;
            _trendsMatchesStatus.Text="Selecione uma tendência.";
            return;
        }
        try{
            var matches=TrendOpportunityService.Match(selected,_catalog,20);
            _trendsProducts.DataSource=null;
            _trendsProducts.DataSource=matches;
            _trendsProducts.ClearSelection();
            _trendsMatchesStatus.Text=matches.Count==0
                ? "Nenhuma correspondência local: busque um anúncio brasileiro ou importe produtos."
                : matches.Count+" produto(s) local(is). Pontuação textual, não previsão de vendas.";
        }
        catch(Exception ex){_trendsMatchesStatus.Text="Falha na análise: "+ex.Message;}
    }

    private async Task FetchTrendsAsync(string source)
    {
        if(_trendsBusy)return;
        try{
            _trendsBusy=true;
            _trendsStatus.Text="Consultando a fonte oficial brasileira...";
            TrendBridgeResponse result;
            if(source=="google")
                result=await TrendsBridgeService.GoogleBrazilAsync();
            else{
                var repo=MercadoLivreBridgeService.SavedRepository;
                string category="";
                if(_trendsByCategory.Checked){
                    category=(_mlChildren.SelectedItem as MercadoLivreCategory)?.Id ??
                        (_mlCategories.SelectedItem as MercadoLivreCategory)?.Id ?? "";
                    if(category.Length==0)
                        throw new InvalidOperationException(
                            "Selecione uma categoria oficial na aba 02 ou desmarque o filtro.");
                }
                result=await TrendsBridgeService.MercadoLivreBrazilAsync(repo,category);
            }
            if(IsDisposed)return;
            int loaded=await Task.Run(()=>_trends.Upsert(result.Items));
            RefreshTrendsList();
            _trendsStatus.Text=$"{loaded} termo(s) recebido(s) de {result.Origin}. "+
                (result.Warning.Length>0?result.Warning:
                 "Selecione uma tendência para encontrar produtos.");
        }
        catch(Exception ex){
            if(!IsDisposed)_trendsStatus.Text="Consulta indisponível: "+ex.Message+
                " Experimente outra fonte ou a inclusão manual.";
        }
        finally{_trendsBusy=false;}
    }

    private void AddPinterestTrend()
    {
        var term=Microsoft.VisualBasic.Interaction.InputBox(
            "Abra trends.pinterest.com/?country=BR no navegador e escolha UMA palavra-chave.\n"+
            "Cole apenas o termo que você escolheu. O Studio não faz scraping do Pinterest.",
            "Registrar tendência observada manualmente no Pinterest", "");
        if(string.IsNullOrWhiteSpace(term))return;
        try {
            if(term.Trim().Length>180)throw new InvalidDataException(
                "O termo pode ter no máximo 180 caracteres.");
            _trends.Upsert([new TrendSignal{
                Keyword=term.Trim(),Source="pinterest_manual",
                Group="Observação manual",
                Note="Palavra-chave digitada pelo usuário. Sem métrica oficial."
            }]);
            RefreshTrendsList();
            _trendsStatus.Text="Tendência anotada. Não há volume ou crescimento oficial do Pinterest.";
        }
        catch(Exception ex){ShowError(ex);}
    }

    private async Task ImportTrendsCsvAsync()
    {
        using var picker=new OpenFileDialog{
            Filter="Arquivo CSV de termos (*.csv)|*.csv",
            Title="Selecione um CSV com a coluna Termo, Palavra-chave ou Keyword"
        };
        if(picker.ShowDialog(this)!=DialogResult.OK)return;
        try{
            int count=await Task.Run(()=>TrendCsvService.Import(_trends,picker.FileName));
            RefreshTrendsList();
            _trendsStatus.Text=$"{count} linha(s) importada(s). Origem: CSV manual, sem atribuir métricas oficiais.";
        }
        catch(Exception ex){ShowError(ex);}
    }

    private void UseTrendCatalogProduct()
    {
        var selected=SelectedOpportunity();
        if(selected is null){
            _trendsMatchesStatus.Text="Selecione um produto relacionado à direita.";
            return;
        }
        LoadCatalogEntry(selected.Product);
        _footer.Text="Produto carregado a partir de tendência; valide anúncio, foto e afiliado antes de salvar.";
    }

    private async Task SearchTrendListingsAsync()
    {
        var trend=SelectedTrend();
        if(trend is null){
            _trendsMatchesStatus.Text="Selecione uma tendência antes de buscar anúncios.";
            return;
        }
        var repo=MercadoLivreBridgeService.SavedRepository;
        if(!MercadoLivreBridgeService.ValidRepository(repo)){
            _trendsMatchesStatus.Text="Configure o projeto Python na aba 02. Você também pode abrir a fonte no navegador.";
            return;
        }
        if(_trendsBusy)return;
        try{
            _trendsBusy=true;
            _trendsStatus.Text="Buscando anúncios individuais MLB para: "+trend.Keyword;
            var response=await MercadoLivreBridgeService.SearchAsync(repo,trend.Keyword,"");
            if(IsDisposed)return;
            var listings=response.Items
                .Where(x=>OfficialListingMatcher.TryGetVerifiedPermalink(x,out _))
                .GroupBy(x=>x.Id,StringComparer.OrdinalIgnoreCase)
                .Select(g=>g.First()).ToList();
            if(listings.Count==0){
                _trendsStatus.Text="Sem anúncios individuais com URL válida nessa consulta. "+
                    "Use a busca brasileira no navegador, sem presumir que a tendência é um anúncio.";
                return;
            }
            // O diálogo existente exige que o usuário selecione o anúncio exato.
            var selected=ChooseBrazilianListing(listings);
            if(selected is null){
                _trendsStatus.Text="Nenhum anúncio vinculado: seleção cancelada.";
                return;
            }
            CaptureCatalogListings([selected]);
            var row=_catalog.Search(selected.Id,10,includeHistorical:false)
                .FirstOrDefault(x=>x.ExternalId.Equals(selected.Id,
                    StringComparison.OrdinalIgnoreCase));
            if(row is not null) {
                LoadCatalogEntry(row);
                _footer.Text="Anúncio MLB selecionado para revisão. Link de afiliado ainda não foi gerado.";
            }
        }
        catch(Exception ex){
            if(!IsDisposed)_trendsStatus.Text="Busca de anúncios indisponível: "+ex.Message+
                " Consulte a fonte manualmente, sem contornar restrições 401/403.";
        }
        finally{_trendsBusy=false;}
    }

    private void OpenTrendSource()
    {
        var trend=SelectedTrend();
        if(trend is null){
            _trendsStatus.Text="Selecione uma tendência antes de abrir a fonte.";
            return;
        }
        // No Google, o link do RSS pode apontar ao XML; abrir o painel de tendências.
        var url=trend.Source=="google_rss"
            ? "https://trends.google.com/trending?geo=BR" : trend.SearchUrl;
        if(string.IsNullOrWhiteSpace(url))url=trend.Source switch{
            "google_rss"=>"https://trends.google.com/trending?geo=BR",
            "meli_trends"=>"https://lista.mercadolivre.com.br/"+
                Uri.EscapeDataString(trend.Keyword.Replace(' ','-')),
            "pinterest_manual"=>"https://trends.pinterest.com/?country=BR",
            _=>""
        };
        if(url.Length>0 && Uri.TryCreate(url,UriKind.Absolute,out var parsed)
            && parsed.Scheme=="https" && (parsed.Host=="trends.google.com" ||
                parsed.Host=="lista.mercadolivre.com.br" ||
                parsed.Host=="trends.pinterest.com"))
            OpenBrowserUrl(url);
        else
            _trendsStatus.Text="Este registro não possui uma URL oficial validada.";
    }

    private static void OpenBrowserUrl(string url)
    {
        Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
    }
}
