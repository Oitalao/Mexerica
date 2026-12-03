[Português (Brasil)](README.md) · **English** · [Español](README.es.md) · [Français](README.fr.md) · [Deutsch](README.de.md) · [Italiano](README.it.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [简体中文](README.zh-CN.md) · [Русский](README.ru.md) · [Polski](README.pl.md) · [हिन्दी](README.hi.md) · [العربية](README.ar.md)

<p align="center"><img src="assets/icone/mexerica-1024.png" width="128" alt="Mexerica"></p>

<h1 align="center">Mexerica</h1>

<p align="center">Convert and edit files without opening any program: drag the file, press <b>Space</b> and drop it on the option.</p>

<p align="center"><a href="https://oitalao.github.io/Mexerica/en/">oitalao.github.io/Mexerica</a></p>

<p align="center">
  <img src="assets/telas/roda-converter.png" width="260" alt="Convert wheel">
  <img src="assets/telas/roda-ferramentas.png" width="260" alt="Tools wheel">
  <img src="assets/telas/roda-acoes.png" width="260" alt="Actions wheel">
</p>

Mexerica is a Windows version of the idea behind [Tangerine](https://tangerineformac.com), for the Mac. It sits in the system tray. When you drag one or more files and press Space without letting go of the mouse, a wheel appears around the cursor showing what you can do with them. The result is saved next to the original, which is never changed. Conversions happen on your computer and none of your files are sent to the internet. Mexerica only uses the internet to check for new versions and to download what you drag from a website.

**New in version 1.1:** many more formats (RAW, PSD, Kindle, Outlook, subtitles, fonts, 3D, maps, CAD, ISO, DMG and others), Word, Excel and PowerPoint without LibreOffice, folders that convert on their own, recent conversions, a customizable wheel with presets, dragging straight from the browser, 13 languages, a command line and update notices. See [how to use each feature](#features-and-where-to-find-them).

**Language:** Mexerica opens in Portuguese. To switch to English, open **Configurações** (Settings) and choose **Idioma** (Language).

## How to use

| Action | What to do |
|---|---|
| Open the wheel | Drag files and, without letting go, press **Space** |
| Switch wheels | **Space** again, or **Shift** (Convert), **Ctrl** (Tools), **Alt** (Actions) |
| Choose | Drop the file on the option, or use the **arrow keys** and **Enter** |
| Cancel | **Esc** |
| With the keyboard | Select files in File Explorer or on the desktop and press **Ctrl + Shift + Space** |
| Touch screen | Hold your finger still for a moment and drag |
| Right click | Select the files, right click and use the **Mexerica** submenu (on Windows 11, under "Show more options") |

Several files are processed at the same time. Changing only the video container (MKV, MOV, MP4) is done without re-encoding when possible, in seconds and with no quality loss. When re-encoding is needed, Mexerica uses the graphics card (NVIDIA, Intel or AMD), if there is one.

Keys, quality and output folder can be changed in Settings (double click the tray icon, or open Mexerica again).

## What it does

**Convert**
- Images: JPG, PNG, WebP, HEIC, AVIF, JPEG XL, JPEG 2000, TIFF, BMP, GIF, APNG, ICO, ICNS, PSD, TGA, DDS, QOI, PCX, SVG (by vectorizing the image) and PDF
- Images as input only: camera RAW (CR2, CR3, NEF, ARW, DNG and others), PSB, DICOM, EXR, HDR, XCF, JPEG XR, CUR, PPM, EPS, PS, AI, EMF, WMF and SVGZ
- Audio: MP3, M4A (AAC and ALAC), WAV, FLAC, OGG, Opus, AIFF, WMA, WavPack, TTA, AC3, E-AC3 and W64 (also reads APE, DSF, DFF, DTS, AMR, MKA, CAF, AU and MPC)
- Video: MP4 (H.264, HEVC or AV1), MOV, MKV, WebM, AVI, WMV, animated GIF and WebP, APNG, MP4 720p and MP3 (also reads VOB, OGV, MXF, ASF, RM/RMVB, DivX and F4V)
- iPhone Live Photo and Android Motion Photo: pulls the video out of the photo
- PDF to DOCX, PPTX, XLSX, EPUB, TXT, Markdown, JPG and PNG (all pages)
- Office documents, spreadsheets and presentations, with or without LibreOffice; HWP and HWPX; HTML, Markdown, RTF and ODT
- E-books: EPUB, KEPUB (Kobo), MOBI, AZW, AZW3, FB2, HTMLZ and TXTZ; CBZ, CBR, CB7 and CBT comics to PDF and EPUB
- EML and MSG (Outlook) emails to HTML, TXT or PDF, with the attachments in a ZIP
- Subtitles: SRT, ASS/SSA, VTT, SMI, LRC, TTML, SUB and SCC, keeping the accented letters of old files
- Data: JSON, JSONL, YAML, TOML, XML, CSV and TSV between each other; vCard contacts to a spreadsheet and back
- Fonts: TTF, OTF, WOFF, WOFF2 and EOT
- 3D models: GLB, glTF, STL, OBJ, 3MF and PLY (FBX as input) and an image preview
- Maps: GeoJSON, KML, KMZ, GPX, Shapefile and CSV with coordinates
- CAD: DWG and DXF between each other and to PDF, SVG and image; SVG to DXF and DWG
- Archives: ZIP, 7Z, TAR, TAR.GZ, TAR.XZ and TAR.BZ2 (also reads RAR, ISO, CAB, DMG, WIM, ARJ, LZH, CPIO, RPM, DEB, ZST, LZ, LZMA and Z)

The wheel only offers what makes sense for that file: a video without sound does not offer MP3, a still photo does not offer APNG, a spreadsheet that is not a contact list does not offer vCard.

**Tools**
- Compress images, videos, audio and PDFs by level, by percentage or to an exact size
- Photo editor: crop, adjust color, arrows, rectangles, pen, text and redaction (black, blur or pixel)
- Background and margin for images, collage of several photos, images to PDF, grayscale, QR Code reading
- AI background removal (local model, isnet-general-use; nothing leaves your computer)
- Metadata: see everything, edit title, author and other fields, remove the location or everything
- Video editor with a timeline: multiple videos and photos, split, delete sections, reorder by dragging, trim with the edges, speed and volume for each section, undo, and export in 9:16, 1:1, 16:9 or the original format
- Video: crop the picture, speed, split, take one frame or all of them, extract the audio and subtitles, rotate, change the resolution, remove the sound, join
- Audio: cut a section, normalize the volume, beep over sections, mono and stereo, speed, split, join
- PDF: organize pages (reorder, rotate, delete), split (the parts go next to the original, in a folder or in a ZIP), join and redact for real (the hidden text is removed and the rest of the page remains searchable)
- PDF also: join files of different types (Word, spreadsheet, image and PDF) into one PDF, in the order and with the name you choose; OCR that makes a scanned PDF searchable, even with pages sideways or upside down; page numbers and a "Doc. 01" stamp; fit an upload limit (compresses and, if needed, splits into parts); PDF/A; password
- Rename many files at once from a pattern ("Doc. {n} - {name}"), with a preview and undo
- Subtitles: shift the timing earlier or later; fonts: sample sheet; archives: extract and test integrity

**Actions**: share (Windows Nearby Sharing), keep floating on the screen, copy or move to a folder, copy the path and open the terminal in the folder.

## Features and where to find them

Settings opens with a double click on the Mexerica icon near the clock, or by opening Mexerica again from the Start menu. The icon menu (right click) has everything else.

| Feature | What it is for | Where to find it |
|---|---|---|
| **Watched Folders** | Everything that lands in a folder is converted on its own. Example: every HEIC photo that arrives in Downloads becomes a JPG. It can also compress anything above a size (e.g. PDFs over 4 MB) or convert and compress; files already in the folder are included | Settings → Watched Folders → **Add folder…** |
| **Recent conversions** | A list of what was done, with search, thumbnails and buttons to open, open with another program, show in the folder or undo (the new file goes to the Recycle Bin) | Right click the icon → **Recent conversions…** |
| **Customize the wheel** | Drag the slices wherever you want and hide what you do not use | Settings → Wheel |
| **Presets** | Your own slice on the wheel. Example: "Website" = JPG, quality 80, up to 1600 px, no location; or "Light MP3" | Settings → Presets → **New preset…** |
| **Tool slice** | A tool with its settings already chosen, without opening a window. Example: "Compress PDF to 4 MB" | In the tool window: **Save as slice…** |
| **Repeat** | Run the last conversion or tool again on the current files, with the same settings | Actions wheel → **Repeat** |
| **Clipboard contents** | Convert a copied image or a screenshot | With nothing selected, **Ctrl + Shift + Space**; or right click the icon → **Convert clipboard contents…** |
| **Folder by type and replace the original** | Send each type of new file (image, video, audio, PDF, document) to its own folder; or put the new file in place of the original, which goes to the Recycle Bin | Settings → New files |
| **Take your settings with you** | Export and import everything to another computer; Mexerica also automatically keeps one copy a day | Settings → General → Your settings |
| **Word, Excel and PowerPoint** | With Microsoft Office installed, its files are converted by Office itself; without it, by LibreOffice | Automatic |
| **Theme and transparency** | Light, dark or same as Windows wheel, more or less transparent | Settings → Wheel → Appearance |
| **Wheel with sides** | When there are many options, the wheel gets more than one side | **Tab** or the mouse wheel while the wheel is open |
| **Straight from the browser** | Convert an image or a file from a website without downloading it first | Drag the image or the link from the website, press **Space** and drop it on the option. The file ends up in Downloads |
| **Language** | Portuguese, English, Spanish, French, German, Italian, Japanese, Korean, Chinese, Russian, Polish, Hindi and Arabic. Mexerica opens in Portuguese | **Configurações** (Settings) → **Geral** (General) |
| **Updates** | A notice near the clock when a new version comes out; one click updates. The downloaded file is checked (SHA-256) before installing | Settings → General → Updates (check now or turn off the notice) |
| **Check program integrity** | Checks that the tools (FFmpeg, Ghostscript, qpdf, ExifTool, LibreOffice), the right-click menu and the data folder are working | Right click the icon → **Check program integrity…** |
| **Command line** | Everything the wheel can do, from the Command Prompt or in scripts | See [Command line](#command-line) |
| **Command-line AIs** | If Claude Code or Codex are installed, Mexerica provides them with an up-to-date guide to the `mexerica` command, so they use Mexerica instead of installing other programs | Automatic; uninstalling Mexerica removes the guide |

Shortcuts (.lnk) are followed to the real file, and an empty file is reported before trying.

## Install

1. Download `Mexerica-<versão>-instalador.exe` from the **Releases** page (on the right side of this page).
2. Open the downloaded file and click **Avançar** (Next) until the end. The installer is in Portuguese. No administrator password is needed.
3. If Windows shows "Windows protected your PC", click **More info** and then **Run anyway**. The warning appears because the installer does not have a paid digital signature, not because something is wrong.

When it finishes, a window explains how to use it. Mexerica opens on its own when the computer starts (you can turn this off in the tray menu). To remove it: **Settings → Apps → Installed apps → Mexerica → Uninstall**. This also removes the right click menu and the settings.

Requirements: Windows 10 (version 2004 or newer) or Windows 11, 64 bit. Nothing else needs to be installed. [LibreOffice](https://pt-br.libreoffice.org) is optional: with it, documents, spreadsheets and presentations come out closer to the original. If it is missing, the installer offers it; if you say no, Mexerica converts on its own.

## Command line

The installer adds `mexerica` to the Command Prompt and PowerShell; it does everything the wheel can do and works from any folder:

```powershell
mexerica converter *.heic --para jpg                      # converts everything to JPG, next to the originals
mexerica converter video.mov --para mp4 -o D:\Saida      # chooses the output folder
mexerica opcoes planilha.xlsx                             # lists what can be done with the file
mexerica ferramenta Comprimir foto.jpg --p modo=pct --p pct=50
mexerica ajuda Dividir contrato.pdf                       # shows the tool settings and their default values
mexerica ferramenta Dividir contrato.pdf --p saida=zip    # parts in a ZIP (or saida=pasta; default is next to the original)
mexerica acao Renomear *.pdf --p "modelo=Doc. {n} - {nome}"
mexerica vigiar D:\Fotos --para webp --subpastas          # converts whatever arrives until you press Ctrl+C
mexerica vigiar D:\Envio --acao comprimir --mb 4          # compresses files larger than 4 MB
mexerica doctor                                            # checks ffmpeg, Ghostscript, the right-click menu and other dependencies
```

The exit code is 0 when everything went well, 1 when some file failed and 2 when there is an error in the parameters.

## Build

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
powershell -ExecutionPolicy Bypass -File scripts\baixar-ferramentas.ps1   # ffmpeg, Ghostscript, ExifTool, qpdf, 7-Zip, lzip and rhwp in tools\
powershell -ExecutionPolicy Bypass -File scripts\compilar-menu.ps1        # right click extension (C++; downloads llvm-mingw on its own)
dotnet build src -c Release                                             # for testing
powershell -ExecutionPolicy Bypass -File scripts\publicar.ps1           # ready version in dist\ and the Release zip
powershell -ExecutionPolicy Bypass -File testes\rodar.ps1               # test suite without a screen
powershell -ExecutionPolicy Bypass -File testes\amostras-externas.ps1   # rare formats with real files downloaded from public collections
```

New interface texts need translation: `python scripts\extrair-textos.py --check` shows what is missing and `python scripts\gerar-traducoes.py` creates a draft in `src\Idiomas`, which must be reviewed.

The program itself also has a test mode without a screen:

```powershell
Mexerica.exe --executar <Convert|Tools> <opção|*> relatorio.txt [--p chave=valor ...] arquivos...
```

## License

Code under the MIT license. The external libraries and programs used are listed, with their licenses, in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
