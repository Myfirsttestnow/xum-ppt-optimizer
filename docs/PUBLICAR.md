# Publicar uma atualização

1. Altere o código, ícone ou documentação no repositório.
2. Envie para a branch `main` do GitHub.
3. A ação **Build, test and publish Windows** baixa o FFmpeg fixado, compila,
   executa os testes de mídias, fontes e atualização, cria o instalador e testa
   instalação, atualização e desinstalação antes de publicar a release.
4. A versão é `3.0.N`, onde `N` é o número da execução do workflow. Uma release
   que já existe não é sobrescrita. Reexecutar o mesmo workflow não cria uma
   versão diferente; para uma nova versão, envie outro commit ou use Run workflow.
5. Os programas instalados consultam a release estável mais recente. Preparam o
   download verificado e aplicam ao fechar, com opção de reiniciar imediatamente.

Editar um arquivo no GitHub não é uma atualização por si só: é necessário que
o workflow termine com sucesso e publique o pacote. Nenhuma apresentação,
fonte de cliente ou arquivo de trabalho entra no pacote; o empacotador usa uma
lista explícita de fontes do programa e binários de conversão.

## Compilar localmente

```powershell
.\Suite\tools\bootstrap-ffmpeg.ps1
.\Suite\build.ps1 -Version 3.0.0
$env:XUM_TEST_EXE = Join-Path $pwd 'dist\XumPPTOptimizer.exe'
python -m unittest discover -s tests -p 'test_*.py' -v
.\PPT_Fontes\tests\run.ps1
python Suite/tests/run_tests.py
python Suite/tools/package.py --version 3.0.0
.\Suite\tools\bootstrap-inno.ps1
python Suite/tools/build-installer.py --version 3.0.0
```

Python 3 é necessário apenas para desenvolvimento/testes e empacotamento.
O usuário final executa o Setup.exe em português. O ZIP portátil é uma opção;
se usado, deve ser extraído inteiro com `tools` ao lado do EXE e ficar em uma
pasta onde o usuário tenha permissão de gravação.
