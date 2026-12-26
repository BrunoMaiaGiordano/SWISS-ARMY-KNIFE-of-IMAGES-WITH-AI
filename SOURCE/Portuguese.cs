internal static partial class SakiText
{
    #region Interface and tools
    internal const string GalleryScrollTip = "Role a galeria ou use a roda do mouse";
    internal const string SessionMenu = "Sessão";
    internal const string SaveSession = "Salvar sessão";
    internal const string ResumeSession = "Abrir última sessão";
    internal const string AddToSession = "Adicionar à sessão";
    internal const string RemoveFromSession = "Remover da sessão";
    internal const string NoNewPhotos = "Nenhuma foto nova compatível foi selecionada.";
    internal const string ConfirmSessionRemoval = "Remover {0} foto(s) desta sessão? Os arquivos originais e os XMP permanecerão intactos. Os ajustes não salvos das fotos removidas serão descartados.";
    internal const string SessionSaved = "Sessão salva";
    internal const string ReplaceSession = "Abrir a última sessão salva? Alterações não salvas neste lote serão perdidas.";
    internal const string OpenSession = "Abrir sessão...";
    internal const string SessionFileType = "Sessão SAKI Absolute CINEMA";
    internal const string SessionSaveFilter = "Sessão SAKI (*.saki)|*.saki";
    internal const string SessionFileFilter = "Sessões SAKI (*.saki; *.saki-session.xml)|*.saki;*.saki-session.xml";
    internal const string ReplaceWithNamedSession = "Abrir esta sessão? Alterações não salvas no lote atual serão perdidas.";
    internal const string ConfirmSessionOverwrite = "Substituir o arquivo de sessão existente?";
    internal const string OpenOneSession = "Selecione um arquivo de sessão por vez.";
    internal const string AskLast = "Abrir a última sessão salva? Escolha Não para selecionar fotos ou outra sessão salva.";
    internal const string MissingPhotos = "Fotos ausentes: {0}. Continuar com as demais fotos?";
    internal const string DeselectAll = "Desmarcar todas";
    internal const string InvertSelection = "Inverter seleção";
    internal const string RatingMenu = "Classificar fotos";
    internal const string SelectRating = "Selecionar por classificação";
    internal const string NoStars = "Sem classificação";
    internal const string ClearRating = "Remover classificação";
    internal const string ManyFolders = "Abrir {0} pastas no Explorer?";
    internal const string OpenInExplorer = "Abrir no Explorer";
    internal const string RatingBusy = "Classificações em uso. Tente novamente.";
    internal const string StartingBatch = "{0} fotos   •   Carregando prévias   {1} / {2}";


    // SAKI
    internal const string WindowIcon = "Ícone da janela do SAKI: ";
    internal const string Culture = "pt-BR";

    // Installer
    internal const string AskShortcut = "Criar um atalho para o Absolute CINEMA! na área de trabalho?";
    internal const string ShortcutExists = "O atalho existente foi preservado.";
    internal const string ShortcutFailed = "Não foi possível criar o atalho na área de trabalho.";
    internal const string SakiLocalInstaller = "SAKI | Instalador local";
    internal const string InstallerIcon = "Ícone do instalador: ";
    internal const string InstallerArtwork = "Arte do instalador: ";
    internal const string InstallerTagline = "Edite fotos em lote, inclusive RAW. Faça conosco o que já faz com os outros.";
    internal const string InstallSakiForTheCurrentWindows = "Instalar o SAKI para o usuário atual do Windows?";
    internal const string InstallScope = "Instalação local  |  Dispensa privilégios de administrador\nAdiciona ferramentas ao menu de contexto do Windows Explorer.";
    internal const string CreatedByBrunoMaiaGiordano = "Criado por Bruno Maia Giordano";
    internal const string Install = "Instalar";
    internal const string Cancel = "Cancelar";
    internal const string SakiInstallation = "SAKI | Instalação";
    internal const string InstallationSuccess = "O SAKI foi instalado com sucesso!";
    internal const string InstallationCompletedWithWarningsReviewThe = "Instalação concluída com avisos. Confira os detalhes abaixo.";
    internal const string InstallationError = "Erro de instalação: ";
    internal const string InstallationFailedAndMayBeIncomplete = "A instalação falhou e pode estar incompleta.";

    // Windows Explorer
    internal const string ExplorerMultipleSelectionSetting = "Configuração de seleção múltipla do Explorador: ";
    internal const string LegacyMenu = "Menu antigo: ";
    internal const string ViewSlideshow = "👁 Visualizar / Slideshow";
    internal const string ConvertMenu = "🔀 Converter imagens";
    internal const string BatchRename = "🆔 Renomear em lote";
    internal const string CreateCollage = "▦ Criar colagem";
    internal const string ResizeForWeb = "📐 Redimensionar para a web";
    internal const string Rotate = "🌀 Girar";
    internal const string CreateAsciiArt = "₪ Criar ASCII Art";
    internal const string About = "ℹ Sobre";
    internal const string PdfView = "Visualizar PDF";
    internal const string LegacyRawMetadataMenu = "Menu antigo de Metadata para RAW: ";
    internal const string Icon = " | Ícone: ";

    // Files
    internal const string MissingWebP = "A biblioteca 'libwebp.dll' não foi encontrada. Coloque-a na pasta do executável para usar WebP.";
    internal const string DependencyError = "Erro de dependência";
    internal const string TheLibwebpDllFoundHasAn = "A arquitetura de 'libwebp.dll' é incompatível. Use a versão x64 da DLL.";
    internal const string ArchitectureError = "Arquitetura incompatível";

    // Commands
    internal const string PdfiumDllWasNotFoundPut = "pdfium.dll não encontrada. Coloque a versão x64 na pasta do SAKI.";
    internal const string IncompatiblePdfiumDllTheApplicationAnd = "pdfium.dll incompatível. O aplicativo e a DLL devem ser x64.";
    internal const string CouldNotOpenPdf = "Não foi possível abrir o PDF: ";
    internal const string UsageSakiExeRawcheckPhotoDng = "Uso: SAKI.exe -rawcheck \"foto.dng\"";
    internal const string SakiRawCheck = "SAKI | Verificação de RAW";
    internal const string LibrawRgb16DecodedSuccessfully = "A LibRaw decodificou o RGB16 com sucesso.\r\n";
    internal const string RawSampleValues = "\r\nBuffer de trabalho Float32 (RGB).\r\nValores distintos na amostra RGB16: ";
    internal const string NoFilesWritten = "\r\nNenhum arquivo foi gravado.";
    internal const string RawOriginalsAreProtectedUseAbsolute = "Os originais RAW estão protegidos. Use primeiro o Absolute CINEMA!, Visualizar ou Converter.";
    internal const string CreatedAndDevelopedByBrunoMaia = "Criado e desenvolvido por Bruno Maia de Andrade\n\n";
    internal const string LicenceFreeSoftwareUnderGpl3 = "Licença | Software livre sob a GPL 3\n";
    internal const string AboutTheSakiSwissArmyKnife = "Sobre o SAKI | Swiss Army Knife of Images";

    // Batch
    internal const string BatchOperationFailed = "Falha na operação em lote: ";
    internal const string BatchQueueError = "Erro na fila de processamento: ";
    internal const string PreparingBatch = "Preparando lote...";
    internal const string BatchProcessingFailed = "Falha no processamento em lote: ";

    // Conversion
    internal const string ConvertTitle = "Converter ";
    internal const string FilesTitle = " arquivos";
    internal const string ChooseTheOutputFormat = "Escolha o formato de saída:";
    internal const string RawPrecisionNote = "Originais RAW preservados. RGB16 mantém a alta precisão. Os demais formatos usam 8 bits.";
    internal const string ConvertBackupNote = "Após a verificação, os originais vão para BACKUP. Os RAW ficam no lugar. Nada será sobrescrito.";
    internal const string Convert = "Converter";
    internal const string SakiConvertRawRgb16 = "SAKI | Converter RAW em RGB16";
    internal const string Developing = "Revelando: ";
    internal const string Processed = "Processados: ";
    internal const string Converted = "Convertidos: ";
    internal const string RawOriginalsKeptUnchanged = "\r\nOriginais RAW preservados.";
    internal const string SakiConvert = "SAKI | Converter";
    internal const string Processing = "Processando: ";
    internal const string SourceFileNotFound = "Arquivo de origem não encontrado.";
    internal const string AnimatedOrMultiFrameSourceKept = "Arquivo animado ou com vários quadros. Original preservado para evitar perda de quadros.";
    internal const string ConvertedTo = "\r\nConvertido para: ";
    internal const string BackupMoveFailedSourceWasNot = "\r\nFalha ao mover para BACKUP. O original foi preservado: ";
    internal const string TemporaryFileCleanupFailed = "\r\nFalha ao remover o arquivo temporário: ";
    internal const string OriginalsMovedToBackup = "\r\nOriginais movidos para BACKUP: ";
    internal const string SkippedAlreadyTargetExtension = "\r\nIgnorados (já têm a extensão de destino): ";
    internal const string Failed = "\r\nFalhas: ";
    internal const string IncompleteWebpFile = "Arquivo WebP incompleto.";
    internal const string InvalidWebpHeader = "Cabeçalho WebP inválido.";
    internal const string AnimatedWebpIsNotSupportedOriginal = "WebP animado sem suporte. Original preservado.";
    internal const string WebpDecodingFailedCorruptOrUnsupported = "Falha ao decodificar WebP. Imagem corrompida ou incompatível.";
    internal const string LibwebpDllDoesNotExportThe = "A libwebp.dll não fornece a função de decodificação WebP necessária.";
    internal const string InvalidWebpBitmapStride = "Stride inválido no bitmap WebP.";
    internal const string WebpEncodingFailed = "Falha ao codificar WebP.";
    internal const string UnexpectedOutputFormatOrEmptyFile = "Formato de saída inesperado ou arquivo vazio.";
    internal const string OutputFormatOrDimensionsDoNot = "O formato ou as dimensões da saída não correspondem ao esperado.";
    internal const string OutputDecodingFailed = "Falha ao decodificar o arquivo de saída.";
    internal const string Close = "Fechar";

    // Output
    internal const string WicCodecUnavailable = "O Windows não conseguiu decodificar esta imagem. Para HEIC/HEIF ou AVIF, instale as extensões de imagem HEIF, HEVC ou AV1 adequadas pela Microsoft Store. O original não foi alterado.";
    internal const string WicImageTooLarge = "Dimensões inválidas ou imagem acima do limite de 100 megapixels.";
    internal const string NoEncoderAvailableForThisExtension = "Nenhum codificador disponível para esta extensão.";
    internal const string AnimatedOrMultiFrameSourceOriginal = "Arquivo animado ou com vários quadros. Original preservado.";

    // Absolute CINEMA!
    internal const string SakiRawExport = "SAKI | Exportar RAW";
    internal const string RawOutputFormatOriginalsAreKept = "Formato de saída RAW (originais preservados):";
    internal const string Tiff16BitsChannelRgb = "TIFF - 16 bits/canal (RGB)";
    internal const string Png16BitsChannelRgb = "PNG - 16 bits/canal (RGB)";
    internal const string Jpeg8BitsChannelQuality95 = "JPEG - 8 bits/canal (qualidade 95)";
    internal const string NonRawPhotosKeepTheirUsual = "Fotos fora do formato RAW mantêm a saída habitual.";
    internal const string Export = "Exportar";
    internal const string NoJpegEncoder = "Codificador JPEG indisponível.";
    internal const string Editing = "Editando: ";
    internal const string Edited = "Editadas: ";
    internal const string GpuAssisted = "\r\nCom auxílio da GPU: ";
    internal const string CpuOnly = " | Somente CPU: ";
    internal const string LastSuccessfulRender = "\r\nÚltima renderização concluída: ";
    internal const string NotProcessed = "\r\nNão processadas: ";
    internal const string OriginalsKeptUnchangedNewFilesUse = "\r\nOriginais preservados. Os novos arquivos recebem o sufixo _edited.\r\nCópia de Metadata: ";
    internal const string RequestedSeeWarnings = "solicitada (consulte os avisos)";
    internal const string Disabled = "desativada";

    // Resize
    internal const string ImageS = " imagem(ns)";
    internal const string AiModel = "Modelo de AI:";
    internal const string RequiresRealEsrganAndItsModels = "Requer o Real-ESRGAN e seus modelos (Vulkan).\nA AI cria novos arquivos PNG e preserva os originais.";
    internal const string Execute = "Executar";
    internal const string Resize = "Redimensionar ";
    internal const string Mode = "Modo:";
    internal const string Percentage = "Porcentagem (%)";
    internal const string FixedWidthPx = "Largura fixa (px)";
    internal const string FixedHeightPx = "Altura fixa (px)";
    internal const string Value = "Valor:";
    internal const string OriginalsAreMovedToBackupAfter = "Após a verificação, os originais serão movidos para BACKUP.";
    internal const string EnterAFinitePositiveSize = "Informe um tamanho positivo e finito.";
    internal const string SakiResize = "SAKI | Redimensionar";
    internal const string Saved = "\r\nSalvo: ";
    internal const string BackupMoveFailed = "\r\nFalha ao mover para BACKUP: ";
    internal const string Resized = "Redimensionadas: ";

    // Pixel Art
    internal const string PreviewUnavailable = "Preview indisponível";
    internal const string ConvertToPixelArt = "Converter em Pixel Art";
    internal const string RotatePixelArt = "Girar Pixel Art";
    internal const string Custom = "Personalizado";
    internal const string LongestSidePx = "Lado maior (px):";
    internal const string OutputScale = "Escala de saída:";
    internal const string Text1xNativeSize = "1x (tamanho original)";
    internal const string ColorPalette = "Paleta de cores:";
    internal const string OriginalColors = "Cores originais";
    internal const string Text4Colors = "4 cores";
    internal const string Text8Colors = "8 cores";
    internal const string Text16Colors = "16 cores";
    internal const string Text32Colors = "32 cores";
    internal const string Text64Colors = "64 cores";
    internal const string Text128Colors = "128 cores";
    internal const string Text256Colors = "256 cores";
    internal const string None = "Nenhum";
    internal const string AngleDegrees = "Ângulo (graus):";
    internal const string Rotation = "Rotação:";
    internal const string Conversion = "Conversão:";
    internal const string OriginalFirstSelectedImage = "Original (primeira imagem selecionada)";
    internal const string PixelArtPreview = "Preview de Pixel Art";
    internal const string NewPngFilesOriginalsAreKept = "Novos arquivos PNG. Originais preservados.";
    internal const string PixelArtPreview2 = "Preview de Pixel Art - ";
    internal const string PositiveAnglesRotateClockwiseTransparentCanvas = "Ângulos positivos giram no sentido horário. Fundo transparente. Originais preservados.";
    internal const string ScenicTry240320Px64 = "Scenic Pixel Art. Experimente 240 a 320 px e 64 a 128 cores. Bayer Dithering opcional. Originais preservados.";
    internal const string LinelessGeometryV3StrictGeometryRecommended = "Lineless Geometry V3. Use 384 px, 128 cores e escala 3x, sem Dithering. Originais preservados.";
    internal const string LinelessReducesDarkStrokesAddsNo = "Lineless Pixel Art reduz traços escuros sem criar contornos. Use 384 a 512 px e 128 a 256 cores. Originais preservados.";
    internal const string HardPixelEdgesBinaryTransparencyTry = "Bordas nítidas e transparência binária. Use 64 a 128 px e 32 a 64 cores, sem Dithering. Originais preservados.";
    internal const string Native = "Original: ";
    internal const string PixelArtPngFileSCreated = " arquivo(s) PNG de Pixel Art criado(s). Originais preservados.";
    internal const string OutputTooLargeChooseASmaller = "Imagem muito grande. Escolha uma escala menor (máximo de 40 megapixels).";
    internal const string CrispSizeLimit = "A imagem excede 40 megapixels ou 32768 px por lado. Redimensione a imagem ou use Classic (bicubic).";
    internal const string RotationSizeLimit = "RotSprite aceita até 262.144 pixels na origem ao girar em ângulos não retos. Reduza o sprite ou use Nearest Neighbor.";

    // ASCII Art
    internal const string SakiCreateAsciiArt = "SAKI | Criar ASCII Art - ";
    internal const string WidthCharacters = "Largura (caracteres):";
    internal const string InvertBrightnessForDarkBackgrounds = "Inverter Brightness para fundos escuros";
    internal const string BlackWhiteText = "Black & White (texto)";
    internal const string ColorHtml = "Em cores (HTML)";
    internal const string BWTxtColorHtmlOpen = "P&B em .txt | Cor em .html (abra no navegador). Originais preservados.\n";
    internal const string UseAMonospacedFontEG = "Veja a arte com uma fonte monoespaçada, como Consolas.";
    internal const string AsciiArtFileSCreatedOriginals = " arquivo(s) de ASCII Art criado(s). Originais preservados.";

    // Files
    internal const string SakiRotate = "SAKI | Girar";
    internal const string ChooseTransformation = "Escolha a transformação:";
    internal const string MirrorHorizontalLeftRight = "Espelhar na horizontal (esquerda/direita)";
    internal const string MirrorVerticalTopBottom = "Espelhar na vertical (cima/baixo)";
    internal const string Text90Clockwise = "90° no sentido horário";
    internal const string Text270Clockwise = "270° no sentido horário";
    internal const string Apply = "Aplicar";
    internal const string Rotated = "Giradas: ";
    internal const string OriginalCopiesKeptInBackup = "\r\nCópias dos originais mantidas em BACKUP.";
    internal const string Rename = "Renomear ";
    internal const string Files = " arquivos";
    internal const string NewBaseName = "Novo nome base:";
    internal const string Photo = "Foto";
    internal const string RenameAll = "Renomear todas";
    internal const string Image = "Imagem";
    internal const string InvalidBaseName = "Nome base inválido.";
    internal const string SakiRename = "SAKI | Renomear";
    internal const string Renamed = "Renomeados: ";
    internal const string AlreadyNamed = "\r\nJá nomeados: ";

    // Windows Explorer
    internal const string SakiUninstall = "SAKI | Desinstalar";
    internal const string Uninstalled = "O SAKI foi removido da conta do usuário atual.";
    internal const string UninstallationIncompleteReviewTheDetailsBelow = "Desinstalação incompleta. Confira os detalhes abaixo.";

    // Viewer
    internal const string ViewerSwissArmyKnifeForImages = "Visualizador | Swiss Army Knife of Images";
    internal const string Loading = "Carregando | ";
    internal const string ErrorLoading = "Erro ao carregar ";
    internal const string ViewerTitle = "Visualizar - [{0}/{1}] - {2} | I: Informações";

    // Collage
    internal const string AutomaticGrid = "Grid automático";
    internal const string CustomGrid = "Grid personalizado";
    internal const string HorizontalStrip = "Faixa horizontal";
    internal const string VerticalStrip = "Faixa vertical";
    internal const string FitKeepWholeImage = "Ajustar - imagem inteira";
    internal const string FillCenterCrop = "Preencher com Crop central";
    internal const string White = "Branco";
    internal const string Black = "Preto";
    internal const string Transparent = "Transparente";
    internal const string CustomColor = "Cor personalizada";
    internal const string SaveCollage = "Salvar colagem";
    internal const string Choose = "Escolher...";
    internal const string SakiCreateCollage = "SAKI | Criar colagem";
    internal const string ImagesInCollageOrder = "Imagens na ordem da colagem";
    internal const string Add = "Adicionar...";
    internal const string Remove = "Remover";
    internal const string MoveUp = "Subir";
    internal const string MoveDown = "Descer";
    internal const string Layout = "Disposição:";
    internal const string Columns = "Colunas:";
    internal const string ImageFit = "Ajuste:";
    internal const string WidthPx = "Largura (px):";
    internal const string HeightPx = "Altura (px):";
    internal const string GapPx = "Espaço (px):";
    internal const string MarginPx = "Margem (px):";
    internal const string Background = "Fundo:";
    internal const string Format = "Formato:";
    internal const string CollagePreview = "Preview da colagem";
    internal const string ImageFilter = "Imagens|*.jpg;*.jpeg;*.jfif;*.png;*.gif;*.bmp;*.webp;*.tif;*.tiff;*.heic;*.heif;*.avif|Todos os arquivos|*.*";
    internal const string ACollageCanContainUpTo = "A colagem aceita até 100 imagens. As demais não foram adicionadas.";
    internal const string AddAtLeastTwoImages = "Adicione pelo menos duas imagens.";
    internal const string MaximumOutput40Megapixels = "Limite de saída de 40 megapixels.";
    internal const string ReduceSpacingOrIncreaseTheCanvas = "Reduza o espaço ou aumente o tamanho da tela.";
    internal const string CannotRead = "Não foi possível ler ";
    internal const string RemoveOrReplaceIt = ". Remova ou substitua a imagem. ";
    internal const string Images = " imagens | ";
    internal const string PxOriginalsKept = " px. Originais preservados.";
    internal const string JpegUsesWhiteInsteadOfTransparency = " O JPEG usa branco no lugar da transparência.";
    internal const string JpegImageJpgJpeg = "Imagem JPEG|*.jpg;*.jpeg";
    internal const string PngImagePng = "Imagem PNG|*.png";
    internal const string ChooseAFilenameMatchingTheSelected = "Escolha um nome de arquivo compatível com o formato de saída.";
    internal const string ThisFileAlreadyExistsChooseA = "O arquivo já existe. Escolha outro nome.";
    internal const string JpegEncoderNotAvailable = "Codificador JPEG indisponível.";
    internal const string CollageSavedOriginalImagesWereNot = "Colagem salva. As imagens originais foram preservadas.\n\n";
    internal const string CouldNotSaveCollage = "Não foi possível salvar a colagem: ";
    internal const string TemporaryCollageFileCouldNotBe = "Não foi possível remover o arquivo temporário da colagem:\n";

    // PDF
    internal const string SakiPdfView = "SAKI - Visualizar PDF";
    internal const string EmptyPdf = "PDF vazio.";
    internal const string CouldNotOpenThePdfPdfium = "Não foi possível abrir o PDF (erro do PDFium ";
    internal const string PdfHasNoPages = "PDF sem páginas.";
    internal const string CouldNotReadThePage = "Não foi possível ler a página.";
    internal const string InvalidPageDimensions = "Dimensões inválidas da página.";
    internal const string IncompatibleBitmapStride = "Bitmap com stride incompatível.";
    internal const string FailedToCreateThePdfiumBitmap = "Falha ao criar a imagem do PDFium.";
    internal const string PdfTitle = "Visualizar PDF - [{0}/{1}] - {2} | Zoom {3:0}%";

    // Real-ESRGAN
    internal const string UnsupportedScale = "Escala não suportada.";
    internal const string ToUseAiResizeInstallReal = "Para usar AI Resize, instale o Real-ESRGAN-ncnn-vulkan localmente.\n\n";
    internal const string PlaceItsExeAndModelsFolder = "Coloque o executável e a pasta 'models' em:\n";
    internal const string DownloadOfficialHttpsGithubComXinntao = "Download oficial:\nhttps://github.com/xinntao/Real-ESRGAN-ncnn-vulkan/releases\n\n";
    internal const string MissingEngineOrModel = "Motor ou modelo ausente: ";
    internal const string AVulkanCapableGraphicsDriverIs = "É necessário um driver de vídeo compatível com Vulkan. As imagens originais foram preservadas.";
    internal const string PreparingAiUpscale = "Preparando AI Upscale de ";
    internal const string WaitingForTheRunningUpscaleTo = "Aguardando o encerramento do Upscale...";
    internal const string InputNotFound = "Entrada não encontrada";
    internal const string CouldNotLaunchRealEsrgan = "Não foi possível iniciar o Real-ESRGAN.";
    internal const string RealEsrganExitCode = "Código de saída do Real-ESRGAN: ";
    internal const string AiToolDidNotProduceA = "A ferramenta de AI não gerou um arquivo válido.";
    internal const string Processing2 = "Processando...";
    internal const string ImageSSavedAsNewPng = " imagem(ns) salva(s) em novos arquivos PNG. Originais preservados.";
    internal const string OperationCancelled = "\n\nOperação cancelada.";
    internal const string Failed2 = "\n\nFalhas: ";

    #endregion

    #region Absolute CINEMA

    // Processing
    internal const string GpuDisabledByUser = "GPU desativada pelo usuário";
    internal const string CpuImageOutsideGpuSizePolicy = "CPU em uso. Dimensões fora dos limites da GPU";
    internal const string CpuHardHueRangeBoundaries = "CPU em uso. Limites rígidos na faixa de Hue";
    internal const string CpuFallback = "Processamento alternativo na CPU: ";
    internal const string CpuFallbackGpuColorCheckExceeded = "CPU em uso. A diferença de cor na GPU excedeu a tolerância";
    internal const string NullHandle = ": handle nulo";
    internal const string GpuNameSize = "Tamanho do nome da GPU";
    internal const string GpuName = "Nome da GPU";
    internal const string CreateContext = "Criar contexto";
    internal const string CreateQueue = "Criar fila";
    internal const string CreateProgram = "Criar programa";
    internal const string OpenclBuild = "Compilação OpenCL ";
    internal const string CreateKernel = "Criar kernel";
    internal const string FindOpenclPlatforms = "Localizar plataformas OpenCL";
    internal const string ReadOpenclPlatforms = "Ler plataformas OpenCL";
    internal const string NoCompatibleOpenclGpu = "Nenhuma GPU compatível com OpenCL";
    internal const string CreateGpuBuffer = "Criar buffer da GPU";
    internal const string BindGpuBuffer = "Associar buffer da GPU";
    internal const string SetGpuOffset = "Definir offset da GPU";
    internal const string RunGpuKernel = "Executar kernel na GPU";
    internal const string ReadGpuResult = "Ler resultado da GPU";

    // Absolute CINEMA!
    internal const string NoneOriginal = "Nenhum / Original";
    internal const string ShowOriginals = "Ver originais";
    internal const string SaveXmpOnExport = "Salvar XMP ao exportar";
    internal const string SaveXmp = "Salvar XMP";
    internal const string LoadXmp = "Abrir XMP";
    internal const string KeepMetadata = "Manter Metadata (incl. GPS)";
    internal const string Copy = "Copiar";
    internal const string Paste = "Colar";
    internal const string ApplyToSelected = "Aplicar à seleção";
    internal const string ApplyToAll = "Aplicar a todas";
    internal const string SelectAll = "Selecionar todas";
    internal const string Export2 = "Exportar...";
    internal const string MultiSelect = "Seleção múltipla";
    internal const string SelectPhoto = "Selecionar foto ";
    internal const string CopyEffect = "Copiar efeito";
    internal const string PasteGlobalAdjustmentsFrom = "Colar os ajustes globais de ";
    internal const string AdjustmentsCopied = "Ajustes copiados";
    internal const string PasteEffect = "Colar efeito";
    internal const string OneUpdated = "1 atualizada";
    internal const string PasteToSelectedCount = "Colar nas selecionadas (";
    internal const string Images2 = " imagens";
    internal const string SelectEveryPhotoAcrossAllPages = "Selecionar todas as fotos de todas as páginas (Ctrl+A)";
    internal const string CopyGlobalAdjustmentsFromTheActive = "Copiar os ajustes globais da foto ativa (Ctrl+Shift+C)";
    internal const string PasteCopiedGlobalAdjustmentsToThe = "Colar os ajustes globais nas fotos selecionadas (Ctrl+Shift+V)";
    internal const string MatchSelectedPhotosToTheActive = "Aplicar os ajustes da foto ativa à seleção. O Crop e os ajustes locais continuam individuais.";
    internal const string MatchAllPagesToTheActive = "Aplicar os ajustes da foto ativa a todas as páginas. O Crop e os ajustes locais continuam individuais.";
    internal const string SelectedSuffix = " selecionadas";
    internal const string ClickForOnePhotoCtrlClick = "Clique para selecionar uma foto. Ctrl+clique adiciona ou remove fotos. Shift+clique seleciona um intervalo. Clique duas vezes para ampliar.";
    internal const string Updated = " atualizadas";
    internal const string ExportSelected = "Exportar seleção";
    internal const string ExportAll = "Exportar todas";
    internal const string ExportSelected2 = "Exportar seleção (";
    internal const string ExportAll2 = "Exportar todas (";

    // Controls
    internal const string CopySupportedDescriptiveAndCaptureMetadata = "Copiar os campos de Metadata compatíveis, incluindo GPS, com o ExifTool. Desmarque para ignorar a cópia. Os originais serão preservados.";
    internal const string ResetSelected = "Redefinir seleção";
    internal const string ColorizeTheSelectedPhotographOtherPhotographs = "Usar Smart Colorization na foto selecionada. As demais mantêm seus ajustes.";
    internal const string ExportEachPhotoWithItsOwn = "Exportar cada foto com seus próprios ajustes. Os originais serão preservados.";
    internal const string SaveEachSelectedPhotoToIts = "Salvar os ajustes de cada foto selecionada em seu próprio .saki.xmp (Ctrl+S).";
    internal const string RestoreTheActivePhotoOnlyCtrl = "Restaurar apenas os ajustes da foto ativa (Ctrl+O).";
    internal const string AlsoSaveEditableXmpRecipesBefore = "Salvar também os ajustes em XMP antes de exportar. Os originais serão preservados.";
    internal const string CheckPhotosAcrossPagesClickTo = "Marque fotos em várias páginas. Clique para adicionar ou remover. Use Shift+clique para selecionar um intervalo.";
    internal const string LowprofileTip = "LowProfile - procurar duplicatas e fotos semelhantes e avaliar Exposure, Brightness e Framing";
    internal const string LensCorrectionManualSelectedPhotos = "Lens Correction - ajustes manuais nas fotos selecionadas";
    internal const string RedEyeRemovalSelectedPhoto = "Red Eye Removal - foto selecionada";
    internal const string AdjustmentBrushKActivePhotoOnly = "Adjustment Brush (K) - apenas na foto ativa";
    internal const string ColorGradingShadowsMidtonesAndHighlights = "Color Grading - ajuste Shadows, Midtones e Highlights";
    internal const string ClippingWarningJRedHighlightsBlue = "Clipping Warning (J) - Highlights em vermelho e Shadows em azul. Somente no Preview.";
    internal const string WhiteBalanceEyedropperSelectedPhoto = "White balance eyedropper - foto selecionada";
    internal const string LateralChromaticAberrationCorrectionSelectedPhoto = "Chromatic aberration - reduzir franjas de cor na foto selecionada";
    internal const string SpotRemovalFeatheredCloningSelectedPhoto = "Spot Removal · Heal / Clone · Foto ativa";
    internal const string RadialAndGraduatedLocalAdjustmentsSelected = "Local adjustments - usar Radial mask ou Linear gradient na foto selecionada";
    internal const string UndoLastEditingStepCtrlZ = "Undo (Ctrl+Z) - desfazer a última edição";
    internal const string RedoEditingStepCtrlY = "Redo (Ctrl+Y) - refazer a edição";
    internal const string CropTheSelectedPhotographC = "Crop (C) - recortar a foto selecionada";
    internal const string CorrectTheSelectedPhotographSHorizon = "Straighten (H) - alinhar o horizonte da foto selecionada";
    internal const string CompareTheOriginalAndEditedPreview = "Split (B) - arraste a linha no Preview para comparar o original e a edição.";
    internal const string RawBaseDevelopmentForSelectedPhotos = "Escolha a revelação inicial das fotos RAW selecionadas. Neutral RAW mantém a renderização anterior do SAKI.";
    internal const string ShowTheCameraSEmbeddedJpeg = "Camera Preview exibe o JPEG incorporado apenas como referência. A edição e a exportação usam o RAW.";
    internal const string CameraPreviewEmbeddedJpeg = "Camera Preview (JPEG incorporado) | ";
    internal const string Controls = "Controles";
    internal const string UseOpenclGpuWhenAvailableUncheck = "Usar a GPU via OpenCL quando disponível. Desmarque para usar apenas a CPU multicore.";
    internal const string Reset = "Redefinir";
    internal const string ClickDragPointsRightClickTo = "Clique ou arraste os pontos. Use o botão direito para remover.";
    internal const string AdaptiveLocalExposureCorrectionProtectsDeep = "Smart Photometry ajusta Exposure por região e preserva os tons mais escuros (Blacks) e as áreas claras.";
    internal const string AdvancedAdjustments = "Ajustes avançados";
    internal const string WhiteBalanceTintGreenToMagenta = "Tint ajusta o White balance do verde (-) ao magenta (+).";
    internal const string SingleImageHdrLookTonalCompression = "HDR Effect simula HDR com uma foto por meio de compressão de tons e detalhes locais.";
    internal const string AdaptiveMultiscaleLuminanceDetailWaterFoliage = "Nature Details usa a Luminance para realçar texturas da água, folhagem, nuvens e céu noturno sem criar detalhes.";
    internal const string LuminanceSharpeningPreservesAlphaFullResolution = "Sharpness atua em Luminance e preserva o canal alpha. A exportação usa o Grid original de pixels.";

    // Preview
    internal const string LoadingPreviews = "Carregando Previews...";
    internal const string Select = "Selecionar ";
    internal const string RawUsesFloat32CpuMulticoreOpencl = "RAW usa Float32 na CPU multicore. OpenCL está disponível para imagens comuns.";
    internal const string CpuOnly2 = "Somente CPU";
    internal const string EditColorization = "Editar Colorization";
    internal const string ActiveCtrlClickToAddShift = " (ativa) | Ctrl+clique para adicionar, Shift+clique para selecionar um intervalo.";
    internal const string RawBasePreview = "Preview inicial do RAW: ";
    internal const string PreviewError = "Erro no Preview: ";
    internal const string GpuActive = "GPU ativa";
    internal const string SmallPreviewsMayUseCpuUncheck = ". Previews pequenos podem usar a CPU. Desmarque para desativar a GPU.";
    internal const string OpenClRawNote = "RAW usa Float32 na CPU multicore. OpenCL permanece disponível para imagens comuns.";
    internal const string HistogramError = "Erro no Histogram: ";

    // Actions
    internal const string SelectAReadablePreviewImageFirst = "Primeiro, selecione uma foto com Preview disponível.";
    internal const string LutLibrary = "Biblioteca de LUTs: ";
    internal const string SaveIndividualAdjustmentsFor = "Salvar os ajustes individuais de ";
    internal const string SelectedPhotosExistingSakiRecipesFor = " fotos selecionadas? Os ajustes SAKI salvos para essas fotos serão substituídos.";
    internal const string SakiSaveXmp = "SAKI | Salvar XMP";
    internal const string Saving = "Salvando: ";
    internal const string SavedAdjustmentRecipes = "Conjuntos de ajustes salvos: ";
    internal const string OriginalPhotosWereNotModified = ". As fotos originais foram preservadas.";
    internal const string RestoreTheSavedXmpAdjustments = "Restaurar os ajustes salvos no XMP?";
    internal const string RestoreTheSelectedPhotoSXmp = "Restaurar os ajustes XMP da foto selecionada?";
    internal const string OnlyTheActivePhotoWillChange = " Apenas a foto ativa será alterada.";
    internal const string SakiLoadXmp = "SAKI | Abrir XMP";

    // Geometry
    internal const string Free = "Livre";
    internal const string DragHandlesToResizeDragInside = "Arraste as alças para redimensionar ou o interior para mover. Shift+arrastar inicia outro Crop.";

    // Split
    internal const string AbsoluteCinemaPhotoPreview = "Absolute CINEMA! | Preview da foto";
    internal const string LoadingPreview = "Carregando Preview...";
    internal const string EscClickClose = "  |  Esc / Clique para fechar";

    // Presets
    internal const string ImportCube = "Importar .cube...";
    internal const string RefreshLuts = "Atualizar LUTs";
    internal const string GetMoreLuts = "Obter mais LUTs";
    internal const string Credits = "Créditos";
    internal const string FilmGrainTip = "Film ISO simula o perfil de grão do filme. Aumente Film grain acima de zero para ver o efeito.";
    internal const string Filters = " filtros";
    internal const string NoLutsFound = "LUTs não encontradas";
    internal const string LoadingPreviews2 = " | Carregando Previews: ";
    internal const string Selected = "Seleção: ";
    internal const string OkToConfirm = " | OK para confirmar";
    internal const string AllCategories = "Todas as categorias";
    internal const string PlaceLutsCreditsTxtInThe = "Coloque luts_credits.txt na pasta SAKI_LUTS.";
    internal const string CouldNotOpenLutCredits = "Não foi possível abrir os créditos das LUTs: ";
    internal const string CouldNotOpenCubelut = "Não foi possível abrir o CubeLUT: ";
    internal const string ImportColorLookupTables = "Importar LUTs";
    internal const string SakiImportLuts = "SAKI | Importar LUTs";
    internal const string Importing = "Importando: ";
    internal const string SakiLutImport = "SAKI | Importação de LUTs";
    internal const string SomeLutsCouldNotBeLoaded = "Algumas LUTs não puderam ser carregadas.";
    internal const string Uncategorized = "Sem categoria";
    internal const string InvalidLutNumber = "Número inválido na LUT: ";
    internal const string LutExceeds128Mb = "A LUT excede 128 MB.";
    internal const string CombinedOrDuplicateLutSizesAre = "Tamanhos de LUT combinados ou repetidos não são compatíveis.";
    internal const string UnsupportedLutSize = "Tamanho de LUT incompatível.";
    internal const string InvalidLutDomain = "Domínio de LUT inválido.";
    internal const string InvalidLutInputRange = "Faixa de entrada da LUT inválida.";
    internal const string UnexpectedLutData = "Dados inesperados na LUT: ";
    internal const string IncompleteLutTable = "Tabela de LUT incompleta.";
    internal const string LutDomainMaximumMustExceedMinimum = "O valor máximo do domínio da LUT deve ser maior que o mínimo.";

    // Smart Colorization
    internal const string SourceChangedSinceColorizationResetThe = "O original mudou após o uso de Smart Colorization. Redefina os ajustes e reabra a foto.";
    internal const string PaintAtLeastOneColorOn = "Pinte pelo menos uma cor em uma área visível.";
    internal const string ChooseColor = "Escolher cor...";
    internal const string ApplyToPhoto = "Aplicar à foto";
    internal const string CancelProcessing = "Cancelar processo";
    internal const string MarkDifferentRegionsWithTheirIntended = "Marque cada região com a cor desejada e clique em Colorize / Preview.";
    internal const string ColorizationRestoredRefineTheMarksOr = "Smart Colorization restaurada. Refine as marcas ou aplique à foto.";
    internal const string RemoveColorization = "Remover Colorization";
    internal const string PaintShortStrokesOnSkinSky = "Faça traços curtos na pele, no céu, nas roupas, na vegetação e em outras áreas.";
    internal const string EraserActive = "Eraser ativo";
    internal const string Marks = "Marcas";
    internal const string ColorizationResult = "Resultado";
    internal const string FitImage = "Ajustar à tela";
    internal const string WheelZoomRightDragPan = "Zoom na roda | Pan com o botão direito";
    internal const string Color = "Cor ";
    internal const string GenerateANewPreviewFirst = "Gere um novo Preview primeiro.";
    internal const string RemoveAllColorMarks = "Remover todas as marcas de cor?";
    internal const string MarksOrSettingsChangedGenerateA = "Marcas ou ajustes alterados. Gere outro Preview.";
    internal const string Cancelling = "Cancelando...";
    internal const string PaintAtLeastOneColorOn2 = "Pinte pelo menos uma cor na foto.";
    internal const string OptimizingColorPropagation = "Otimizando a propagação das cores...";
    internal const string Cancelled = "Operação cancelada.";
    internal const string Error = "Erro: ";
    internal const string PreviewReadyAddMarksToRefine = "Preview pronto. Adicione marcas para refinar ou aplique à foto.";

    // RAW
    internal const string RawRequiresTheX64BuildOf = "Para abrir RAW, use a versão x64 do SAKI.";
    internal const string RawLibraryMissing = "Para abrir RAW, coloque libraw.dll (x64) na pasta do SAKI.";
    internal const string RawLibraryLoadError = "Não foi possível carregar libraw.dll x64 ou uma de suas dependências.";
    internal const string LibrawInitializationFailed = "Falha ao iniciar a LibRaw.";
    internal const string NoSupportedEmbeddedJpegPreviewIs = "Nenhum Preview JPEG incorporado compatível disponível.";
    internal const string InvalidEmbeddedJpegSize = "Tamanho inválido do JPEG incorporado.";
    internal const string EmbeddedPreviewIsNotJpeg = "O Preview incorporado não é JPEG.";
    internal const string ThisLibrawBuildDoesNotExpose = "Esta versão da LibRaw não oferece a API de Preview incorporado.";
    internal const string LibrawReturnedNoImage = "A LibRaw não retornou uma imagem.";
    internal const string IncompatibleLibrawCApiUseA = "API C da LibRaw incompatível. Use uma versão x64 oficial recente.";
    internal const string LibrawDidNotReturnASupported = "A LibRaw não retornou uma imagem RGB de 16 bits compatível.";
    internal const string RawExceedsThe100MpMemory = "A foto RAW excede o limite de segurança de 100 MP.";
    internal const string RawOutputFormatUnavailable = "Formato de saída RAW indisponível.";
    internal const string Png16ValidationFailed = "Falha na validação do PNG16.";
    internal const string Png16MissingIend = "Bloco IEND ausente no PNG16.";
    internal const string MetadataWriteChangedTheRawExport = "A gravação de Metadata alterou os pixels da exportação RAW ou a estrutura RGB16.";
    internal const string PngSignatureInvalid = "Assinatura PNG inválida.";
    internal const string PngChunkOutsideFile = "Chunk PNG fora dos limites do arquivo.";
    internal const string InvalidPngIhdrLength = "Tamanho do IHDR do PNG inválido.";
    internal const string PngIsNotRgb16 = "O PNG não é RGB16.";
    internal const string IncompleteRgb16Png = "PNG RGB16 incompleto.";
    internal const string Rgb16TiffByteOrderChanged = "A ordem dos bytes do TIFF RGB16 mudou.";
    internal const string TiffIfdOutsideFile = "IFD do TIFF fora dos limites do arquivo.";
    internal const string TiffRgb16PixelLayoutChanged = "A estrutura dos pixels do TIFF RGB16 mudou.";
    internal const string TiffIsNotRgb16 = "O TIFF não é RGB16.";
    internal const string Tiff16HeaderValidationFailed = "Falha na validação do cabeçalho TIFF16.";
    internal const string Tiff16TagsValidationFailed = "Falha na validação das tags TIFF16.";
    internal const string Tiff16BitDepthValidationFailed = "Falha na validação da profundidade de bits do TIFF16.";

    // Metadata
    internal const string CopyAll = "Copiar tudo";
    internal const string SakiClipboard = "SAKI | Área de transferência";
    internal const string ReadingMetadata = "Lendo Metadata...";
    internal const string MetadataReadError = "Não foi possível ler Metadata: ";
    internal const string MetadataWindowClosed = "Janela de Metadata fechada: ";
    internal const string FileSize = "Tamanho do arquivo: ";
    internal const string Modified = "Modificado em: ";
    internal const string NoDescription = "(sem descrição)";
    internal const string XmpPropertyReadError = "Erro ao ler a propriedade XMP: ";
    internal const string Warning = "Aviso: ";
    internal const string EmbeddedMetadataCouldNotBeRead = "Não foi possível ler os campos de Metadata incorporados: ";
    internal const string ExternalXmpSidecarReadOnly = "XMP sidecar externo (somente leitura)";
    internal const string AdditionalSidecarContentOmitted = "[Conteúdo adicional do sidecar omitido]";
    internal const string SidecarReadError = "Erro ao ler o sidecar: ";
    internal const string EditMetadata = "Editar Metadata";
    internal const string ImageMetadataExifIptcXmp = "Metadata da imagem (EXIF / IPTC / XMP)";
    internal const string SelectAnImage = "Selecione uma imagem.";

    // ExifTool
    internal const string MetadataPreservationSkippedExiftoolIsNot = "O ExifTool não está instalado. As imagens serão exportadas sem copiar Metadata.";
    internal const string MetadataPreservationUnavailableFor = ": preservação de Metadata indisponível para ";
    internal const string MetadataSuffix = " | Metadata: ";
    internal const string ExiftoolOutputIsEmpty = "A saída do ExifTool está vazia.";
    internal const string PreviousExportTemporaryCleanup = "Limpeza dos temporários da exportação anterior: ";
    internal const string MetadataPreservationFailedOriginalRenderedExport = " | falha ao preservar Metadata. Exportação original mantida: ";
    internal const string MetadataTemporaryCleanup = "Limpeza dos arquivos temporários de Metadata: ";
    internal const string InstallExiftoolExiftoolExeWithIts = "Para editar, instale ExifTool/exiftool.exe junto com a pasta exiftool_files.";
    internal const string SakiEditMetadata = "SAKI | Editar Metadata";
    internal const string RawPreservedChangesAreStoredIn = "RAW preservado. Alterações salvas em ";
    internal const string ChangesModifyThisFileExiftoolKeeps = "As alterações modificam este arquivo. O ExifTool mantém o backup original.";
    internal const string CheckOnlyTheFieldsToChange = "Marque só os campos que deseja alterar. Um campo marcado e vazio será removido.";
    internal const string Save = "Salvar";
    internal const string UseSingleLineValues = "Use valores em uma única linha.";
    internal const string RatingMustBe0To5 = "XMP-xmp:Rating deve ficar entre 0 e 5.";
    internal const string WriteTheSelectedFields = "Gravar os campos selecionados?";
    internal const string SavingMetadata = "Salvando Metadata...";
    internal const string MetadataWriteFailedReviewTheFile = "Falha ao gravar Metadata. Confira o arquivo e o backup antes de tentar novamente.";
    internal const string SourceImageNotFound = "Imagem de origem não encontrada.";
    internal const string ExiftoolArgumentsCannotContainLineBreaks = "Os argumentos do ExifTool não podem conter quebras de linha nem caracteres NUL.";
    internal const string ExiftoolCouldNotStart = "Não foi possível iniciar o ExifTool.";
    internal const string ExiftoolTimedOutInspectTheOriginal = "O tempo do ExifTool se esgotou. Confira o original e o backup antes de tentar novamente.";
    internal const string ExiftoolCommunicationDidNotFinishInspect = "Comunicação incompleta com o ExifTool. Confira o arquivo e o backup antes de tentar novamente.";
    internal const string ExiftoolCommunicationFailed = "Falha na comunicação com o ExifTool. ";
    internal const string ExiftoolExitCode = "Código de saída do ExifTool: ";
    internal const string ExpectedMetadataOutputWasNotCreated = "A saída de Metadata esperada não foi criada: ";
    internal const string ExiftoolReturnedNoConfirmationCheckThe = "O ExifTool não confirmou a gravação. Confira o arquivo antes de tentar novamente.";
    internal const string ExiftoolDidNotExitAfterTermination = "O ExifTool não foi encerrado após a solicitação.";
    internal const string ExiftoolFailedAndItsProcessCould = "O ExifTool falhou e não foi possível encerrar o processo. ";
    internal const string InspectTheOriginalAndBackupBefore = "Confira o original e o backup antes de tentar novamente.";

    // Retouch
    internal const string ClickANeutralGrayOrWhite = "White balance - clique em branco ou cinza neutro. Evite Highlights e Shadows extremos.";
    internal const string ShowGuides = "Ver guias";
    internal const string ResetThisTool = "Redefinir ferramenta";
    internal const string PreviewBeforeLensCorrectionCropStraighten = "Prévia antes de Lens Correction, Perspective, Crop e Straighten. Os ajustes afetam só a foto ativa.";
    internal const string DragToPaintRightDragTo = "Arraste para pintar. Apague com o botão direito. Use a roda para zoom. Ajustes de tom afetam a área pintada.";
    internal const string MaskLimitReachedUndoAStroke = "Limite da Mask atingido. Use Undo para continuar.";
    internal const string Strokes = "Traços: ";
    internal const string RightDragToEraseCtrlZ = ". Arraste com o botão direito para apagar. Undo (Ctrl+Z) e Redo (Ctrl+Y).";
    internal const string AlignRedAndBlueWithGreen = "Ajuste Red scale e Blue scale em relação ao canal Green para reduzir franjas de cor.";
    internal const string QuadTool = "Perspective (P) · Quatro cantos · Por padrão, apenas a foto ativa";
    internal const string QuadActive = "Apenas a foto ativa";
    internal const string QuadHint = "Arraste os quatro cantos até as bordas de uma superfície plana. A prévia preenche o quadro original com a área marcada, antes de Crop e Straighten.";
    internal const string QuadPreview = "Prévia ao vivo";
    internal const string QuadGrid = "Grade";
    internal const string BlurTool = "Lens Blur (L) · Camera, Subject, Magic Wand";
    internal const string MasksTool = "Masks (M) · Radial, Linear, Adjustment Brush (K) e Sky Mask (S)";
    internal const string MasksTitle = "Masks · Ajustes locais";
    internal const string ShowMaskOverlay = "Show Mask (O)";
    internal const string InvertMask = "Inverter máscara";
    internal const string NewMaskAction = "Nova máscara";
    internal const string UndoPaint = "Desfazer traço";
    internal const string RedoPaint = "Refazer traço";
    internal const string SkyHint = "Refine o céu com Paint ou Erase. W alterna Magic Wand. O alterna Show Mask.";
    internal const string SkySensitivity = "Sensibilidade (%)";
    internal const string BlurFocusHint = "Arraste para posicionar o foco. Ajuste o F-Stop para o bokeh. O oculta a máscara.";
    internal const string BlurSkyHint = "Refine o céu com Magic Wand ou o pincel. Ajuste o F-Stop para o bokeh.";
    internal const string BlurPaintHint = "Pinte para desfocar. O botão direito protege detalhes. Ajuste o F-Stop para controlar o desfoque.";
    internal const string PaintHint = "Paint adiciona à máscara. Arraste com o botão direito para apagar.";
    internal const string EraseHint = "Erase remove partes da máscara. Use Paint para recuperá-las.";
    internal const string SetFocus = "Set Focus";
    internal const string FocusRadius = "Raio do foco (%)";
    internal const string ClearPick = "Limpar";
    internal const string WandTolerance = "Tolerância (%)";
    internal const string WandContiguous = "Áreas contíguas";
    internal const string SubjectHint = "Clique no assunto para mantê-lo nítido. Clique no fundo com o botão direito. O mostra a máscara.";
    internal const string PickHint = "Clique para incluir uma cor. Botão direito para excluir. W alterna com o pincel. O mostra a máscara.";
    internal const string PickLimit = "Limite de amostras atingido. Desfaça uma amostra ou limpe a seleção.";
    internal const string BlurAmount = "Intensidade (%)";
    internal const string SubjectMeters = "Distância de foco (m)";
    internal const string BackgroundMeters = "Fundo (m)";
    internal const string RoundIris = "Bokeh · Circular";
    internal const string HealHint = "Clique ou pinte sobre a mancha. Heal usa a textura próxima. Shift inicia outro retoque.";
    internal const string SpotSampleHint = "1. Comece na textura limpa. 2. Arraste até a mancha e solte. Heal adapta a luz ao redor.";
    internal const string SpotCloneHint = "1. Comece na origem. 2. Arraste até o destino e solte para copiar os pixels.";
    internal const string SpotAwaitTarget = "Origem definida. Clique no destino. Botão direito para cancelar.";
    internal const string SpotAddedDragHandlesToMove = "Arraste pelo interior dos círculos. Shift inicia outro retoque. H alterna as guias.";
    internal const string SpotSource = "Origem";
    internal const string SpotTarget = "Destino";
    internal const string ZoomPanHint = "Após ampliar, arraste para mover a foto. Também pode usar o botão do meio.";
    internal const string ClickThePupilWheelToZoom = "Clique na pupila. Use a roda para zoom. Arraste o centro e ajuste Radius para cobrir apenas a pupila.";
    internal const string DragFromCenterStartToEnd = "Arraste do início até o fim ou clique nos dois pontos. Arraste as alças para mover.";
    internal const string RemoveSelected = "Remover seleção";
    internal const string NeutralSampleAppliedClickAgainTo = "Amostra neutra aplicada. Clique novamente para substituí-la.";
    internal const string SampleTooDarkOrClippedChoose = "Amostra escura ou estourada. Escolha outro ponto neutro.";
    internal const string WhiteBalanceFailed = "Falha no White balance: ";
    internal const string NowClickTheMaskEndRadius = "Clique para definir o fim da Mask ou o Radius.";
    internal const string ChooseTwoDistinctPoints = "Escolha dois pontos distintos.";
    internal const string MaskAddedDragHandlesToMove = "Mask adicionada. Arraste as alças para movê-la ou crie outra.";

    // LUTs
    internal const string StoredLutHasChanged = "A LUT armazenada foi alterada: ";
    internal const string LutChangedWhileLoading = "A LUT foi alterada durante o carregamento.";
    internal const string Maximum128LoadedLutsPerEditor = "Limite de 128 LUTs por sessão do editor.";
    internal const string LoadedLutMemoryLimitReached128 = "Limite de memória para LUTs atingido (128 MiB).";
    internal const string LutLookup = "Busca de LUT: ";
    internal const string LutChangedWhileImporting = "A LUT mudou durante a importação.";
    internal const string InvalidStoredLutIdentifier = "Identificador inválido de LUT armazenada.";
    internal const string MissingLutInSakiLuts = "LUT ausente em SAKI_LUTS: ";
    internal const string SakiLutLibrary = "SAKI | Biblioteca de LUTs";
    internal const string ScanningSakiLuts = "Verificando SAKI_LUTS...";
    internal const string Loading2 = "Carregando: ";
    internal const string Maximum128LutsLoadedRemainingFiles = "Limite de 128 LUTs atingido. Os demais arquivos continuam no disco.";
    internal const string LutLibraryUpdated = "Biblioteca de LUTs atualizada.";
    internal const string SomeStoredLutsWereNotLoaded = "Algumas LUTs armazenadas não foram carregadas.";

    // XMP
    internal const string InvalidXmp = "Ajustes XMP do SAKI inválidos ou incompatíveis.";
    internal const string SourcePhotographNotFound = "Foto de origem não encontrada.";
    internal const string SakiRecipeIsTooLarge = "Arquivo de ajustes do SAKI muito grande.";
    internal const string ImportTheSelectedLutIntoSaki = "Importe a LUT selecionada para SAKI_LUTS antes de salvar.";
    internal const string UnknownSavedPreset = "Preset salvo desconhecido: ";
    internal const string SourceHasChangedSinceTheColorization = "O original mudou desde que os ajustes de Smart Colorization foram salvos.";

    // Lens Correction
    internal const string LensBatchCaption = ManualCorrection + "mesmos ajustes em todo o lote";
    internal const string ShowOriginal = "Ver original";
    internal const string OfCount = " de ";
    internal const string PhotosSelected = " fotos selecionadas";
    internal const string ApplyCount = "Aplicar (";

    // LowProfile
    internal const string AlreadyInLowprofile = "A foto já está em Lowprofile.";
    internal const string FileChangedDuringReview = "O arquivo mudou durante a análise.";
    internal const string VeryDark = "Muito escura";
    internal const string VeryBright = "Muito clara";
    internal const string ComparingPhotos = "Comparando fotos...";
    internal const string NoFreeDestinationName = "Nenhum nome livre no destino.";
    internal const string RejectedOnly = "Apenas fotos reprovadas podem ser movidas.";
    internal const string SourceChangedMissingOrProtectedScan = "A foto mudou, está ausente ou protegida. Analise novamente.";
    internal const string ReferencePhotoChangedOrMissingScan = "A foto de referência mudou ou está ausente. Analise novamente.";
    internal const string LowprofileIsALinkMoveSkipped = "Lowprofile é um link. Movimentação ignorada.";
    internal const string LinkedXmpMoveSkipped = "O XMP é um link. Movimentação ignorada.";
    internal const string PhotoChangedWhileMoving = "A foto mudou durante a movimentação.";
    internal const string RestoreXmpManuallyFrom = " | Restaure o XMP manualmente a partir de ";
    internal const string Review = "Analisar";
    internal const string Keep = "Manter";
    internal const string MoveRejected = "Mover reprovadas";
    internal const string RejectSuggested = "Reprovar sugestões";
    internal const string ClearChecks = "Limpar marcas";
    internal const string Reject = "Reprovar";
    internal const string Reason = "Motivo";
    internal const string SourceFolder = "Pasta de origem";
    internal const string ReadingOriginals = "Lendo originais...";
    internal const string Closing = "Fechando...";
    internal const string MovedToLowprofile = "Fotos reprovadas movidas para Lowprofile: ";
    internal const string Reviewing = "Analisando: ";
    internal const string Moving = "Movendo: ";
    internal const string SkippedFiles = "Arquivos ignorados: ";
    internal const string NoCandidatesFoundInTheReadable = "Nenhuma candidata entre as fotos que puderam ser lidas.";
    internal const string ExactDuplicate = "Duplicata exata";
    internal const string SimilarFrame = "Foto semelhante";
    internal const string RejectedSuffix = " reprovadas / ";
    internal const string ReviewNote = " candidatas. Marque Reprovar para mover os originais para Lowprofile. Fotos desmarcadas ficam na origem.";
    internal const string MoveRejectedCount = "Mover reprovadas (";
    internal const string ReviewTitle = "Analisar  ·  ";
    internal const string KeepTitle = "Manter  ·  ";
    internal const string Move = "Mover ";
    internal const string ConfirmMove = " foto(s) original(is) reprovada(s) e os XMP associados para a subpasta Lowprofile de cada pasta de origem?\r\n\r\n";
    internal const string UnsavedWarning = "As fotos movidas sairão deste lote e perderão os ajustes ainda não salvos. Arquivos existentes serão preservados.";

    #endregion
}
