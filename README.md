# Xum PPT Optimizer

**Desenvolvido pela XumWorks.** Uma ferramenta para preparar apresentações de
eventos: conferir fontes, listar vídeos, extrair mídias e criar uma cópia mais leve.

![Ícone Xum PPT Optimizer](Suite/assets/app-icon.png)

## Baixar e usar

Baixe o arquivo **Setup.exe** mais recente em
[Releases](https://github.com/Myfirsttestnow/xum-ppt-optimizer/releases/latest)
e siga o instalador em português. Ele inclui os conversores, cria um atalho no
menu Iniciar e permite criar um atalho na área de trabalho. A instalação é no
perfil do usuário, sem exigir administrador. Pode desinstalar pelo Windows.
Não é necessário fazer login no GitHub para baixar ou receber atualizações.

O ZIP portátil continua disponível como alternativa: extraia tudo e mantenha
`tools` junto do executável. Quem usar o instalador recebe atualizações pelo
instalador, com o registro de versão e desinstalação atualizados.

Windows 10/11 x64 com .NET Framework 4.8. Os conversores vêm no pacote. Os comandos
que usam o PowerPoint aberto exigem PowerPoint desktop. Analisar um arquivo salvo,
converter e extrair mídias funciona sem abrir o PowerPoint.

## Uma apresentação, todas as ferramentas

- **Visão geral:** número de slides, vídeos, imagens e fontes; acessos às tarefas.
- **Vídeos e imagens:** classificação manual e seleção múltipla; codec, formato,
  resolução e trechos usados; extração H.264/MP4 e DXV3/MOV; otimização em cópia.
- **Fontes:** fontes usadas por slide, faltantes no PC, busca nos catálogos,
  links Microsoft/Adobe e ZIP das fontes locais que permitem exportação.
- **Atualizações:** busca e download automático da release estável do GitHub;
  conferência SHA-256, aplicação ao fechar e opção de reiniciar.

A análise do arquivo é compartilhada entre as áreas. Trocar de PPT limpa as duas
listas e impede misturar mídias de uma apresentação com fontes de outra.
A análise local não consulta catálogos de fontes sem você escolher essa opção.

## Para deixar o PPT mais leve

Escolha a resolução da saída real (Full HD, 4K ou tamanho do LED), abra
**Otimizar apresentação** e revise o plano. O perfil inicial **Design / produto**
prioriza qualidade. Os vídeos podem conservar apenas o trecho usado em cada objeto,
com loop e propriedades mantidos no PPT. Imagens muito maiores que seu uso podem
ser reduzidas; perfis de cor e formatos especiais recebem tratamento conservador.

GIF é uma alternativa opcional, pode ficar maior e não preserva áudio ou comandos
de vídeo. Muitos GIFs simultâneos também podem exigir bastante processamento.
A ferramenta não promete que toda apresentação ficará menor nem que qualquer
compressão será imperceptível. Revise a cópia na tela de exibição antes do evento.

O arquivo original e as saídas existentes são preservados. Os relatórios indicam
trocas, arquivos compartilhados e casos que precisaram permanecer intactos.
O reparo de cópias cobre o resíduo específico de animação das versões anteriores;
não é um reparador geral de arquivos danificados.

[Guia de mídias](docs/MIDIAS.md) · [Guia de fontes](PPT_Fontes/README.md) ·
[Dependências e limites](docs/DEPENDENCIAS.md) · [Publicar atualizações](docs/PUBLICAR.md)

## Atualizar o programa

Com a consulta automática habilitada, o aplicativo verifica no máximo uma vez a
cada 24 horas. O pacote é preparado enquanto você trabalha e substituído somente
ao fechar. **Atualizar e reiniciar** faz a troca imediatamente quando não há uma
operação ativa. O arquivo de apresentações e as fontes do usuário não são enviados
para o GitHub. Downloads de fontes e consulta de novas versões exigem internet.

Um commit na branch `main` inicia a compilação e os testes no GitHub Actions.
Somente uma execução bem-sucedida publica a nova release para os outros computadores.
O código público contém apenas o programa e os recursos da marca.

## Contato

Dúvidas: [WhatsApp (11) 98761-4884](https://wa.me/5511987614884).

Xum PPT Optimizer · XumWorks
