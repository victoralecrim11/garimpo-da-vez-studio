using GarimpoDaVezStudio.Data;
using GarimpoDaVezStudio.UI;
using GarimpoDaVezStudio.Services;

[STAThread]
static void Run()
{
    Application.EnableVisualStyles();
    var directory = Path.Combine(Path.GetTempPath(),"gdv-layout-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        // Reproduz a inicialização real: runner Windows limpo não possui a pasta LocalAppData.
        AppPaths.EnsureDirectories();
        var db = new StudioRepository(Path.Combine(directory,"smoke.sqlite"));
        db.Initialize();
        using var window = new MainForm(db) { ShowInTaskbar = false, Opacity = 0 };
        window.Show();
        Application.DoEvents();
        var split = Traverse(window).OfType<SplitContainer>().Single();
        if (split.Panel1.Width < 280 || split.Panel2.Width < 650)
            throw new Exception($"Painéis fora dos limites iniciais: {split.Panel1.Width}/{split.Panel2.Width}");
        window.Width = window.MinimumSize.Width + 40;
        Application.DoEvents();
        if (split.Panel1.Width < 280 || split.Panel2.Width < 650)
            throw new Exception($"Painéis fora dos limites após redimensionamento: {split.Panel1.Width}/{split.Panel2.Width}");
        var tabs = Traverse(window).OfType<TabControl>().Single();
        if (tabs.TabCount != 8) throw new Exception("Abas do Studio alteradas.");
        var imagePicker = Traverse(window).OfType<PictureBox>()
            .SingleOrDefault(x=>x.AccessibleName=="Selecionar foto de referência");
        if (imagePicker is null || imagePicker.Cursor != Cursors.Hand)
            throw new Exception("Foto de referência não está indicada como seletor clicável.");
        var search = Traverse(window).OfType<ListBox>()
            .FirstOrDefault(x=>x.DrawMode==DrawMode.OwnerDrawFixed && x.ItemHeight>=65);
        if (search is null) throw new Exception("Resultados laterais não têm layout legível.");
        tabs.SelectedIndex = 6;
        Application.DoEvents();
        var toolbar = Traverse(window).OfType<TableLayoutPanel>()
            .Single(x=>x.Name=="CatalogActionsToolbar");
        var buttons = toolbar.Controls.OfType<Button>().ToList();
        if (toolbar.RowCount!=2 || toolbar.ColumnCount!=4 || buttons.Count!=8)
            throw new Exception("Ações do catálogo precisam ocupar duas linhas de quatro colunas.");
        foreach(var b in buttons)
        {
            var cell=toolbar.GetPositionFromControl(b);
            if (b.Width<95 || b.Height<32 || cell.Column<0 || cell.Column>3 ||
                cell.Row<0 || cell.Row>1)
                throw new Exception("Botões do catálogo estão comprimidos ou fora do grid.");
        }
        var searchField = Traverse(window).Single(x=>x.Name=="CatalogSearchField");
        if (searchField.Width<300 || searchField.Width>760 || searchField.Height<32)
            throw new Exception($"Campo de pesquisa desproporcional: {searchField.Size}.");
        var alignedDiff=Math.Abs(searchField.PointToScreen(Point.Empty).X -
            buttons.Single(x=>toolbar.GetPositionFromControl(x).Column==0 &&
                              toolbar.GetPositionFromControl(x).Row==0)
                .PointToScreen(Point.Empty).X);
        if (alignedDiff>10)
            throw new Exception($"Busca e ações desalinhadas por {alignedDiff}px.");

        window.Width=1900;
        Application.DoEvents();
        if (searchField.Width>760 || buttons.Any(x=>x.Width<95))
            throw new Exception("A busca cresceu excessivamente ou botões perderam largura.");
        var searchIcon = Traverse(window).OfType<Label>()
            .FirstOrDefault(x => x.Name == "SearchGlyph" && x.Visible &&
                                 x.Text == "\uE721" && x.Width >= 25 && x.Height >= 25);
        if (searchIcon is null)
            throw new Exception("Ícone da lupa ausente ou comprimido na pesquisa.");
        tabs.SelectedIndex = 7;
        Application.DoEvents();
        var radarToolbar=Traverse(window).OfType<TableLayoutPanel>()
            .SingleOrDefault(x=>x.Name=="TrendsSourcesToolbar");
        if (radarToolbar is null ||
            radarToolbar.Controls.OfType<Button>().Count()!=4)
            throw new Exception("A aba Radar não contém as quatro ações principais.");
        var radarGrids=Traverse(window).OfType<DataGridView>()
            .Where(x=>x.Name is "TrendsSignalsGrid" or "TrendsMatchesGrid").ToArray();
        // Runners Windows sem monitor interativo podem fornecer dimensões 0
        // apesar de todos os controles estarem criados e com Dock=Fill.
        // Confere a estrutura sem depender de DPI/tamanho da tela virtual.
        if (radarGrids.Length!=2 || radarGrids.Any(x=>x.Columns.Count<3 ||
                x.Dock!=DockStyle.Fill || x.IsDisposed))
            throw new Exception("As tabelas do Radar não foram construídas corretamente.");
        var optionsRow=Traverse(window).OfType<TableLayoutPanel>()
            .Single(x=>x.Name=="TrendsOptionsRow");
        var body=Traverse(window).OfType<TableLayoutPanel>()
            .Single(x=>x.Name=="TrendsDataRegion");
        var radarRoot=Traverse(window).OfType<TableLayoutPanel>()
            .Single(x=>x.Name=="TrendsRootLayout");
        var sourceButtons=radarToolbar.Controls.OfType<Button>().ToArray();
        var optionButtons=optionsRow.Controls.OfType<Button>().ToArray();
        if(sourceButtons.Length!=4 || optionButtons.Length!=2)
            throw new Exception("Ações do Radar estão faltando ou foram duplicadas.");
        // Runner de CI pode usar monitor virtual muito estreito: a largura
        // efetiva da página, não window.Width, determina o modo renderizado.
        // Validamos a estrutura dos dois modos sem pressupor o tamanho do monitor.
        void AssertRadarLayout(string stage)
        {
            int cols=radarToolbar.ColumnCount;
            var check=optionsRow.Controls.OfType<CheckBox>().Single();
            if(cols==4)
            {
                if(radarToolbar.RowCount!=1 || optionsRow.RowCount!=1 ||
                   optionsRow.ColumnCount!=3 || body.ColumnCount!=2 ||
                   body.RowCount!=1 || radarRoot.RowStyles[1].Height<170)
                    throw new Exception("Layout largo inconsistente: "+stage);
                if(optionsRow.GetRow(check)!=0 ||
                   optionsRow.Controls.OfType<Button>().Any(x=>optionsRow.GetRow(x)!=0))
                    throw new Exception("Atalhos fora da linha larga: "+stage);
            }
            else if(cols==2)
            {
                if(radarToolbar.RowCount!=2 || optionsRow.RowCount!=2 ||
                   optionsRow.ColumnCount!=2 || body.RowCount!=2 ||
                   body.ColumnCount!=1 || radarRoot.RowStyles[1].Height<260 ||
                   radarRoot.MinimumSize.Height<900)
                    throw new Exception("Layout compacto inconsistente: "+stage);
                if(optionsRow.GetColumnSpan(check)!=2 ||
                   optionsRow.GetRow(check)!=0 ||
                   optionsRow.Controls.OfType<Button>().Any(x=>optionsRow.GetRow(x)!=1))
                    throw new Exception("Filtro e atalhos desalinhados: "+stage);
            }
            else throw new Exception("Quantidade de colunas inválida: "+stage);
            if(radarToolbar.Controls.OfType<Button>().Count()!=4 ||
               optionsRow.Controls.OfType<Button>().Count()!=2)
                throw new Exception("Botão desapareceu após redimensionar: "+stage);
        }

        AssertRadarLayout("primeira abertura");
        window.Width=window.MinimumSize.Width+40;
        Application.DoEvents();
        AssertRadarLayout("janela menor");
        window.Width=1900;
        Application.DoEvents();
        AssertRadarLayout("janela ampliada");
        Console.WriteLine("18 verificações de layout, filtros responsivos e abertura aprovadas.");
        window.Close();
    }
    finally {try{Directory.Delete(directory,true);}catch(IOException){}}
}
static IEnumerable<Control> Traverse(Control root)
{
    foreach(Control child in root.Controls)
    {
        yield return child;
        foreach(var descendant in Traverse(child)) yield return descendant;
    }
}
Run();
