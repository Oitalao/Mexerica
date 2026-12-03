[Português (Brasil)](README.md) · [English](README.en.md) · [Español](README.es.md) · [Français](README.fr.md) · [Deutsch](README.de.md) · [Italiano](README.it.md) · **日本語** · [한국어](README.ko.md) · [简体中文](README.zh-CN.md) · [Русский](README.ru.md) · [Polski](README.pl.md) · [हिन्दी](README.hi.md) · [العربية](README.ar.md)

<p align="center"><img src="assets/icone/mexerica-1024.png" width="128" alt="Mexerica"></p>

<h1 align="center">Mexerica</h1>

<p align="center">プログラムを開かずにファイルを変換・編集。ファイルをドラッグして <b>スペース</b> を押し、項目の上で離すだけです。</p>

<p align="center"><a href="https://oitalao.github.io/Mexerica/en/">oitalao.github.io/Mexerica</a></p>

<p align="center">
  <img src="assets/telas/roda-converter.png" width="260" alt="変換ホイール">
  <img src="assets/telas/roda-ferramentas.png" width="260" alt="ツールホイール">
  <img src="assets/telas/roda-acoes.png" width="260" alt="アクションホイール">
</p>

Mexerica は、Mac 用の [Tangerine](https://tangerineformac.com) のアイデアを Windows で実現したものです。タスクバーの通知領域に常駐します。ファイルを 1 つ以上ドラッグし、マウスを離さずにスペースを押すと、カーソルのまわりにホイールが現れ、そのファイルでできることが表示されます。結果は元のファイルの隣に保存され、元のファイルは一切変更されません。変換はあなたのパソコンの中で行われ、ファイルがインターネットに送られることはありません。Mexerica がインターネットを使うのは、新しいバージョンの確認と、Web サイトからドラッグしたもののダウンロードだけです。

**バージョン 1.1 の新機能:** 対応形式が大幅に増えました (RAW、PSD、Kindle、Outlook、字幕、フォント、3D、地図、CAD、ISO、DMG など)。さらに、LibreOffice なしでの Word、Excel、PowerPoint、自動で変換するフォルダー、最近の変換、プリセット付きでカスタマイズできるホイール、ブラウザーからの直接ドラッグ、13 言語、コマンドライン、更新のお知らせ。[各機能の使い方](#機能と場所) をご覧ください。

**言語:** Mexerica はポルトガル語で起動します。日本語にするには、**Configurações** (設定) を開き、**Idioma** (言語) を選んでください。

## 使い方

| 操作 | 方法 |
|---|---|
| ホイールを開く | ファイルをドラッグし、離さずに **スペース** を押す |
| ホイールを切り替える | もう一度 **スペース**、または **Shift** (変換)、**Ctrl** (ツール)、**Alt** (アクション) |
| 選ぶ | 項目の上でファイルを離す、または **矢印キー** と **Enter** |
| キャンセル | **Esc** |
| キーボードで | エクスプローラーまたはデスクトップでファイルを選び、**Ctrl + Shift + スペース** を押す |
| タッチ画面 | 指を少しの間動かさずに置いてからドラッグ |
| 右クリック | ファイルを選んで右クリックし、**Mexerica** サブメニューを使う (Windows 11 では「さらにオプションを表示」の中) |

複数のファイルを同時に処理します。動画の形式 (MKV、MOV、MP4) だけを変える場合は、可能なら再エンコードせずに数秒で、画質を落とさずに行います。再エンコードが必要なときは、グラフィックボード (NVIDIA、Intel、AMD) があればそれを使います。

キー、画質、保存先フォルダーは設定で変更できます (通知領域のアイコンをダブルクリック、または Mexerica をもう一度開く)。

## できること

**変換**
- 画像: JPG、PNG、WebP、HEIC、AVIF、JPEG XL、JPEG 2000、TIFF、BMP、GIF、APNG、ICO、ICNS、PSD、TGA、DDS、QOI、PCX、SVG (画像をベクター化)、PDF
- 入力のみの画像: カメラの RAW (CR2、CR3、NEF、ARW、DNG など)、PSB、DICOM、EXR、HDR、XCF、JPEG XR、CUR、PPM、EPS、PS、AI、EMF、WMF、SVGZ
- 音声: MP3、M4A (AAC と ALAC)、WAV、FLAC、OGG、Opus、AIFF、WMA、WavPack、TTA、AC3、E-AC3、W64 (APE、DSF、DFF、DTS、AMR、MKA、CAF、AU、MPC も読み込み可)
- 動画: MP4 (H.264、HEVC、AV1)、MOV、MKV、WebM、AVI、WMV、アニメーション GIF と WebP、APNG、MP4 720p、MP3 (VOB、OGV、MXF、ASF、RM/RMVB、DivX、F4V も読み込み可)
- iPhone の Live Photo と Android の Motion Photo: 写真から動画を取り出す
- PDF から DOCX、PPTX、XLSX、EPUB、TXT、Markdown、JPG、PNG へ (全ページ)
- Office の文書、表計算、プレゼンテーション (LibreOffice の有無を問わず)、HWP と HWPX、HTML、Markdown、RTF、ODT
- 電子書籍: EPUB、KEPUB (Kobo)、MOBI、AZW、AZW3、FB2、HTMLZ、TXTZ。コミック CBZ、CBR、CB7、CBT を PDF と EPUB へ
- メール EML と MSG (Outlook) を HTML、TXT、PDF へ。添付ファイルは ZIP にまとめる
- 字幕: SRT、ASS/SSA、VTT、SMI、LRC、TTML、SUB、SCC。古いファイルのアクセント付き文字も保持
- データ: JSON、JSONL、YAML、TOML、XML、CSV、TSV の相互変換。vCard の連絡先を表計算へ、またその逆
- フォント: TTF、OTF、WOFF、WOFF2、EOT
- 3D モデル: GLB、glTF、STL、OBJ、3MF、PLY (FBX は入力のみ)、画像でのプレビュー
- 地図: GeoJSON、KML、KMZ、GPX、Shapefile、座標入りの CSV
- CAD: DWG と DXF の相互変換、および PDF、SVG、画像へ。SVG から DXF と DWG へ
- 圧縮ファイル: ZIP、7Z、TAR、TAR.GZ、TAR.XZ、TAR.BZ2 (RAR、ISO、CAB、DMG、WIM、ARJ、LZH、CPIO、RPM、DEB、ZST、LZ、LZMA、Z も読み込み可)

ホイールには、そのファイルで意味のある項目だけが出ます。音のない動画には MP3 が、静止画には APNG が、連絡先ではない表には vCard が出ません。

**ツール**
- 画像、動画、音声、PDF の圧縮 (レベル、パーセント、または正確なサイズを指定)
- 写真エディター: 切り抜き、色の調整、矢印、四角形、ペン、テキスト、黒塗り (黒、ぼかし、モザイク)
- 画像の背景と余白、複数写真のコラージュ、画像から PDF、グレースケール、QR コードの読み取り
- AIで写真の背景を削除（ローカルのモデル isnet-general-use を使用。何も外部に送信されません）
- メタデータ: すべて表示、タイトルや作成者などの編集、位置情報またはすべての削除
- タイムライン付き動画エディター: 複数の動画や写真、分割、部分削除、ドラッグで並べ替え、端をドラッグしてトリミング、各部分の速度と音量、元に戻す、9:16・1:1・16:9 または元の形式で書き出し
- 動画: 画面の切り抜き、速度、分割、1 コマまたは全コマの保存、音声と字幕の取り出し、回転、解像度の変更、音声の削除、結合
- 音声: 区間の切り出し、音量の正規化、区間にピー音をかぶせる、モノラルとステレオ、速度、分割、結合
- PDF: ページの整理 (並べ替え、回転、削除)、分割 (分割したファイルは元のファイルの隣、フォルダー、または ZIP に保存)、結合、本当の黒塗り (隠した文字が消える。ページの残りの部分は引き続き検索可能)
- PDF ではさらに: 種類の違うファイル (Word、表計算、画像、PDF) を、選んだ順番と名前で 1 つの PDF に結合; スキャンした PDF を検索できるようにする OCR (横向きや逆さまのページにも対応); ページ番号と「Doc. 01」スタンプ; 送信サイズの上限に収める (圧縮し、必要なら分割); PDF/A; パスワード
- 複数のファイルをパターンで一括リネーム (「Doc. {n} - {名前}」)、プレビューと元に戻す付き
- 字幕: 時間を遅らせる・早める。フォント: 見本シート。圧縮ファイル: 展開と整合性の確認

**アクション**: 共有 (Windows の近距離共有)、画面上に浮かべておく、フォルダーへのコピーや移動、パスのコピー、そのフォルダーでターミナルを開く。

## 機能と場所

設定は、時計の近くにある Mexerica のアイコンをダブルクリックするか、スタートメニューから Mexerica をもう一度開くと表示されます。それ以外はアイコンのメニュー (右クリック) にあります。

| 機能 | 用途 | 場所 |
|---|---|---|
| **監視フォルダー** | フォルダーに入ったものを自動で変換します。例: ダウンロードに届いた HEIC の写真をすべて JPG にする。指定サイズを超えたものの圧縮(例: 4 MB を超える PDF)や、変換と圧縮の両方もできます。フォルダーにすでにあるファイルも対象です | 設定 → 監視フォルダー → **フォルダを追加…** |
| **最近の変換** | 行った処理の一覧。検索、サムネイル、開く・別のプログラムで開く・フォルダーで表示する・元に戻すボタン付き（新しいファイルはごみ箱に移されます） | アイコンを右クリック → **最近の変換…** |
| **ホイールのカスタマイズ** | 項目を好きな場所にドラッグし、使わない項目を隠す | 設定 → ホイール |
| **プリセット** | ホイールに自分用の項目を追加。例: 「Web」= JPG、画質 80、最大 1600 px、位置情報なし。または「軽い MP3」 | 設定 → プリセット → **新しいプリセット…** |
| **ツールの項目** | 設定済みのツールを、ウィンドウを開かずに実行。例: 「PDF を 4 MB まで圧縮」 | ツールのウィンドウで **項目として保存…** |
| **繰り返し** | 最後に実行した変換やツールを、同じ設定で今のファイルにもう一度実行 | アクションのホイール → **繰り返し** |
| **コピーした内容** | コピーした画像やスクリーンショットを変換 | 何も選択せずに **Ctrl + Shift + スペース**。またはアイコンを右クリック → **コピーした内容を変換…** |
| **種類ごとのフォルダーと元のファイルの置き換え** | 新しいファイルを種類（画像、動画、音声、PDF、文書）ごとに専用フォルダーに保存。または元のファイルを新しいファイルで置き換え、元のファイルはごみ箱に移す | 設定 → 新しいファイル |
| **設定の持ち運び** | すべての設定をエクスポートし、別のパソコンにインポート。Mexerica は毎日自動でコピーも保存します | 設定 → 一般 → 自分の設定 |
| **Word、Excel、PowerPoint** | Microsoft Office がインストールされていれば、そのファイルは Office 自体で変換。なければ LibreOffice で変換 | 自動 |
| **テーマと透明度** | ホイールを明るい色、暗い色、または Windows と同じにし、透明度を調整 | 設定 → ホイール → 外観 |
| **複数の面があるホイール** | 項目が多いと、ホイールに複数の面ができます | ホイールを開いた状態で **Tab** またはマウスホイール |
| **ブラウザーから直接** | Web サイトの画像やファイルを、先にダウンロードせずに変換 | サイトの画像やリンクをドラッグし、**スペース** を押して項目の上で離す。ファイルはダウンロードに保存されます |
| **言語** | ポルトガル語、英語、スペイン語、フランス語、ドイツ語、イタリア語、日本語、韓国語、中国語、ロシア語、ポーランド語、ヒンディー語、アラビア語。Mexerica はポルトガル語で起動します | **Configurações** (設定) → **Geral** (一般) |
| **アップデート** | 新しいバージョンが出ると時計の近くにお知らせが出て、クリック 1 回で更新。ダウンロードしたファイルはインストール前に確認 (SHA-256) されます | 設定 → 一般 → アップデート (今すぐ確認、またはお知らせをオフ) |
| **プログラムの整合性を確認** | ツール (FFmpeg、Ghostscript、qpdf、ExifTool、LibreOffice)、右クリックメニュー、データフォルダーが正常か確認します | アイコンを右クリック → **プログラムの整合性を確認…** |
| **コマンドライン** | ホイールでできるすべての操作を、コマンドプロンプトやスクリプトから実行 | [コマンドライン](#コマンドライン) を参照 |
| **コマンドライン AI** | Claude Code または Codex がインストールされている場合、Mexerica は各バージョンに対応した `mexerica` コマンドのガイドを用意し、ほかのプログラムをインストールせず Mexerica を使えるようにします | 自動。Mexerica をアンインストールするとガイドも削除されます |

ショートカット (.lnk) は実際のファイルまでたどり、空のファイルは処理の前にお知らせします。

## インストール

1. **Releases** ページ (このページの右側) から `Mexerica-<versão>-instalador.exe` をダウンロードします。
2. ダウンロードしたファイルを開き、最後まで **Avançar** (次へ) をクリックします。インストーラーはポルトガル語です。管理者のパスワードは必要ありません。
3. Windows に「Windows によって PC が保護されました」と表示されたら、**詳細情報** をクリックしてから **実行** をクリックします。この警告は、インストーラーに有料のデジタル署名がないために出るもので、問題があるわけではありません。

完了すると、使い方を説明するウィンドウが開きます。Mexerica はパソコンの起動時に自動で開きます (通知領域のメニューでオフにできます)。削除するには: **設定 → アプリ → インストールされているアプリ → Mexerica → アンインストール**。右クリックメニューと設定も一緒に削除されます。

動作環境: Windows 10 (バージョン 2004 以降) または Windows 11、64 ビット。ほかに何もインストールする必要はありません。[LibreOffice](https://pt-br.libreoffice.org) は任意です。あると、文書、表計算、プレゼンテーションがより元に近い形で変換されます。ない場合はインストーラーが勧めますが、断っても Mexerica が自力で変換します。

## コマンドライン

インストーラーが `mexerica` をコマンドプロンプトと PowerShell に追加します。ホイールでできるすべての操作を、どのフォルダーからでも実行できます。

```powershell
mexerica converter *.heic --para jpg                      # すべて JPG に変換し、元のファイルの隣に保存
mexerica converter video.mov --para mp4 -o D:\Saida      # 保存先フォルダーを指定
mexerica opcoes planilha.xlsx                             # そのファイルでできることを一覧表示
mexerica ferramenta Comprimir foto.jpg --p modo=pct --p pct=50
mexerica ajuda Dividir contrato.pdf                       # ツールの設定と既定値を表示
mexerica ferramenta Dividir contrato.pdf --p saida=zip    # 分割ファイルを ZIP に保存 (または saida=pasta。既定では元ファイルの隣)
mexerica acao Renomear *.pdf --p "modelo=Doc. {n} - {nome}"
mexerica vigiar D:\Fotos --para webp --subpastas          # Ctrl+C を押すまで、届いたものを変換
mexerica vigiar D:\Envio --acao comprimir --mb 4          # 4 MB を超えるファイルを圧縮
mexerica doctor                                            # ffmpeg、Ghostscript、右クリックメニューなどの依存関係を確認
```

終了コードは、すべて成功なら 0、失敗したファイルがあれば 1、パラメーターに誤りがあれば 2 です。

## ビルド

[.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) が必要です。

```powershell
powershell -ExecutionPolicy Bypass -File scripts\baixar-ferramentas.ps1   # ffmpeg、Ghostscript、ExifTool、qpdf、7-Zip、lzip、rhwp を tools\ に
powershell -ExecutionPolicy Bypass -File scripts\compilar-menu.ps1        # 右クリック拡張 (C++。llvm-mingw は自動でダウンロード)
dotnet build src -c Release                                             # テスト用
powershell -ExecutionPolicy Bypass -File scripts\publicar.ps1           # 完成版を dist\ に、Release 用の zip も作成
powershell -ExecutionPolicy Bypass -File testes\rodar.ps1               # 画面なしのテスト一式
powershell -ExecutionPolicy Bypass -File testes\amostras-externas.ps1   # 公開アーカイブからダウンロードした実ファイルで珍しい形式をテスト
```

画面に新しい文言を追加したら翻訳が必要です。`python scripts\extrair-textos.py --check` で足りないものがわかり、`python scripts\gerar-traducoes.py` で `src\Idiomas` に下書きができます。下書きは見直してください。

プログラム自体にも画面なしのテストモードがあります。

```powershell
Mexerica.exe --executar <Convert|Tools> <opção|*> relatorio.txt [--p chave=valor ...] arquivos...
```

## ライセンス

コードは MIT ライセンスです。使用している外部のライブラリとプログラムは、それぞれのライセンスとともに [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) に記載しています。
