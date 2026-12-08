# PPT Fontes 1.4

Programa portátil para Windows que identifica as fontes de uma apresentação,
consulta Google Fonts, Fontsource e Fontshare e baixa as famílias encontradas em
TTF/OTF. Inclui links de consulta por fonte no Adobe Fonts e conferência de instalação
após a ativação com sua conta do Creative Cloud. A família Aptos também tem acesso
ao pacote oficial da Microsoft para instalação local, incluindo Aptos Display.
Código-fonte incluído. Não exige Python, conta de GPT ou chave de API para usar.
Requer .NET Framework 4.8, normalmente disponível no Windows 10/11.

## Usar

1. Extraia o ZIP e abra **PPT_Fontes-1.4.exe**.
2. Clique em **Escolher PPT** ou arraste a apresentação para a janela.
3. A análise local aparece primeiro; a consulta aos três catálogos de download começa em seguida.
4. Confira **Fonte no PPT**, **Slides**, **Instalada**, **Catálogo** e **Situação**.
5. As fontes de texto encontradas que faltam neste computador são marcadas inicialmente.
   Use **Marcar disponíveis** para baixar também fontes instaladas, por exemplo para
   levar a outro computador. O filtro **Mostrar fontes apenas declaradas / tema**
   revela as referências auxiliares; elas também podem ser marcadas.
6. Clique em **Baixar marcadas** e escolha a pasta de destino.
7. Use **Abrir pasta** para acessar as subpastas de fontes e os relatórios.

Os arquivos não são instalados automaticamente. Para instalar, selecione os TTF/OTF
no Explorador do Windows, clique com o botão direito e use **Instalar**. Reabra o
PowerPoint após a instalação. O PPT original nunca é alterado.

## Baixar Aptos pela Microsoft - novo na 1.4

Selecione **Aptos**, **Aptos Display**, **Aptos Mono**, **Aptos Narrow** ou
**Aptos Serif** e clique em **Baixar na Microsoft**, ou em **Baixar** na nova
coluna **Microsoft**. A opção reconhece os estilos disponíveis no pacote oficial,
incluindo os nomes sem espaços usados por alguns PPTs.

O botão abre diretamente a página do pacote **Microsoft Aptos Fonts**:
https://www.microsoft.com/en-us/download/details.aspx?id=106087

Conclua o download do ZIP nessa página, extraia os arquivos e instale as fontes
pelo Windows. Depois clique em **Verificar instaladas** no programa e reabra o
PowerPoint. Esse pacote permite a instalação local sem depender da ativação
pelo Adobe Fonts. Consulte os termos incluídos no download para seu uso.

O download da Microsoft é concluído no navegador; ele não faz parte de
**Baixar marcadas**. A opção permanece acessível mesmo se os outros catálogos
estiverem indisponíveis e aparece também nos relatórios e no ZIP de fontes locais,
para facilitar a instalação no computador de destino. Para outras fontes, a ação
só é habilitada quando há um pacote oficial cadastrado; nesta versão, é a família Aptos.

## Localizar a fonte no slide

### Correção de troca de apresentações — 1.3.1

Corrige um erro ao escolher ou arrastar um segundo PPT: limpar a tabela disparava
um evento de seleção antes de terminar a troca do relatório. A seleção antiga
tentava ler um relatório já removido e interrompia o carregamento da nova apresentação.
O erro foi reproduzido na 1.3 e não voltou a ocorrer na 1.3.1.

A limpeza da tabela agora suspende esses eventos, fica dentro do tratamento de
erros e remove o filtro, as marcações de download, o destino anterior e os slides
da apresentação antiga. O arrastar e soltar agenda a leitura depois de terminar
o evento de arraste do Windows. A linha de diagnóstico dos catálogos também tem
altura de exibição definida explicitamente.

Validação: dez carregamentos consecutivos, dois eventos de arrastar e soltar,
seleção durante a limpeza e repetição com arquivos PPTX reais. Os arquivos originais
permanecem intactos. Feche a versão anterior e execute o novo arquivo; não é preciso
reinstalar fontes ou alterar suas apresentações.

Selecione uma fonte na tabela. A linha **Ocorrências** mostra os slides associados
a ela. Escolha o número desejado e clique em **Ver slide no PowerPoint**. Você
também pode clicar na coluna **Slides** ou dar duplo clique na linha da fonte.
**Anterior** e **Próximo** percorrem os slides daquela fonte e abrem cada um no PPT.

Requer PowerPoint desktop instalado. Se a apresentação já estiver aberta, o programa
localiza a janela do arquivo correto e navega nela. Caso contrário, abre o arquivo
em modo somente leitura, com macros desativadas durante a abertura. O programa não
salva nem fecha suas apresentações. Use o modo Normal do PowerPoint.

Quando a referência vem apenas de tema, mestre ou layout e não há slide associado,
a navegação fica desativada, com esse motivo informado. O programa não inventa uma
ocorrência num slide. A lista de slides associa referências do arquivo; não é uma
prova de que todo texto esteja visível durante a apresentação.

## Resultado das consultas

Uma linha fixa informa o resultado de Google Fonts, Fontsource e Fontshare,
com a quantidade de famílias lidas. **Ver diagnóstico** mostra o motivo exato de
uma falha. Uma fonte instalada continua sendo exibida como instalada mesmo quando
não existe um download online ou quando um catálogo não pôde ser concluído.
O contador **faltam no PC** considera somente fontes de texto não instaladas.

A versão 1.3 corrige a rejeição do catálogo completo do Fontshare por causa de um
identificador com maiúscula (`beVietnam-pro`) e passa a verificar os indicadores
reais de paginação (`has_more` e `count_total`). Os dados são validados antes de
serem salvos no cache. O erro foi reproduzido com os catálogos reais recebidos no
computador; a leitura corrigida reconheceu 2.068 famílias no Google Fonts, 2.193
no Fontsource e 100 no Fontshare. Essas quantidades podem mudar.

No Adobe Fonts, **Gotham** e os estilos conferidos abrem a página da família
diretamente, com indicação do estilo. Para **Helvetica Neue**, a página disponível
foi conferida como **LT Pro**; um nome antigo como `HelveticaNeueLT Std Thin Cn`
abre a família com aviso de que não foi confirmada a mesma edição/variante.
Nomes sem página confirmada continuam como **Buscar**, pesquisando pela família
sem os sufixos usuais de peso. A ativação permanece manual com sua conta, e não
há troca automática de fonte dentro do PPT. Os links foram verificados no site;
a ativação de fontes não foi executada pelo programa durante os testes.

## Criar um ZIP com as fontes já instaladas

Depois de escolher a apresentação, clique em **Criar ZIP das fontes locais**.
O programa procura os arquivos de fonte correspondentes no Windows e cria, na
mesma pasta da apresentação, um pacote com o nome dela:

`Minha apresentação.pptx` → `Minha apresentação_Fontes.zip`

Se já existir, cria `Minha apresentação_Fontes_2.zip`, depois `_3.zip`, sem
substituir os pacotes anteriores. O PPT e as fontes instaladas não são alterados.

Esse botão independe de uma consulta online ou da marcação da coluna Usar.
Para trabalhar completamente offline, desmarque **Consultar catálogos online**
antes de escolher o arquivo. Se uma consulta já estiver em andamento, você pode
cancelá-la e empacotar a análise local que foi preservada.

A identificação lê os nomes internos de arquivos TTF, OTF e coleções TTC/OTC,
incluindo nomes de família, nomes completos e nomes PostScript. São examinadas as
pastas de fontes do Windows, a pasta de fontes do usuário e os arquivos registrados
no sistema. O programa não faz uma busca geral em todos os discos. Atalhos/reparse
points são ignorados. Ele reúne todas as referências da análise, inclusive fontes
apenas declaradas em temas, e todas as variantes locais identificadas de cada família.
Coleções TTC/OTC são copiadas inteiras e podem conter famílias adicionais.

O ZIP contém:

- `Fontes/`: os arquivos locais encontrados, sem conversão.
- `LEIA-ME.txt`: fontes incluídas e pendências, com links de consulta no Adobe Fonts.
- `relatorio-pacote.json`: resultado por família/referência do PPT.
- `manifesto-arquivos.json`: origem local, nomes internos, avisos de copyright/licença
  presentes na fonte, tamanho e SHA-256 de cada arquivo.
- `analise-ppt.json`: a análise da apresentação.
- `COMO-INSTALAR.txt`: instruções para o computador de destino.

Uma fonte instalada sem arquivo local identificável aparece como pendência, e não
como fonte incluída. Os arquivos gerenciados pelo Adobe Fonts não entram no ZIP;
eles precisam ser ativados pelo Creative Cloud nas máquinas de destino. Se você
tem uma licença desktop separada, o arquivo instalado fora do serviço pode ser
reunido, conforme os termos daquela licença. A presença da fonte no computador e
as permissões de incorporação do arquivo não comprovam autorização de redistribuição.
O programa não faz uma certificação de licença.

O ZIP é gravado somente ao término. Cancelar ou falhar durante a gravação remove
o arquivo temporário, preservando os pacotes já existentes. Se o PPT mudou desde
a análise, escolha-o novamente antes de empacotar.

## Sua licença Adobe e os locais de busca

| Local | Funcionamento |
| --- | --- |
| Google Fonts | Consulta automática e download dos TTF/OTF publicados. |
| Fontsource | Consulta automática e download dos formatos de desktop disponíveis. |
| Fontshare | Consulta automática pelo nome e download do ZIP oficial; salva TTF/OTF e licenças. |
| Adobe Fonts | Abre família/estilo conferido quando disponível; caso contrário, pesquisa pelo nome da família. Ativação pelo site/Creative Cloud. |

Na coluna **Adobe Fonts**, clique em **Consultar** na linha desejada, ou selecione
a fonte e use o botão **Adobe Fonts**. No site da Adobe, confira a família e use
**Adicionar família** com sua conta. No aplicativo Creative Cloud, em Fontes >
Fontes adicionadas, confira **Instalar família**, para disponibilizar a fonte
também para aplicativos como o PowerPoint. Volte ao PPT Fontes e clique em
**Verificar instaladas**. Reabra o PowerPoint após a instalação.

A existência de uma variante exata não é inferida a partir de uma busca genérica.
A consulta na Adobe usa sua sessão no navegador, e a ativação depende do acesso da sua
conta àquela família. O programa não recebe senha ou token Adobe e não copia os
arquivos gerenciados pelo Creative Cloud para o pacote de downloads.

Os relatórios incluem o link Adobe por fonte e o aviso de consulta manual.
**Não encontrada nos catálogos** significa ausente dos três catálogos de download;
ainda pode haver uma opção no Adobe Fonts.

## O que aparece na análise

- Fontes declaradas em slides, layouts, mestres, temas, notas, gráficos e SmartArt.
- Resolução das referências de tema (`+mj-lt`, `+mn-lt`, etc.) pelo mestre/layout
  associado ao slide, incluindo apresentações com mais de um tema.
- Herança de estilos comuns: propriedades de trecho e parágrafo, estilos de lista,
  placeholders, estilos de texto do mestre e padrões da apresentação.
- Indicação dos estilos observados e dos slides associados a notas e gráficos.
- Fontes incorporadas indicadas separadamente da instalação no Windows.
- Detecção de fontes instaladas por GDI e pelos registros de fontes do Windows.

**Texto** indica conteúdo textual identificado, inclusive texto auxiliar em notas,
layouts e mestres. Não é uma comprovação de visibilidade no slideshow. **Declarada /
tema** indica que foi encontrada uma referência, mas não um uso textual confirmado.
Objetos invisíveis, placeholders e mestres sem uso podem conter referências extras.

## Busca e downloads

O Google Fonts é consultado pelo repositório oficial `google/fonts`. O programa
confirma o nome em `METADATA.pb` e baixa as faces publicadas, com a licença quando
disponível. Fontes variáveis são preservadas no formato original.

O Fontsource é consultado por sua API pública, pelo nome da família. Os arquivos
TTF/OTF informados na resposta são baixados. Famílias sem um formato de desktop
disponível são sinalizadas; WOFF/WOFF2 não é salvo com extensão TTF. No Fontsource,
alguns arquivos são separados por alfabeto (subset); confira os caracteres e as
variantes antes de instalar. A fonte pode ter uma licença específica, informada
na página da família e nos arquivos fornecidos pelo distribuidor.

No Fontshare, a lista de famílias é consultada no serviço oficial. O ZIP da família
é baixado dos servidores do fornecedor. Apenas fontes TTF/OTF e arquivos de licença
são aproveitados; fontes web e outros arquivos do ZIP são ignorados. O manifesto
registra a URL do ZIP e o caminho original de cada arquivo dentro dele. O catálogo
incompleto ou incompatível é sinalizado como falha de consulta.

A correspondência tenta primeiro o nome exato, desconsiderando espaços e
pontuação. Se não encontrar, tenta retirar sufixos de estilo, como “Bold”, “Light”
e “Italic”; essa associação é explicitada nos detalhes. O programa não faz
substituições por fontes parecidas e não renomeia as famílias dentro dos arquivos.

Catálogos ficam em cache por 24 horas. **Atualizar catálogos** força nova consulta.
Uma falha de rede, limite da API ou catálogo incompleto aparece como **Consulta
incompleta**, e nunca como confirmação de que a fonte não existe.

Cada lote cria uma pasta própria, com subpastas por família e:

- `LEIA-RELATORIO.txt`: resumo e pendências.
- `relatorio-fontes.csv`: tabela para Excel.
- `relatorio-fontes.json`: análise completa, locais e avisos.
- `manifesto-downloads.json`: URLs, tamanhos e SHA-256 dos arquivos baixados.

Falhas parciais são indicadas por família e preservam os downloads já concluídos.
Páginas HTML, arquivos web e fontes truncadas são recusados pela validação de
assinatura e limites das tabelas TTF/OTF.

## Limites desta versão

- Aceita PPTX/PPTM/PPSX/PPSM/POTX/POTM (incluindo Open XML Strict). Para `.ppt`,
  `.pps` e `.pot` antigos, salve uma cópia como `.pptx` no PowerPoint primeiro.
- Arquivos protegidos por senha precisam ser abertos e salvos sem senha para análise.
- Fontes comerciais, exclusivas ou ausentes dos três catálogos de download são listadas como
  **Não encontrada nos catálogos**, salvo quando há um pacote oficial Microsoft
  cadastrado. **Pesquisar fonte na web** abre a página da
  família, quando conhecida, ou uma busca pelo nome para conferência manual.
- Não extrai fontes incorporadas, não identifica fontes em imagens/vídeos/curvas
  e não abre documentos OLE ou planilhas incorporadas.
- Fontes escolhidas por estilos complexos de tabelas, gráficos, objetos herdados
  ou substituição automática de caracteres podem exigir conferência no PowerPoint.
  A coluna **Slides** é uma associação de referências, não uma prova de renderização.
- A versão atual dos catálogos pode distribuir uma versão diferente da fonte usada
  pelo autor; a aparência e as quebras de linha devem ser conferidas antes do evento.

## Compilar e testar

Execute `build.ps1` no PowerShell. O compilador do .NET Framework é usado sem NuGet.

Execute `tests/run.ps1` para os testes de leitura, múltiplos mestres, temas,
Open XML Strict, símbolos, fontes incorporadas, catálogos, falhas de rede,
downloads válidos/inválidos, cache e interface WinForms.

Os testes de download usam transporte simulado e uma fonte já existente no Windows,
sem distribuí-la no pacote. As consultas online não puderam ser verificadas no
ambiente de compilação, que bloqueou a resolução dos servidores externos.

Linha de comando opcional:

```powershell
.\PPT_Fontes-1.4.exe --scan "apresentacao.pptx" "relatorio.json"
.\PPT_Fontes-1.4.exe --resolve "apresentacao.pptx" "relatorio.json"
.\PPT_Fontes-1.4.exe --download "apresentacao.pptx" "C:\Fontes"
```

Na linha de comando, `--download` baixa as fontes classificadas como texto,
incluindo as já instaladas. Códigos de saída: 0 = concluído, 1 = erro de execução,
2 = consulta incompleta ou fonte/download pendente. `--scan` não consulta a internet.

Documentação dos catálogos:

- https://github.com/google/fonts
- https://fontsource.org/docs/api/fontlist
- https://fontsource.org/docs/api/font-id
- https://www.fontshare.com/about
- https://helpx.adobe.com/creative-cloud/apps/integration-with-other-apps/manage-fonts/install-fonts.html
- https://helpx.adobe.com/br/fonts/web/getting-and-using-fonts/package-font-files.html
