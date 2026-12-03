**Português (Brasil)** · [English](README.en.md) · [Español](README.es.md) · [Français](README.fr.md) · [Deutsch](README.de.md) · [Italiano](README.it.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [简体中文](README.zh-CN.md) · [Русский](README.ru.md) · [Polski](README.pl.md) · [हिन्दी](README.hi.md) · [العربية](README.ar.md)

<p align="center"><img src="assets/icone/mexerica-1024.png" width="128" alt="Mexerica"></p>

<h1 align="center">Mexerica</h1>

<p align="center">Converta e edite arquivos sem abrir programa nenhum: arraste o arquivo, aperte <b>Espaço</b> e solte na opção.</p>

<p align="center"><a href="https://oitalao.github.io/Mexerica/">oitalao.github.io/Mexerica</a></p>

<p align="center">
  <img src="assets/telas/roda-converter.png" width="260" alt="Roda Converter">
  <img src="assets/telas/roda-ferramentas.png" width="260" alt="Roda Ferramentas">
  <img src="assets/telas/roda-acoes.png" width="260" alt="Roda Ações">
</p>

O Mexerica é uma versão para Windows da ideia do [Tangerine](https://tangerineformac.com), do Mac. Ele fica na bandeja do sistema. Quando você arrasta um ou mais arquivos e aperta Espaço sem soltar o mouse, aparece uma roda em volta do cursor com o que dá para fazer com eles. O resultado é salvo ao lado do original, que nunca é alterado. As conversões acontecem no seu computador e nenhum arquivo seu é enviado para a internet. O Mexerica só usa a internet para procurar versões novas e para baixar o que você arrastar de um site.

**Novo na versão 1.1:** muito mais formatos (RAW, PSD, Kindle, Outlook, legendas, fontes, 3D, mapas, CAD, ISO, DMG e outros), Word, Excel e PowerPoint sem LibreOffice, pastas que convertem sozinhas, conversões recentes, roda personalizável com predefinições, arrastar direto do navegador, 13 idiomas, linha de comando e aviso de atualização. Veja [como usar cada recurso](#recursos-e-onde-ficam).

## Como usar

| Ação | O que fazer |
|---|---|
| Abrir a roda | Arraste arquivos e, sem soltar, aperte **Espaço** |
| Trocar de roda | **Espaço** de novo, ou **Shift** (Converter), **Ctrl** (Ferramentas), **Alt** (Ações) |
| Escolher | Solte o arquivo em cima da opção, ou use as **setas** e **Enter** |
| Cancelar | **Esc** |
| Pelo teclado | Selecione arquivos no Explorador ou na área de trabalho e aperte **Ctrl + Shift + Espaço** |
| Tela de toque | Segure o dedo parado um instante e arraste |
| Botão direito | Selecione os arquivos, clique com o botão direito e use o submenu **Mexerica** (no Windows 11, em "Mostrar mais opções") |

Vários arquivos são processados ao mesmo tempo. Trocar só o formato do vídeo (MKV, MOV, MP4) é feito sem recodificar quando dá, em segundos e sem perder qualidade. Quando precisa recodificar, o Mexerica usa a placa de vídeo (NVIDIA, Intel ou AMD), se houver.

Teclas, qualidade e pasta de saída mudam nas Configurações (clique duplo no ícone da bandeja, ou abra o Mexerica de novo).

## O que ele faz

**Converter**
- Imagens: JPG, PNG, WebP, HEIC, AVIF, JPEG XL, JPEG 2000, TIFF, BMP, GIF, APNG, ICO, ICNS, PSD, TGA, DDS, QOI, PCX, SVG (vetorizando a imagem) e PDF
- Imagens só como entrada: RAW de câmera (CR2, CR3, NEF, ARW, DNG e outros), PSB, DICOM, EXR, HDR, XCF, JPEG XR, CUR, PPM, EPS, PS, AI, EMF, WMF e SVGZ
- Áudio: MP3, M4A (AAC e ALAC), WAV, FLAC, OGG, Opus, AIFF, WMA, WavPack, TTA, AC3, E-AC3 e W64 (também lê APE, DSF, DFF, DTS, AMR, MKA, CAF, AU e MPC)
- Vídeo: MP4 (H.264, HEVC ou AV1), MOV, MKV, WebM, AVI, WMV, GIF e WebP animados, APNG, MP4 720p e MP3 (também lê VOB, OGV, MXF, ASF, RM/RMVB, DivX e F4V)
- Live Photo do iPhone e Motion Photo do Android: tira o vídeo da foto
- PDF para DOCX, PPTX, XLSX, EPUB, TXT, Markdown, JPG e PNG (todas as páginas)
- Documentos, planilhas e apresentações do Office, com ou sem LibreOffice; HWP e HWPX; HTML, Markdown, RTF e ODT
- E-books: EPUB, KEPUB (Kobo), MOBI, AZW, AZW3, FB2, HTMLZ e TXTZ; quadrinhos CBZ, CBR, CB7 e CBT para PDF e EPUB
- E-mails EML e MSG (Outlook) para HTML, TXT ou PDF, com os anexos num ZIP
- Legendas: SRT, ASS/SSA, VTT, SMI, LRC, TTML, SUB e SCC, com acentos de arquivos antigos preservados
- Dados: JSON, JSONL, YAML, TOML, XML, CSV e TSV entre si; contatos vCard para planilha e de volta
- Fontes: TTF, OTF, WOFF, WOFF2 e EOT
- Modelos 3D: GLB, glTF, STL, OBJ, 3MF e PLY (FBX como entrada) e prévia em imagem
- Mapas: GeoJSON, KML, KMZ, GPX, Shapefile e CSV com coordenadas
- CAD: DWG e DXF entre si e para PDF, SVG e imagem; SVG para DXF e DWG
- Compactados: ZIP, 7Z, TAR, TAR.GZ, TAR.XZ e TAR.BZ2 (também lê RAR, ISO, CAB, DMG, WIM, ARJ, LZH, CPIO, RPM, DEB, ZST, LZ, LZMA e Z)

A roda só oferece o que faz sentido para aquele arquivo: vídeo sem som não oferece MP3, foto parada não oferece APNG, planilha que não é de contatos não oferece vCard.

**Ferramentas**
- Comprimir imagem, vídeo, áudio e PDF por nível, por porcentagem ou para um tamanho exato
- Editor de foto: recortar, ajustar cor, setas, retângulos, caneta, texto e tarjas (preta, desfoque ou pixel)
- Fundo e margem para imagens, colagem de várias fotos, imagens em PDF, tons de cinza, leitura de QR Code
- Remover fundo de foto com IA (modelo local, isnet-general-use; nada sai do computador)
- Metadados: ver tudo, editar título, autor e outros campos, apagar localização ou tudo
- Editor de vídeo com linha do tempo: vários vídeos e fotos, dividir, apagar pedaços, mudar a ordem arrastando, aparar pelas bordas, velocidade e volume de cada pedaço, desfazer, e exportar em 9:16, 1:1, 16:9 ou no formato original
- Vídeo: recortar a imagem, velocidade, dividir, tirar um quadro ou todos, extrair o áudio e as legendas, girar, mudar a resolução, tirar o som, juntar
- Áudio: cortar trecho, normalizar o volume, bipe por cima de trechos, mono e estéreo, velocidade, dividir, juntar
- PDF: organizar páginas (reordenar, girar, apagar), dividir (as partes ficam ao lado do original, numa pasta ou num ZIP), juntar e tarjar de verdade (o texto escondido some e o resto da página continua pesquisável)
- PDF também: juntar arquivos de tipos diferentes (Word, planilha, imagem e PDF) num PDF só, na ordem e com o nome que você escolher; OCR que deixa o PDF escaneado pesquisável, mesmo com página de lado ou de cabeça para baixo; numerar páginas e carimbar "Doc. 01"; caber num limite de envio (comprime e, se preciso, divide em partes); PDF/A; senha
- Renomear vários arquivos de uma vez por modelo ("Doc. {n} - {nome}"), com prévia e desfazer
- Legendas: atrasar ou adiantar o tempo; fontes: folha de amostra; compactados: extrair e testar a integridade

**Ações**: compartilhar (Compartilhamento por Proximidade do Windows), deixar flutuando na tela, copiar ou mover para uma pasta, copiar o caminho e abrir o terminal na pasta.

## Recursos e onde ficam

As Configurações abrem com clique duplo no ícone do Mexerica perto do relógio, ou abrindo o Mexerica de novo pelo menu Iniciar. O menu do ícone (botão direito) tem o resto.

| Recurso | Para que serve | Onde fica |
|---|---|---|
| **Pastas monitoradas** | Tudo o que cair numa pasta é convertido sozinho. Ex.: toda foto HEIC que chega em Downloads vira JPG. Também pode comprimir o que passar de um tamanho (ex.: PDF acima de 4 MB) ou converter e comprimir; o que já está na pasta entra junto | Configurações → Pastas monitoradas → **Adicionar pasta…** |
| **Conversões recentes** | Lista do que foi feito, com busca, miniatura e botões para abrir, abrir com outro programa, mostrar na pasta ou desfazer (o arquivo novo vai para a Lixeira) | Botão direito no ícone → **Conversões recentes…** |
| **Personalizar a roda** | Arrastar as fatias para o lugar que quiser e esconder o que você não usa | Configurações → Roda |
| **Predefinições** | Uma fatia sua na roda. Ex.: "Site" = JPG, qualidade 80, até 1600 px, sem localização; ou "MP3 leve" | Configurações → Predefinições → **Nova predefinição…** |
| **Fatia de ferramenta** | Uma ferramenta com os ajustes já escolhidos, sem abrir janela. Ex.: "Comprimir PDF até 4 MB" | Na janela da ferramenta: **Guardar como fatia…** |
| **Repetir** | Refaz nos arquivos de agora a última conversão ou ferramenta, com os mesmos ajustes | Roda Ações → **Repetir** |
| **O que foi copiado** | Converter uma imagem copiada ou um print de tela | Sem nada selecionado, **Ctrl + Shift + Espaço**; ou botão direito no ícone → **Converter o que foi copiado…** |
| **Pasta por tipo e substituir o original** | Mandar cada tipo de arquivo novo (imagem, vídeo, áudio, PDF, documento) para uma pasta própria; ou pôr o arquivo novo no lugar do original, que vai para a Lixeira | Configurações → Arquivos novos |
| **Levar as configurações** | Exportar e importar tudo para outro computador; o Mexerica também guarda sozinho uma cópia por dia | Configurações → Geral → Suas configurações |
| **Word, Excel e PowerPoint** | Com o Microsoft Office instalado, os arquivos dele são convertidos pelo próprio Office; sem ele, pelo LibreOffice | Automático |
| **Tema e transparência** | Roda clara, escura ou igual ao Windows, mais ou menos transparente | Configurações → Roda → Aparência |
| **Roda com lados** | Quando há muitas opções, a roda ganha mais de um lado | **Tab** ou rodinha do mouse com a roda aberta |
| **Direto do navegador** | Converter uma imagem ou um arquivo de um site sem baixar antes | Arraste a imagem ou o link do site, aperte **Espaço** e solte na opção. O arquivo fica em Downloads |
| **Idioma** | Português, inglês, espanhol, francês, alemão, italiano, japonês, coreano, chinês, russo, polonês, hindi e árabe | Configurações → Geral |
| **Atualizações** | Aviso perto do relógio quando sai versão nova; um clique atualiza. O arquivo baixado é conferido (SHA-256) antes de instalar | Configurações → Geral → Atualizações (procurar agora ou desligar o aviso) |
| **Verificar integridade do programa** | Confere se as ferramentas (FFmpeg, Ghostscript, qpdf, ExifTool, LibreOffice), o menu do botão direito e a pasta de dados estão bem | Botão direito no ícone → **Verificar integridade do programa…** |
| **Linha de comando** | Tudo o que a roda faz, pelo Prompt ou em scripts | Veja [Linha de comando](#linha-de-comando) |
| **IAs de linha de comando** | Se o Claude Code ou o Codex estiverem instalados, o Mexerica deixa para eles um guia de uso do comando `mexerica`, atualizado a cada versão, para que usem o Mexerica em vez de instalar outros programas | Automático; desinstalar o Mexerica apaga o guia |

Atalhos (.lnk) são seguidos até o arquivo de verdade, e arquivo vazio é avisado antes de tentar.

## Instalar

1. Baixe o `Mexerica-<versão>-instalador.exe` na página de **Releases** (à direita, nesta página).
2. Abra o arquivo baixado e clique em **Avançar** até o fim. Não precisa de senha de administrador.
3. Se o Windows mostrar "O Windows protegeu o computador", clique em **Mais informações** e depois em **Executar assim mesmo**. O aviso aparece porque o instalador não tem assinatura digital paga, não por haver algo errado.

Ao terminar, uma janela explica como usar. O Mexerica abre sozinho quando o computador liga (dá para desligar no menu da bandeja). Para remover: **Configurações → Aplicativos → Aplicativos instalados → Mexerica → Desinstalar**. Isso tira também o menu do botão direito e as configurações.

Requisitos: Windows 10 (versão 2004 ou mais nova) ou Windows 11, 64 bits. Não é preciso instalar mais nada. O [LibreOffice](https://pt-br.libreoffice.org) é opcional: com ele, documentos, planilhas e apresentações saem mais fiéis ao original. Se faltar, o instalador oferece; se você recusar, o Mexerica converte por conta própria.

## Linha de comando

O instalador põe o comando `mexerica` no Prompt de Comando e no PowerShell; ele faz tudo o que a roda faz e funciona em qualquer pasta:

```powershell
mexerica converter *.heic --para jpg                      # converte tudo para JPG, ao lado dos originais
mexerica converter video.mov --para mp4 -o D:\Saida      # escolhe a pasta de saída
mexerica opcoes planilha.xlsx                             # lista o que dá para fazer com o arquivo
mexerica ferramenta Comprimir foto.jpg --p modo=pct --p pct=50
mexerica ajuda Dividir contrato.pdf                       # mostra os ajustes da ferramenta e os valores padrão
mexerica ferramenta Dividir contrato.pdf --p saida=zip    # partes num ZIP (ou saida=pasta; o padrão é ao lado do original)
mexerica acao Renomear *.pdf --p "modelo=Doc. {n} - {nome}"
mexerica vigiar D:\Fotos --para webp --subpastas          # converte o que chegar até apertar Ctrl+C
mexerica vigiar D:\Envio --acao comprimir --mb 4          # comprime o que passar de 4 MB
mexerica doctor                                            # confere ffmpeg, Ghostscript, menu do botão direito e outras dependências
```

O código de saída é 0 quando tudo deu certo, 1 quando algum arquivo falhou e 2 quando há erro nos parâmetros.

## Compilar

Precisa do [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
powershell -ExecutionPolicy Bypass -File scripts\baixar-ferramentas.ps1   # ffmpeg, Ghostscript, ExifTool, qpdf, 7-Zip, lzip e rhwp em tools\
powershell -ExecutionPolicy Bypass -File scripts\compilar-menu.ps1        # extensão do botão direito (C++; baixa o llvm-mingw sozinho)
dotnet build src -c Release                                             # para testar
powershell -ExecutionPolicy Bypass -File scripts\publicar.ps1           # versão pronta em dist\ e o zip da Release
powershell -ExecutionPolicy Bypass -File testes\rodar.ps1               # bateria de testes sem tela
powershell -ExecutionPolicy Bypass -File testes\amostras-externas.ps1   # formatos raros com arquivos reais baixados de acervos públicos
```

Textos novos da interface precisam de tradução: `python scripts\extrair-textos.py --check` mostra o que falta e `python scripts\gerar-traducoes.py` cria um rascunho em `src\Idiomas`, que deve ser revisado.

O próprio programa também tem um modo de teste sem tela:

```powershell
Mexerica.exe --executar <Convert|Tools> <opção|*> relatorio.txt [--p chave=valor ...] arquivos...
```

## Licença

Código sob a licença MIT. As bibliotecas e programas externos usados estão listados, com as suas licenças, em [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
