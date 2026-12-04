# Radar de Tendências — guia completo de instalação, uso e validação

O **Garimpo da Vez Studio** tem a aba **08 · Radar de tendências** para
transformar sinais públicos ou anotações próprias em sugestões de produtos
cadastrados, sem confundir tendências com vendas ou comissões.

**Fontes implementadas:**
- **Google Trends Brasil:** consulta ao feed RSS público de pesquisas em alta.
- **Mercado Livre Brasil:** `GET /trends/MLB` ou `GET /trends/MLB/{CATEGORY_ID}`,
  com o mesmo OAuth do repositório Python `garimpo-da-vez`.
- **Pinterest Trends:** entrada **manual e assistida** de palavras-chave observadas
  pelo usuário em `https://trends.pinterest.com/?country=BR`.
- **CSV:** arquivo de termos fornecido pelo usuário, sem presumir fonte oficial.

**O que NÃO faz:** scraping automatizado do Pinterest, publicação automática
de Pins, geração automática de links de afiliado, leitura de cookies de navegador,
coleta de dados privados, atribuição de dados de vendas inexistentes,
ou contorno de erros 401/403. A conexão OAuth do Pinterest continua dispensável.

## 1. Pré-requisitos

1. **Windows 10/11** com **.NET 10 SDK** para compilar/rodar o Studio.
2. **Python 3.12 ou superior**, disponível no PATH, ou virtualenv
   `garimpo-da-vez/.venv/Scripts/python.exe` para a integração Mercado Livre.
3. Os repositórios locais atualizados:
   - `garimpo-da-vez-studio`: WinForms, SQLite e Radar;
   - `garimpo-da-vez`: cliente de API e OAuth oficial do Mercado Livre.
4. Internet para consultar RSS do Google ou tendências do Mercado Livre.
5. **Apenas para Mercado Livre:** token OAuth válido, com permissões para
   `/trends/MLB`. A autorização da conta para outros endpoints não garante
   acesso a este; é necessário testar.
6. Para Pinterest: navegador com acesso ao próprio Pinterest Trends;
   nenhum token ou automação de navegação é necessário.

No PowerShell, dentro da pasta do Studio:

```powershell
git status --short
git pull --ff-only origin main
dotnet restore
dotnet run
```

Se o `git pull` reclamar de alterações locais, **não use `reset --hard`**:
salve essas alterações com Git stash ou commit antes de atualizar.
Os bancos pessoais permanecem em `%LOCALAPPDATA%\GarimpoDaVezStudio\studio.sqlite`,
fora da árvore versionada.

## 2. Primeira execução: aba 08

1. Abra **Garimpo da Vez Studio**.
2. Clique na aba **08 · Radar de tendências**, à direita da aba
   **07 · Catálogo híbrido**.
3. À esquerda aparece a lista de tendências (termo, fonte, grupo e posição).
4. À direita aparecem produtos relacionados existentes no SQLite.
5. A barra superior filtra tendências por palavra-chave, fonte e grupo.
   **Não** pesquisa automaticamente todos os produtos da internet.
6. Comece com **Coletar Google Trends BR**, que não exige OAuth.
7. Selecione uma tendência e confira se existem produtos associados.
   Se não houver, use **Buscar anúncios BR** após configurar o Mercado Livre.

A coleta salva os sinais no **mesmo SQLite** do Studio, mas em tabela separada
(`trend_signals`). Cadastros de produtos, imagens e Pins existentes não são
alterados. Repetir uma coleta atualiza a data e posição do mesmo termo/fonte,
sem duplicar seu registro.

## 3. Consultar Google Trends Brasil — sem autorização extra

1. Na aba 08, clique **Coletar Google Trends BR**.
2. O Python consulta exclusivamente
   `https://trends.google.com/trending/rss?geo=BR`.
3. A coluna **Fonte** indica **Google Trends · BR**.
4. A coluna **Grupo** indica **Em alta**; a posição indica a ordem do RSS,
   **não** volume de buscas, faturamento ou crescimento percentual.
5. Selecione uma linha; o painel à direita tenta cruzar seu termo com
   produtos brasileiros já indexados localmente.
6. Use **Abrir Google Trends** para consultar o painel oficial.

O RSS contém também notícias, esportes e nomes próprios. Nem toda
tendência é uma oportunidade comercial. Não trate a ausência de produtos
correspondentes como erro.

### Teste técnico opcional

```powershell
python integration/trends_bridge.py --action google
```

Saída esperada: JSON com `"ok":true`, `"origin":"google_rss_br"` e uma lista
`items`. A quantidade e os títulos mudam conforme o feed do dia.
Caso haja falha de conexão, a aba continua funcionando com outras fontes.

## 4. Consultar tendências oficiais do Mercado Livre Brasil

### 4.1 Configurar a autenticação existente

1. Na aba **02 · Garimpo Mercado Livre**, configure a **pasta raiz do projeto
   Python `garimpo-da-vez`**. É a pasta que contém `automation/ml_discovery.py`.
2. Confirme na própria aba 02 a situação do OAuth da sua aplicação.
3. Se não estiver autenticado, siga o procedimento existente em
   `garimpo-da-vez/automation/README.md`, na parte de OAuth/Client Secret.
   O login pode exigir validação no site do Mercado Livre.
4. **Nunca** cole Client Secret, Access Token ou Refresh Token no Studio,
   no Excel, no chat ou no GitHub. O adaptador lê a credencial local
   utilizando `automation.ml_discovery.read_token()`.

### 4.2 Consultar todas as tendências brasileiras

1. Na aba 08, deixe desmarcada a opção
   **Filtrar Mercado Livre pela categoria selecionada na aba 02**.
2. Clique **Coletar Mercado Livre BR**.
3. O Python solicita `GET https://api.mercadolibre.com/trends/MLB`.
4. Os resultados indicam três grupos documentados:
   **Maior crescimento** (primeiras dez posições),
   **Mais desejadas** (próximas vinte) e
   **Mais populares** (últimas vinte).
5. O campo posição é ordinal; **não** é percentual de crescimento,
   quantidade vendida ou volume de pesquisa.
6. Ao repetir a consulta, o Studio atualiza os registros da mesma fonte.

### 4.3 Consultar por categoria oficial

1. Abra a aba **02 · Garimpo Mercado Livre**.
2. Carregue as categorias oficiais e escolha a categoria/subcategoria.
3. Volte à aba 08 e marque **Filtrar Mercado Livre pela categoria selecionada na aba 02**.
4. Clique **Coletar Mercado Livre BR**.
5. O recurso consultado será `/trends/MLB/{CATEGORY_ID}`.

Se não houver categoria selecionada, o Studio informa o que falta,
sem enviar uma categoria inventada. Caso a API não conceda acesso,
o sistema mostrará erro e você pode continuar com Google e Pinterest manual.

### Teste técnico opcional

Na raiz de `garimpo-da-vez-studio`, ajuste o caminho abaixo:

```powershell
python integration/trends_bridge.py --action meli --root "C:\Desenvolvimento\Projetos\garimpo-da-vez"
```

Para categoria:

```powershell
python integration/trends_bridge.py --action meli --root "C:\Desenvolvimento\Projetos\garimpo-da-vez" --category MLB1430
```

Use o ID **real** selecionado no seu catálogo. A resposta contém apenas
termos e URLs públicas de pesquisa, nunca o token.

Documentação oficial:
- https://developers.mercadolivre.com.br/pt_br/tendencias
- https://developers.mercadolivre.com.br/pt_br/identificadores-de-produtos/consulte-as-tendencias-de-busca-com-o-recurso-trends

## 5. Validar uma tendência no Pinterest sem API

1. Na aba 08, clique **Abrir Pinterest Trends**.
2. No navegador, confirme o país **Brasil (BR)**.
3. Pesquise seu nicho ou procure tópicos de interesse.
4. Avalie o gráfico, a sazonalidade, o contexto visual e a relevância.
5. Volte ao Studio e clique **Anotar tendência Pinterest**.
6. Digite **somente o termo selecionado por você** (ex.: `decoração de quarto gamer`).
7. Confirme. A lista indicará **Pinterest · anotação manual**.
8. Selecione o termo para cruzá-lo com seu catálogo.
9. Se quiser analisar o Pinterest novamente, use **Abrir fonte**.

O Studio não lê o HTML do Pinterest, não coleta métricas e não salva conteúdo
de pins, imagens ou resultados privados. Anotar um termo **não** constitui
validação oficial de crescimento no Pinterest.

## 6. Importar manualmente termos CSV

1. Crie um CSV UTF-8 com delimitador **ponto e vírgula**, vírgula ou TAB.
2. O cabeçalho obrigatório é **Termo**, **Palavra-chave** ou **Keyword**.
   Também são aceitos os cabeçalhos equivalentes `title`, `pesquisa`,
   `pesquisas em alta`, `trending searches` e `search term`.
3. Você pode acrescentar uma coluna **Observação** (ou `Nota`).
4. Na aba 08, clique **Importar termos CSV**.
5. Selecione o arquivo e confira a confirmação de quantidade.
6. A origem será marcada **CSV/manual**, mesmo que o arquivo tenha sido
   exportado de algum painel público: não é possível provar automaticamente
   sua fonte apenas pelo nome da planilha.

Exemplo de conteúdo de `exemplos/radar-termos-exemplo.csv`:

```csv
Termo;Observação
luminária de mesa;Exemplo editorial para testes
organizador de cabos;Exemplo editorial para testes
decoração gamer;Exemplo editorial para testes
```

**Esses termos são exemplos fictícios, não tendências coletadas de hoje.**
A importação suporta até 2.000 linhas e 4 MB por arquivo; exige cabeçalho
válido e evita duplicatas para o mesmo termo/fonte.

Se exportar CSV diretamente do Google Trends, confira se o arquivo possui
uma coluna de termos reconhecida; arquivos de séries temporais numéricas
podem exigir uma adaptação de cabeçalho antes de importar.

## 7. Cruzar tendências com produtos e oportunidades

1. Selecione uma tendência **à esquerda**.
2. O painel direito busca no **catálogo híbrido brasileiro**
   pelos termos normalizados do título, categoria e algumas associações
   editoriais (por exemplo, `gamer` com `RGB` e `setup`).
3. Os resultados exibem **Produto**, **Relevância** e **Situação**.
4. Relevância é uma pontuação textual local (0 a 100) acompanhada por
   critérios explícitos no código; **não mede demanda, margem, comissão,
   crescimento ou vendas**. Fontes distintas não têm índices misturados.
5. A base histórica espanhola MeLi 2019 fica **fora do cruzamento padrão**.
6. Se um produto corresponder, selecione-o e clique **Usar produto**.
   O Studio abre a aba **01 · Produto** com o cadastro para revisão.
7. Se não houver correspondência, primeiro adicione produtos pela
   aba **07 · Catálogo híbrido** ou use a busca de anúncios brasileiros.

**Cuidado:** uma referência offline pode ter descrição incompleta e não
prova que existe um anúncio ativo.

## 8. Buscar um anúncio atual e preparar um Pin

1. Na aba 08, selecione a palavra-chave.
2. Clique **Buscar anúncios BR**. O Studio utiliza
   `automation/ml_discovery.py` e a mesma autorização Mercado Livre.
3. Se a API permitir, aparecerá uma lista de anúncios individuais com
   **ID MLB** e URL pública oficial.
4. Escolha o anúncio que realmente corresponde ao produto, confirme e
   revise título, modelo, preço e imagem. A seleção é **assistida**, sem
   publicação automática.
5. Se a API negar 401/403, consulte manualmente
   `https://lista.mercadolivre.com.br/` no navegador e use a opção
   **Preencher pela URL** da aba Produto.
6. Abra a **Central/Barra oficial de Afiliados** do Mercado Livre, gere
   o link comissionado para o mesmo anúncio e cole no campo correspondente.
7. Salve o cadastro e selecione uma foto de referência autorizada.
8. Abra **03 · Estúdio IA**, prepare a imagem, confira detalhes fiéis ao produto.
9. Em **04 · Versões**, aprove a imagem desejada.
10. Em **05 · Rascunho Pin**, preencha os campos e confira o destino afiliado.
11. Publique manualmente no Pinterest e marque como publicado no Studio
    apenas depois da publicação real.

**URL pública do anúncio ≠ URL de afiliado.** As tendências do
Mercado Livre trazem URLs de **buscas**, não de anúncios individuais; o
passo 3 é necessário para vincular um anúncio real.

## 9. Atualizações, segurança e privacidade

- Banco local: `%LOCALAPPDATA%\GarimpoDaVezStudio\studio.sqlite`.
- Tabela isolada: `trend_signals`, com fonte, termo, grupo, rank, links
  públicos, datas e notas manuais. Credenciais **não** são armazenadas nela.
- Coletas Google/ML só acontecem ao clicar no botão; não há automação em
  segundo plano, agendamento nem chamadas repetitivas sem solicitação.
- Referências espanholas, imagens, anúncios e os dados do Pinterest não
  são obtidos por scraping fora de condições autorizadas.
- O endpoint de tendências do Mercado Livre não comprova autorização para
  o endpoint de busca de anúncios; cada recurso pode ter permissões distintas.
- O Studio nunca modifica links comissionados com base apenas na tendência.
- O projeto não exporta automaticamente sinais ou dados de tendências ao
  site `garimpo-da-vez.netlify.app`; o site continua uma vitrine separada.

## 10. Solução de problemas

| Sintoma | Causa provável | Ação |
|---|---|---|
| `python` não encontrado | Python não instalado/no PATH | Instale Python 3.12+ e confirme `python --version` |
| Google RSS não carregou | Rede, TLS ou indisponibilidade temporária | Abra o Google Trends no navegador e tente de novo; use CSV/manual |
| `HTTP 401` no MeLi | OAuth expirado/inválido | Confira status na aba 02 e reautentique pelo fluxo Python |
| `HTTP 403` no MeLi | Endpoint ou conta sem permissão | Não contorne; continue com Google, CSV ou Pinterest assistido |
| Categoria inválida | Seleção não realizada ou não-MLB | Escolha categoria oficial na aba 02 ou desmarque o filtro |
| Radar vazio | Ainda não houve coleta | Clique Google BR ou adicione um termo manual |
| Nenhum produto relacionado | Catálogo brasileiro não contém termos semelhantes | Importe produtos reais na aba 07 ou busque anúncios BR |
| Nota alta, sem venda | A nota mede apenas relevância textual | Avalie preço, comissão, anúncio e adequação ao Pinterest |
| Link de afiliado ausente | Tendência não é anúncio comissionado | Gere link na Central/Barra de Afiliados |
| CSV recusado | Cabeçalho, extensão ou tamanho não permitido | Use `Termo;Observação`, UTF-8 e tamanho até 4 MB |

## 11. Testes automatizados e verificação de desenvolvimento

Na raiz do Studio:

```powershell
python -m unittest integration.tests.test_trends_bridge -v
dotnet run --project Tests/Trends/TrendsTests.csproj -c Release
dotnet run --project Tests/LayoutSmoke/LayoutSmoke.csproj -c Release
dotnet build GarimpoDaVezStudio.csproj -c Release
```

Testes Python simulam RSS, grupos oficiais, URLs brasileiras e OAuth sem
enviar credenciais; testes .NET conferem SQLite, CSV, deduplicação, notas
de relevância e o contrato JSON. O smoke test verifica a criação de todas
as **8 abas**, incluindo o Radar.

A consulta real ao Google RSS foi testada separadamente; os valores
variam. O endpoint Mercado Livre com a **sua conta** precisa ser validado
no computador em que o OAuth está configurado.

## Fontes oficiais

- Google Trends (RSS e exportação):
  https://support.google.com/trends/answer/3076011?hl=pt-BR
- Mercado Livre — tendências:
  https://developers.mercadolivre.com.br/pt_br/tendencias
- Pinterest Trends BR:
  https://trends.pinterest.com/?country=BR
- Pinterest — diretrizes:
  https://policy.pinterest.com/pt-br/developer-guidelines

## Layout responsivo do Radar (04/12/2026)

O cabeçalho da aba **08 · Radar de Tendências** foi organizado em três áreas separadas: pesquisa, ações de coleta e opções de filtro. O filtro de categoria e os atalhos **Abrir Pinterest Trends** / **Abrir Google Trends** agora usam uma grade própria, com altura suficiente para não ficarem escondidos atrás das tabelas.

- Em **janelas largas**, as quatro ações de coleta ficam lado a lado, os filtros ficam numa linha e as tabelas de tendências e produtos aparecem em duas colunas.
- Em **janelas estreitas**, as ações aparecem em duas linhas de dois botões; o filtro ocupa a linha inteira e os dois atalhos ficam abaixo; as tabelas passam a ser empilhadas verticalmente.
- O conteúdo possui altura mínima no modo compacto, para preservar a legibilidade e permitir rolagem vertical, em vez de comprimir as duas grades.
- Redimensionar a janela não altera dados salvos, tendência selecionada, categoria escolhida ou permissões de API.

Se os atalhos aparentarem estar cortados, confirme que você está usando o commit mais recente e reinicie o executável após `git pull`. O teste automático `Tests/LayoutSmoke` valida a consistência dos modos de acordo com a largura realmente disponível; a troca entre modos deve ser confirmada também pelo checklist manual, pois runners Windows sem monitor podem permanecer no modo compacto.
