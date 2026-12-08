# PPT Mídias - Otimizar e Extrair 2.0.1

## Correção 2.0.1

A conversão para GIF remove também os contêineres vazios dos comandos de vídeo.
As outras animações e pausas são preservadas; dependências de sincronização impedem
a remoção insegura. A otimização corrige esse resíduo de versões anteriores.

**Corrigir cópia** recupera arquivos já otimizados com esse problema específico,
sem recodificar mídias. Cria um novo `_corrigido.pptx` e preserva o arquivo escolhido.
Não é um reparador geral de apresentações danificadas.


Aplicativo para Windows que encontra vídeos no PowerPoint, permite classificá-los
manualmente e exporta cada ocorrência com o nome da apresentação e do slide.
Também cria uma cópia do PPT com os vídeos escolhidos convertidos e incorporados novamente.

## Otimizar PPT: vídeos e imagens

O botão **Otimizar PPT** reúne a otimização em uma cópia `_otimizado.pptx` (ou a
extensão original). Antes de começar, informe **Saída do PPT**: Full HD, 4K ou as
dimensões reais da saída/LED. A janela apresenta o plano de vídeos e a lista de
imagens com suas resoluções atuais, propostas e os critérios de preservação.

- **Design / produto — maior preservação** é o perfil inicial: MP4/H.264 CRF 18.
  **Equilibrado** usa CRF 20. Nenhum perfil promete perda imperceptível.
- Aplica exatamente o início/fim salvos em cada objeto e conserva o loop, recorte,
  camadas e demais edições como propriedades do PPT. O vídeo reencodificado contém
  só o trecho usado, sem aplicar o corte duas vezes.
- Mantém o FPS de origem até 60. Limitar a 30 é opcional e vem desmarcado.
- Ajusta a resolução ao uso no slide e à saída informada. Tela cheia de 4K pode
  virar Full HD quando a saída for Full HD. Recortes e ampliações precisam de mais
  pixels; casos complexos mantêm as dimensões. **Manter resolução original** é opcional.
- Pode incluir todos os usos dos mesmos vídeos em outros slides. O plano mostra
  os slides incluídos e cada objeto usa seu próprio corte. As categorias manuais
  não são alteradas pela otimização.
- Remove áudio apenas de objetos já marcados como sem som no PPT, se a opção
  estiver ativa. Outros áudios permanecem. Transparência possível, HDR, vídeo de
  mais de 8 bits e gama ampla são preservados nesse perfil.

Na aba **Imagens — revisar**, marque quais imagens tratar. A resolução proposta
considera o maior uso da imagem na apresentação, os recortes e uma margem de 2×
pixels para priorizar nitidez. Só reduz imagens suficientemente acima desse limite.
Desmarque **Reduzir imagens muito grandes** para permitir apenas compactação PNG
sem alterar os pixels.

- PNG sem redimensionamento: recomprime os dados mantendo os pixels e os outros
  blocos do PNG, inclusive os metadados de cor.
- PNG redimensionado: preserva o canal alpha. JPEG redimensionado usa compressão
  de alta qualidade e amostragem de cor 4:4:4. Redimensionar muda os pixels e precisa
  de conferência visual para fotografia de produto, texturas e detalhes finos.
- Perfil/gama de cor, CMYK, orientação especial, profundidade acima de 8 bits,
  ampliações, grupos e usos em partes não modeladas protegem a resolução. JPEG
  protegido é mantido; PNG protegido ainda pode receber compactação sem alterar pixels.
- Vetores, GIFs, PNGs animados e formatos especiais são preservados.
- Só substitui arquivos que ficaram menores. Uma mídia original só é retirada se
  nenhum relacionamento restante precisar dela. A cópia completa pode aumentar
  quando originais compartilhados precisam continuar; o programa informa isso.

O plano inicial lê imagens e pode ser cancelado. O relatório JSON inclui as
trocas de vídeos e imagens. O PPT original e os arquivos já existentes são preservados.
Os textos, formas e animações continuam como objetos da apresentação.

## Vídeos principais: revisar e extrair

O botão **Vídeos principais** lista os vídeos que ocupam a tela ou têm reprodução
em tela cheia ativada. Sugere marcar os que ocupam pelo menos 95% do slide, sem
objetos visíveis por cima, sem loop e sem indícios de geometria/visibilidade incerta.
Slides ocultos não são marcados inicialmente. A detecção usa as camadas salvas;
as animações podem mudar o resultado e a seleção precisa ser revisada.

Escolha **H.264 — .mp4** ou **DXV3 — .mov** e clique em **Exportar selecionados**.
Essa confirmação marca/classifica os itens escolhidos para a extração, e usa as
configurações de edições da janela principal. O modo direto aplica corte de tempo
e recorte retangular; outras edições podem exigir a renderização nativa existente.
Os arquivos recebem nome da apresentação e slide, na pasta do PPT. A extração
não retira os vídeos da apresentação nem troca o arquivo analisado pela cópia otimizada.

Vídeos em loop ou com objetos por cima permanecem disponíveis para seleção manual.
A tabela principal continua mostrando todos os vídeos, codec, extensão, tamanho,
classificação, duração original/trecho e recomendação de resolução.

## Começar

1. Extraia a pasta inteira do pacote completo. Mantenha `tools/ffmpeg` junto do aplicativo.
2. Abra `PptVideoSeparador-2.0.1.exe`. Não exige instalação nem conta de GPT.
3. Salve a apresentação no PowerPoint (Ctrl+S). Use **Escolher PPT**, arraste o arquivo
   ou clique em **Usar PPT aberto**.
4. Confira cada vídeo e escolha a **Sua classificação**: Fundo, Tela cheia, Vídeo no
   slide ou Revisar. A sugestão não é aceita automaticamente.
5. Marque os vídeos desejados na coluna **Usar**. Essa marcação também permite
   escolher um lote para recolocar no PPT. Ctrl/Shift seleciona várias linhas.
   **Selecionar slide** destaca todos os vídeos do slide atual de uma vez.
6. Para classificar em lote, escolha em **Aplicar a**: linhas selecionadas,
   caixas marcadas ou todos do slide atual. Escolha a categoria e clique em **Aplicar**.
   Não é necessário classificar cada linha individualmente.

## Recomendação automática de resolução

A tabela agora mostra **Codec** e **Extensão** separadamente. O codec é lido da
faixa de vídeo incorporada: H.264, H.265/HEVC, DXV3, ProRes, entre outros. A extensão
é a finalização do arquivo armazenado no PPT, como `.mp4`, `.mov` ou `.wmv`.
Passe o mouse na coluna Codec ou selecione a linha para ver o nome técnico, a tag
e o contêiner detectado. O programa não usa a extensão para adivinhar o codec.
Vídeos vinculados/online ficam como **Não verificado**; falhas de leitura são
indicadas como **Não identificado**, com o motivo nos detalhes.

A versão do DXV é exibida quando confirmada no cabeçalho do primeiro quadro.
Se não for possível confirmá-la, aparece **DXV**, com uma observação nos detalhes.
Essa leitura não converte nem altera os vídeos da apresentação.

A análise lê a resolução e o FPS reais das mídias incorporadas e mostra uma coluna
**Resolução sugerida**. Selecione uma linha para ler o motivo ou passe o mouse sobre
a célula. Os vídeos vinculados e arquivos que o conversor não consegue ler ficam
sem recomendação, com a explicação disponível nos detalhes.

Escolha **Saída do PPT**: Full HD, 4K ou largura/altura personalizada do LED.
Full HD é a opção inicial e precisa corresponder à saída usada no evento.
Mudar essa saída recalcula as sugestões sem alterar categorias ou marcações.

O cálculo considera a área que o objeto ocupa na tela, a resolução original e o
recorte espacial. Ajusta o slide inteiro à saída, preservando sua proporção, com
eventuais faixas vazias. Usa margem de 10% e arredonda a altura para um patamar
de resolução, conserva a proporção e não cria pixels acima da origem. Mantém o FPS
original até o limite de 60 FPS. Avisos indicam quando faltam pixels na origem.

Vídeos em tela cheia, objetos com animação de escala/movimento, geometria complexa
ou orientação especial conservam as dimensões originais de forma conservadora.
Efeitos/zoom feitos fora do PPT e distância do público não são conhecidos pelo programa.
A estimativa trata de resolução e fluidez; não comprova que a compressão ou a paleta
do GIF sejam imperceptíveis. Rostos, textos e degradês precisam de conferência visual.

## Converter e recolocar vídeos dentro do PPT

Clique em **Converter e recolocar no PPT**. Não é necessário classificar os objetos
como Fundo: a conversão também aceita Vídeo no slide, Tela cheia e A classificar.
A categoria manual é preservada. Escolha no campo **Quais vídeos**:

- **Todos os vídeos do slide atual**: por exemplo, todos os vídeos do slide 058.
- **Linhas selecionadas na tabela**: selecione com Ctrl/Shift para escolher objetos específicos.
- **Todos os vídeos marcados na coluna Usar**: usa as caixas de seleção da tabela.
- **Somente os fundos marcados**: mantém o filtro de fundos da versão anterior.

Se houver várias linhas selecionadas, elas serão a opção inicial. Ao selecionar
uma linha, a opção inicial será todos os vídeos do slide dessa linha. Confira o
total e os slides exibidos antes de criar a cópia. Vídeos vinculados/online não
entram nessas opções; incorpore-os primeiro.

Para reduzir o arquivo de um slide com vários vídeos, escolha todos os vídeos
desse slide e use MP4/H.264 com **Manter só o trecho usado**. Se preferir GIF,
selecione GIF animado: cada vídeo escolhido vira um GIF separado. Isso pode diminuir
o arquivo, mas não garante menos carga de reprodução.

| Opção | Resultado na cópia | Configuração inicial |
| --- | --- | --- |
| MP4/H.264 comprimido | Continua como vídeo; conserva as configurações de reprodução, recorte, efeitos, posição e camadas no PPT | Resolução/FPS recomendados por vídeo, CRF 20, mantém áudio |
| GIF animado | Passa a ser imagem animada; conserva posição, camadas e recorte espacial; aplica o corte de tempo ao GIF | Resolução recomendada por vídeo, limite inicial de 12 FPS ajustável, até 128 cores, em loop |

Quando a seleção tem metadados medidos, a janela escolhe **Automática por vídeo**.
Nesse modo cada objeto recebe sua recomendação, inclusive em um mesmo slide. No MP4,
FPS fica desativado porque é definido individualmente pela origem. No GIF, a resolução
continua automática e você pode escolher o limite de FPS: começa em 12 FPS e nunca
ultrapassa o FPS da origem. Menos FPS diminui o tamanho e a fluidez. Mudar o formato
para GIF conserva a resolução automática. A sugestão aparece na tabela para consulta.

Você pode trocar por um limite manual de resolução/FPS. Sem metadados, a janela
começa em MP4 720p/24 FPS; ao escolher GIF manual, começa em 360p/12 FPS. O modo
manual usa CRF 26 no MP4. O modo automático prioriza qualidade com CRF 20. A
checagem por mídia vem ativa no MP4 e desativada no GIF. Nenhuma dessas opções garante um arquivo menor.

Você pode mudar o limite de resolução/FPS, manter áudio no MP4 e escolher loop no
GIF. A proporção da imagem é mantida e a resolução não é ampliada.

**Manter só o trecho usado no PPT** vem ativado. Tanto MP4 quanto GIF usam exatamente
o início e o fim salvos em **Cortar Vídeo** para cada objeto. Não há duração fixa:
um trecho de 3, 17 ou 42 segundos gera uma mídia com essa duração. A coluna
**Original → trecho** mostra a duração completa e a duração aproveitada. Sem cortes
salvos, o programa usa o vídeo inteiro; não tenta adivinhar um trecho.

No MP4, o corte é incorporado ao arquivo e os marcadores de corte são removidos
da cópia, evitando cortar duas vezes. O loop do objeto é mantido. No GIF, o loop
segue a opção escolhida na janela. Desativar a opção mantém o arquivo inteiro;
o MP4 conserva os cortes como metadados do objeto. Vídeos com bookmarks ou início
interativo que seriam afetados pela remoção do tempo cortado são recusados com
explicação. Conservar a mídia completa é uma alternativa para esses casos.

A mídia original deixa a cópia somente quando nenhum outro objeto ainda a usa.
O arquivo de apresentação original permanece intacto.

GIF não tem áudio nem os controles de vídeo. Sua repetição segue a opção escolhida,
em vez da programação original. Fundos com bookmarks ou dependências de tempo
incompatíveis não são substituídos; o relatório informa o motivo. Confira o GIF no
modo Apresentação do PowerPoint desktop.

## Muitos vídeos simultâneos: fundo único (experimental)

O botão **Combinar vídeos em 1 fundo** cria um único MP4 em loop no lugar dos vídeos
selecionados do mesmo slide. Foi pensado para casos como o slide 58, com muitos
vídeos pequenos tocando juntos. É uma opção diferente de converter cada objeto em GIF.

1. Clique em uma linha do slide ou selecione vários vídeos com Ctrl/Shift.
2. Clique em **Combinar vídeos em 1 fundo** e confira a seleção.
3. Escolha a duração do ciclo conjunto, altura e FPS. A duração inicial usa o maior
   trecho medido; cada vídeo continua usando seu próprio corte salvo no PPT.
4. Crie a cópia e confira a composição e a emenda do loop no PowerPoint.

O PowerPoint desktop renderiza as camadas até o último vídeo selecionado.
Imagens, formas e textos intercalados nessas camadas entram no vídeo; a janela
informa quantos objetos serão incorporados. Objetos acima dessa faixa de camadas
continuam separados e editáveis. Todos os vídeos dentro dessa faixa precisam ser
selecionados. Vídeos agrupados ou herdados de mestre/layout precisam ser movidos
para objetos individuais no próprio slide antes de combinar.

O fundo final é MP4/H.264 sem áudio, ocupa o slide inteiro e repete em loop. As
animações da camada de fundo começam juntas. Ciclos com durações diferentes podem
mostrar uma emenda no reinício do conjunto. O objetivo é reduzir a quantidade de
mídias simultâneas: o tamanho final não é garantido, especialmente se outros slides
ainda usam os arquivos originais. O PPT original é preservado. Aceita `.pptx`.

**A combinação ainda não foi validada de ponta a ponta no PowerPoint real.** O
ambiente de teste bloqueou o acesso ao Office com `E_ACCESSDENIED`. Os testes
automatizados conferem o plano de camadas para vinte vídeos, a preservação dos
objetos da frente e os casos recusados, mas não comprovam a reprodução do MP4
combinado. Por isso a interface identifica a opção como experimental.

**Trocar somente vídeos que gerarem arquivos menores** compara cada mídia, sem
descartar a cópia pronta por causa do tamanho total do PPT. Vem ativado no MP4 e
desativado ao escolher GIF, para permitir a conversão solicitada. Você pode marcar
ou desmarcar o filtro. A cópia é salva com aviso se ficar maior.

Se os slides 13 e 14 compartilharem o mesmo vídeo, converter só o slide 14 não
permite excluir o vídeo original, pois o slide 13 ainda precisa dele. O PPT pode
aumentar mesmo se o GIF individual for menor. O relatório mostra os slides que
continuam usando a mídia original. O programa preserva esses usos.

GIF não é necessariamente menor que vídeo. Reduzir resolução e FPS altera detalhes
e fluidez da imagem. A troca em um slide não promete reduzir o PPT completo.

A cópia é salva na mesma pasta, por exemplo `Convenção_videos_gif.pptx`.
O original permanece intacto. Saídas existentes não são sobrescritas. O relatório
JSON registra mudanças, tamanhos, avisos e falhas. Cancelar descarta a cópia incompleta.

Mídia original usada também em outro objeto é mantida para esse objeto; isso pode
impedir a redução total. Objetos de mestre/layout compartilhados precisam ser
incluídos na seleção em todas as aparições. Objetos com representações
alternativas, apresentações assinadas digitalmente e formato Strict Open XML não
são substituídos automaticamente.

## Exportar vídeos separados

Escolha **Formato de saída**, as edições desejadas e **Exportar marcados**. Todos
os marcados precisam estar classificados. A saída fica na pasta do PPT, opcionalmente
em subpastas por categoria. Exemplo: `Convenção_slide_012_tela_cheia_01_dxv3.mov`.
CSV e JSON registram resultados, classificação, codec, duração, hashes, avisos e erros.

| Saída | Arquivo | Vídeo | Áudio |
| --- | --- | --- | --- |
| Original | Extensão da mídia | Cópia dos bytes, sem converter | Original |
| H.264 | .mp4 | libx264, CRF 18, medium, YUV 4:2:0 | AAC 192 kb/s por faixa |
| DXV3 | .mov | Normal Quality, No Alpha, DXT1 | PCM 16 bits por faixa |

A conversão usa FFmpeg no próprio programa; não precisa abrir Alley ou Format Factory.
H.264 e o perfil DXV3 incluído não conservam transparência. DXV3 se destina ao fluxo
do Resolume/Alley e costuma gerar arquivos grandes. Arquivos existentes são preservados.

No modo direto, **Aplicar cortes e recorte** aplica início/fim e enquadramento
retangular salvos no objeto. Mantém os pixels da região restante e os timestamps;
H.264 pode acrescentar uma borda de 1 pixel para dimensões pares. Efeitos que não
podem ser reproduzidos nesse modo geram erro, sem fingir que foram preservados.
Desative a opção para converter a mídia completa. **Original** sempre recupera o
arquivo completo. As faixas de áudio são convertidas; fontes silenciosas continuam
silenciosas. Codec, dimensões, áudio, duração e cabeçalho DXV3 são conferidos.

## Escolher outras edições na exportação

**Escolher outras edições** abre a seleção por lote: corte de tempo, recorte,
rotação/espelhamento, cor, efeitos, máscaras/molduras, animações, sobreposições,
fundo, posição/tamanho e ajustes de áudio. Usa o PowerPoint desktop para renderizar
uma cópia temporária e depois converte para H.264/DXV3. Essas opções valem para a
exportação separada, não para converter e recolocar os vídeos no PPT.

O resultado usa o quadro do slide. Sem fundo, a área vazia fica preta. Outros vídeos
ficam fora da composição. Cliques automáticos usam o intervalo escolhido; duração
fixa ajuda a controlar loops. Cancelar aguarda a etapa do Office terminar. Recursos
específicos do PowerPoint, ações interativas e extensões podem alterar o resultado.

**A renderização nativa ainda precisa de validação no PowerPoint real.** Os testes
automatizados desta entrega verificam extração, conversão direta e reinserção de
fundos; não comprovam a reprodução de todos os efeitos pelo Office.

## Requisitos e compatibilidade

- Windows 10/11 de 64 bits para os conversores incluídos; .NET Framework 4.8.
- PowerPoint desktop para renderizar, usar o PPT aberto e localizar slides.
  Escolher um arquivo e otimizar/exportar diretamente não dependem do PowerPoint.
- `.pptx`, `.pptm`, `.ppsx`, `.ppsm`, `.potx` e `.potm`, sem senha e totalmente
  baixados. Salve `.ppt` antigo como `.pptx`. A otimização conserva a extensão.
- Vídeos vinculados/online são listados, mas não baixados nem substituídos. Incorpore-os.
- Macros são copiadas como dados na otimização; o programa não as executa.
- Os slides seguem a ordem da apresentação, incluindo os ocultos.
- A classificação final é manual; as sugestões consideram tamanho, camadas e reprodução.
- A análise não identifica necessariamente todos os recursos ou extensões do Office.

Confira uma apresentação sua no modo Apresentação, incluindo áudio, qualidade e
animações, antes de usar a saída em um evento.

## Componentes e fontes

O programa procura `ffmpeg.exe` e `ffprobe.exe` em `tools/ffmpeg`, junto do aplicativo,
na pasta do projeto ou no PATH. O pacote completo inclui FFmpeg 9.1 Essentials,
compilado por Gyan Doshi, com licença e README. Não altera Alley nem Format Factory.

- FFmpeg: https://ffmpeg.org/
- Provedores de builds: https://ffmpeg.org/download.html
- Build utilizado: https://www.gyan.dev/ffmpeg/builds/
- Arquivo do build: https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip
- Código-fonte do build: https://github.com/FFmpeg/FFmpeg/commit/74e4393595
- Configuração e versões das bibliotecas: `tools/ffmpeg/README.txt`.
- Licença do build: `tools/ffmpeg/LICENSE` (GPLv3).
- Estrutura de vídeo no PPT: https://learn.microsoft.com/en-us/office/open-xml/presentation/how-to-add-a-video-to-a-slide-in-a-presentation
- Relacionamento de mídia: https://learn.microsoft.com/en-us/openspecs/office_standards/ms-pptx/922b7818-6e5f-4641-a9c5-fab4063ec124

Os conversores rodam como processos separados. O código-fonte do separador e seus
testes acompanham o pacote.

## Compilar e testar

```powershell
.\build.ps1
python -m unittest discover -s tests -p 'test_*.py' -v
```

Os testes precisam de Python 3 e dos conversores em `tools/ffmpeg`. Usam pacotes
OOXML sintéticos e vídeos reais de laboratório. Cobrem classificação, extração,
H.264/DXV3, áudio, cortes, recortes, mídias repetidas, cancelamento, reinserção
MP4/GIF, três minutos cortados para dez segundos nos dois formatos, cortes diferentes
na mesma mídia, proteção de bookmarks, planejamento de vinte loops com imagem
intercalada e título editável, seis GIFs no slide 58, inicialização da janela e seleção sem mudar a categoria,
mídias compartilhadas, mestre/layout, macros, recomendações com recorte/4K/animação,
conversão por objeto, classificação em lote e colisões de nomes. Não
substituem uma conferência no PowerPoint real.

Exemplos de linha de comando:

```powershell
.\dist\PptVideoSeparador-2.0.1.exe --analyze "C:\Eventos\Convenção.pptx" "C:\Eventos\analise.json" --advise --output-width 1920 --output-height 1080
.\dist\PptVideoSeparador-2.0.1.exe --export "C:\Eventos\Convenção.pptx" "C:\Eventos\resultado.json" --use-suggestions --format dxv3 --apply-ppt-edits
.\dist\PptVideoSeparador-2.0.1.exe --replace-in-ppt "C:\Eventos\Convenção.pptx" "C:\Eventos\videos.json" --slides 58 --format gif --auto-resolution --output-width 1920 --output-height 1080
```

Na CLI, `--slides` inclui explicitamente todos os vídeos dos slides indicados, sem
alterar a classificação. Use a interface para escolher objetos individualmente.
Opcionais: `--format mp4|gif`, `--fps 12`, `--remove-audio`, `--allow-larger`, `--only-smaller-media`, `--keep-entire-media`,
`--auto-resolution`, `--output-width`, `--output-height`. A recomendação CLI é
incluída na análise com `--advise`; a interface já faz essa medição automaticamente.
O comando antigo `--optimize-backgrounds` continua disponível. A exportação CLI
exige `--use-suggestions`; na interface a decisão
é manual. Os relatórios precisam de nomes novos. Saída 0: concluído; 1: falha de
entrada/configuração; 2: erros em objetos individuais.

Planejar um fundo sem abrir o Office: `--composite-plan arquivo.pptx plano.json --slides 58`.
Criar o fundo experimental: `--combine-backgrounds arquivo.pptx resultado.json --slides 58 --duration 30 --height 1080 --fps 30`.
`--duration` nesse comando define o ciclo do conjunto, não substitui o corte de cada objeto.
Para testar a integração nativa com uma apresentação pequena gerada pelo próprio
teste: `./tests/native_composite_smoke.ps1 -Run`. Requer PowerPoint desktop e acesso
ao Office; não altera apresentações já abertas.
