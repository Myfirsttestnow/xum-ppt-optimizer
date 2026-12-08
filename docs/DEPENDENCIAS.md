# Dependências e compatibilidade

O instalador e o pacote portátil usam Windows 10/11 x64 e .NET Framework 4.8. Os conversores
FFmpeg e ffprobe vêm junto do aplicativo. Não precisa instalar Python, Alley,
Format Factory ou pacotes de codecs para analisar arquivos e converter mídia.
Os comandos que controlam o PPT aberto, navegam aos slides ou renderizam pelo
PowerPoint exigem PowerPoint desktop instalado e uma apresentação salva.

## FFmpeg

- Compilação: Gyan 9.1 essentials para Windows x64.
- Origem: https://github.com/GyanD/codexffmpeg/releases/tag/9.1
- Código-fonte da versão: https://github.com/FFmpeg/FFmpeg/commit/74e4393595
- Licença e configuração completas: `tools/ffmpeg/LICENSE` e `README.txt`.
- O script `Suite/tools/bootstrap-ffmpeg.ps1` fixa a versão e verifica o SHA-256
  do ZIP e de cada executável antes de usá-los.
- Os programas são executados como processos separados. DXV3 é exportado pelo
  encoder DXV da compilação incluída; o codec resultante é conferido.

## Fontes

Análise local e ZIP de fontes instaladas funcionam sem internet. A busca nos
catálogos e os links Microsoft/Adobe dependem de internet. Fontes ativadas pelo
Adobe Fonts e fontes com restrição de exportação podem não fornecer um arquivo
transferível; o relatório informa a situação e os slides que usam a fonte.
O programa não concede licenças nem faz login no Adobe por outra pessoa.

## Atualizações

Usa HTTPS do repositório público `Myfirsttestnow/xum-ppt-optimizer`, sem login
no computador do usuário. A consulta automática ocorre no máximo uma vez a cada
24 horas. O pacote completo é conferido com SHA-256 e metadados do executável.
O atualizador recusa caminhos inseguros e mantém os arquivos substituídos em
uma pasta de recuperação. O executável ainda não tem assinatura Authenticode.

Na versão instalada, as atualizações usam o novo Setup.exe verificado e o
mesmo identificador de instalação, mantendo atalhos e desinstalação do Windows.
O compilador do instalador é Inno Setup 6.7.4, de Jordan Russell e Martijn Laan,
obtido de https://github.com/jrsoftware/issrc/releases/tag/is-6_7_4 com SHA-256
fixado. Ele não precisa estar instalado no computador de quem usa o aplicativo.

A cópia otimizada deve ser revisada no computador de exibição. O perfil inicial
prioriza detalhe e cor; compressão de vídeo e redimensionamento não garantem
perda imperceptível em todas as telas. GIF é opcional e pode aumentar tamanho
e consumo de CPU, especialmente com muitos objetos animados simultaneamente.
