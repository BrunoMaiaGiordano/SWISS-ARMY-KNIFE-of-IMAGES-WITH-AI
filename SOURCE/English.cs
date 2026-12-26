internal static partial class SakiText
{
    #region Interface and tools
    internal const string GalleryScrollTip = "Scroll through the gallery or use the mouse wheel";
    internal const string SessionMenu = "Session";
    internal const string SaveSession = "Save session";
    internal const string ResumeSession = "Open last session";
    internal const string AddToSession = "Add to Session";
    internal const string RemoveFromSession = "Remove from Session";
    internal const string NoNewPhotos = "No new supported photos were selected.";
    internal const string ConfirmSessionRemoval = "Remove {0} photo(s) from this session? The original files and XMP sidecars will remain untouched. Unsaved adjustments to the removed photos will be discarded.";
    internal const string SessionSaved = "Session saved";
    internal const string ReplaceSession = "Open the last saved session? Unsaved changes in this batch will be lost.";
    internal const string OpenSession = "Open Session...";
    internal const string SessionFileType = "SAKI Absolute CINEMA Session";
    internal const string SessionSaveFilter = "SAKI Session (*.saki)|*.saki";
    internal const string SessionFileFilter = "SAKI Sessions (*.saki; *.saki-session.xml)|*.saki;*.saki-session.xml";
    internal const string ReplaceWithNamedSession = "Open this session? Unsaved changes in the current batch will be lost.";
    internal const string ConfirmSessionOverwrite = "Replace the existing session file?";
    internal const string OpenOneSession = "Select one session file at a time.";
    internal const string AskLast = "Open the last saved session? Choose No to select photos or another saved session.";
    internal const string MissingPhotos = "Missing photos: {0}. Continue with the remaining photos?";
    internal const string DeselectAll = "Deselect All";
    internal const string InvertSelection = "Invert Selection";
    internal const string RatingMenu = "Rate photos";
    internal const string SelectRating = "Select by rating";
    internal const string NoStars = "Unrated";
    internal const string ClearRating = "Clear rating";
    internal const string ManyFolders = "Open {0} folders in Explorer?";
    internal const string OpenInExplorer = "Open in Explorer";
    internal const string RatingBusy = "Ratings are busy. Try again.";
    internal const string StartingBatch = "{0} photos   •   Loading previews   {1} / {2}";


    // SAKI
    internal const string WindowIcon = "SAKI window icon: ";
    internal const string Culture = "en-US";

    // Installer
    internal const string AskShortcut = "Create an Absolute CINEMA! shortcut on your desktop?";
    internal const string ShortcutExists = "An existing shortcut was left unchanged.";
    internal const string ShortcutFailed = "The desktop shortcut could not be created.";
    internal const string SakiLocalInstaller = "SAKI | Local Installer";
    internal const string InstallerIcon = "Installer icon: ";
    internal const string InstallerArtwork = "Installer artwork: ";
    internal const string InstallerTagline = "Batch-edit photos, including RAW: do with us what you already do with others.";
    internal const string InstallSakiForTheCurrentWindows = "Install SAKI for the current Windows user?";
    internal const string InstallScope = "Local setup  |  No administrator privileges required\nAdds tools to the Windows Explorer context menu.";
    internal const string CreatedByBrunoMaiaGiordano = "Created by Bruno Maia Giordano";
    internal const string Install = "Install";
    internal const string Cancel = "Cancel";
    internal const string SakiInstallation = "SAKI | Installation";
    internal const string InstallationSuccess = "Swiss Army Knife successfully installed!";
    internal const string InstallationCompletedWithWarningsReviewThe = "Installation completed with warnings. Review the details below.";
    internal const string InstallationError = "Installation error: ";
    internal const string InstallationFailedAndMayBeIncomplete = "Installation failed and may be incomplete.";

    // Windows Explorer
    internal const string ExplorerMultipleSelectionSetting = "Explorer multiple-selection setting: ";
    internal const string LegacyMenu = "Legacy menu: ";
    internal const string ViewSlideshow = "👁 View/Slideshow";
    internal const string ConvertMenu = "🔀 Convert image(s)";
    internal const string BatchRename = "🆔 Batch Rename";
    internal const string CreateCollage = "▦ Create Collage";
    internal const string ResizeForWeb = "📐 Resize for Web";
    internal const string Rotate = "🌀 Rotate";
    internal const string CreateAsciiArt = "₪ Create ASCII Art";
    internal const string About = "ℹ About";
    internal const string PdfView = "PDF View";
    internal const string LegacyRawMetadataMenu = "Legacy RAW metadata menu: ";
    internal const string Icon = " | Icon: ";

    // Files
    internal const string MissingWebP = "'libwebp.dll' was not found in the application folder. Copy it there to use WebP.";
    internal const string DependencyError = "Dependency Error";
    internal const string TheLibwebpDllFoundHasAn = "The 'libwebp.dll' found has an incompatible architecture. Download and use the x64 version of the DLL.";
    internal const string ArchitectureError = "Architecture error";

    // Commands
    internal const string PdfiumDllWasNotFoundPut = "pdfium.dll was not found. Put its x64 version in the SAKI folder.";
    internal const string IncompatiblePdfiumDllTheApplicationAnd = "Incompatible pdfium.dll. The application and the DLL must both be x64.";
    internal const string CouldNotOpenPdf = "Could not open PDF: ";
    internal const string UsageSakiExeRawcheckPhotoDng = "Usage: SAKI.exe -rawcheck \"photo.dng\"";
    internal const string SakiRawCheck = "SAKI | RAW check";
    internal const string LibrawRgb16DecodedSuccessfully = "LibRaw RGB16 decoded successfully.\r\n";
    internal const string RawSampleValues = "\r\nFloat32 working buffer (RGB).\r\nDistinct RGB16 sample values: ";
    internal const string NoFilesWritten = "\r\nNo files written.";
    internal const string RawOriginalsAreProtectedUseAbsolute = "RAW originals are protected. Use Absolute CINEMA!, View or Convert first.";
    internal const string CreatedAndDevelopedByBrunoMaia = "Created and developed by Bruno Maia de Andrade\n\n";
    internal const string LicenceFreeSoftwareUnderGpl3 = "Licence | Free software under GPL 3\n";
    internal const string AboutTheSakiSwissArmyKnife = "About the SAKI | Swiss Army Knife of Images";

    // Batch
    internal const string BatchOperationFailed = "Batch operation failed: ";
    internal const string BatchQueueError = "Batch queue error: ";
    internal const string PreparingBatch = "Preparing batch...";
    internal const string BatchProcessingFailed = "Batch processing failed: ";

    // Conversion
    internal const string ConvertTitle = "Convert ";
    internal const string FilesTitle = " Files";
    internal const string ChooseTheOutputFormat = "Choose the output format:";
    internal const string RawPrecisionNote = "RAW originals are preserved. RGB16 options retain high precision; other outputs use 8-bit pixels.";
    internal const string ConvertBackupNote = "Originals are moved to BACKUP after verification. RAW originals stay in place. No overwrites.";
    internal const string Convert = "Convert";
    internal const string SakiConvertRawRgb16 = "SAKI | Convert RAW RGB16";
    internal const string Developing = "Developing: ";
    internal const string Processed = "Processed: ";
    internal const string Converted = "Converted: ";
    internal const string RawOriginalsKeptUnchanged = "\r\nRAW originals kept unchanged.";
    internal const string SakiConvert = "SAKI | Convert";
    internal const string Processing = "Processing: ";
    internal const string SourceFileNotFound = "Source file not found.";
    internal const string AnimatedOrMultiFrameSourceKept = "Animated or multi-frame source: kept unchanged to avoid losing frames.";
    internal const string ConvertedTo = "\r\nConverted to: ";
    internal const string BackupMoveFailedSourceWasNot = "\r\nBackup move failed; source was not deleted: ";
    internal const string TemporaryFileCleanupFailed = "\r\nTemporary file cleanup failed: ";
    internal const string OriginalsMovedToBackup = "\r\nOriginals moved to BACKUP: ";
    internal const string SkippedAlreadyTargetExtension = "\r\nSkipped (already target extension): ";
    internal const string Failed = "\r\nFailed: ";
    internal const string IncompleteWebpFile = "Incomplete WebP file.";
    internal const string InvalidWebpHeader = "Invalid WebP header.";
    internal const string AnimatedWebpIsNotSupportedOriginal = "Animated WebP is not supported; original kept unchanged.";
    internal const string WebpDecodingFailedCorruptOrUnsupported = "WebP decoding failed: corrupt or unsupported image.";
    internal const string LibwebpDllDoesNotExportThe = "libwebp.dll does not export the required WebP decoding function.";
    internal const string InvalidWebpBitmapStride = "Invalid WebP bitmap stride.";
    internal const string WebpEncodingFailed = "WebP encoding failed.";
    internal const string UnexpectedOutputFormatOrEmptyFile = "Unexpected output format or empty file.";
    internal const string OutputFormatOrDimensionsDoNot = "Output format or dimensions do not match.";
    internal const string OutputDecodingFailed = "Output decoding failed.";
    internal const string Close = "Close";

    // Output
    internal const string WicCodecUnavailable = "Windows cannot decode this image. For HEIC/HEIF or AVIF, install the appropriate HEIF, HEVC or AV1 image extensions from Microsoft Store. The original file is unchanged.";
    internal const string WicImageTooLarge = "Invalid image dimensions or image exceeds the 100 megapixel limit.";
    internal const string NoEncoderAvailableForThisExtension = "No encoder available for this extension.";
    internal const string AnimatedOrMultiFrameSourceOriginal = "Animated or multi-frame source: original kept unchanged.";

    // Absolute CINEMA!
    internal const string SakiRawExport = "SAKI | RAW export";
    internal const string RawOutputFormatOriginalsAreKept = "RAW output format (originals are kept unchanged):";
    internal const string Tiff16BitsChannelRgb = "TIFF - 16 bits/channel (RGB)";
    internal const string Png16BitsChannelRgb = "PNG - 16 bits/channel (RGB)";
    internal const string Jpeg8BitsChannelQuality95 = "JPEG - 8 bits/channel (quality 95)";
    internal const string NonRawPhotosKeepTheirUsual = "Non-RAW photos keep their usual output format.";
    internal const string Export = "Export";
    internal const string NoJpegEncoder = "JPEG encoder unavailable.";
    internal const string Editing = "Editing: ";
    internal const string Edited = "Edited: ";
    internal const string GpuAssisted = "\r\nGPU-assisted: ";
    internal const string CpuOnly = " | CPU only: ";
    internal const string LastSuccessfulRender = "\r\nLast successful render: ";
    internal const string NotProcessed = "\r\nNot processed: ";
    internal const string OriginalsKeptUnchangedNewFilesUse = "\r\nOriginals kept unchanged. New files use the _edited suffix.\r\nMetadata copy: ";
    internal const string RequestedSeeWarnings = "requested (see warnings)";
    internal const string Disabled = "disabled";

    // Resize
    internal const string ImageS = " image(s)";
    internal const string AiModel = "AI model:";
    internal const string RequiresRealEsrganAndItsModels = "Requires Real-ESRGAN and its models (Vulkan).\nAI outputs are new PNG files. Originals are kept.";
    internal const string Execute = "Execute";
    internal const string Resize = "Resize ";
    internal const string Mode = "Mode:";
    internal const string Percentage = "Percentage (%)";
    internal const string FixedWidthPx = "Fixed width (px)";
    internal const string FixedHeightPx = "Fixed height (px)";
    internal const string Value = "Value:";
    internal const string OriginalsAreMovedToBackupAfter = "Originals are moved to BACKUP after verification.";
    internal const string EnterAFinitePositiveSize = "Enter a finite positive size.";
    internal const string SakiResize = "SAKI | Resize";
    internal const string Saved = "\r\nSaved: ";
    internal const string BackupMoveFailed = "\r\nBackup move failed: ";
    internal const string Resized = "Resized: ";

    // Pixel Art
    internal const string PreviewUnavailable = "Preview unavailable";
    internal const string ConvertToPixelArt = "Convert to Pixel Art";
    internal const string RotatePixelArt = "Rotate Pixel Art";
    internal const string Custom = "Custom";
    internal const string LongestSidePx = "Longest side (px):";
    internal const string OutputScale = "Output scale:";
    internal const string Text1xNativeSize = "1x (native size)";
    internal const string ColorPalette = "Color palette:";
    internal const string OriginalColors = "Original colors";
    internal const string Text4Colors = "4 colors";
    internal const string Text8Colors = "8 colors";
    internal const string Text16Colors = "16 colors";
    internal const string Text32Colors = "32 colors";
    internal const string Text64Colors = "64 colors";
    internal const string Text128Colors = "128 colors";
    internal const string Text256Colors = "256 colors";
    internal const string None = "None";
    internal const string AngleDegrees = "Angle (degrees):";
    internal const string Rotation = "Rotation:";
    internal const string Conversion = "Conversion:";
    internal const string OriginalFirstSelectedImage = "Original (first selected image)";
    internal const string PixelArtPreview = "Pixel Art preview";
    internal const string NewPngFilesOriginalsAreKept = "New PNG files. Originals are kept.";
    internal const string PixelArtPreview2 = "Pixel Art preview - ";
    internal const string PositiveAnglesRotateClockwiseTransparentCanvas = "Positive angles rotate clockwise. Transparent canvas; originals are kept.";
    internal const string ScenicTry240320Px64 = "Scenic: try 240-320 px, 64-128 colors. Bayer dithering is optional. Originals are kept.";
    internal const string LinelessGeometryV3StrictGeometryRecommended = "Lineless Geometry V3: strict geometry. Recommended: 384 px, 128 colors, 3x, no dithering. Originals are kept.";
    internal const string LinelessReducesDarkStrokesAddsNo = "Lineless: reduces dark strokes, adds no outlines. Try 384-512 px, 128-256 colors. Originals are kept.";
    internal const string HardPixelEdgesBinaryTransparencyTry = "Hard pixel edges, binary transparency. Try 64-128 px, 32-64 colors, no dithering. Originals are kept.";
    internal const string Native = "Native: ";
    internal const string PixelArtPngFileSCreated = " Pixel Art PNG file(s) created. Originals kept.";
    internal const string OutputTooLargeChooseASmaller = "Output too large. Choose a smaller scale (max. 40 megapixels).";
    internal const string CrispSizeLimit = "Crisp conversion: source exceeds 40 megapixels or 32768 px per side. Resize the source first, or use Classic.";
    internal const string RotationSizeLimit = "RotSprite: maximum 262,144 source pixels for non-right-angle rotation. Use a smaller sprite or Nearest Neighbor.";

    // ASCII Art
    internal const string SakiCreateAsciiArt = "SAKI | Create ASCII Art - ";
    internal const string WidthCharacters = "Width (characters):";
    internal const string InvertBrightnessForDarkBackgrounds = "Invert brightness (for dark backgrounds)";
    internal const string BlackWhiteText = "Black & White (text)";
    internal const string ColorHtml = "Color (HTML)";
    internal const string BWTxtColorHtmlOpen = "B&W: .txt | Color: .html (open in browser). Originals kept.\n";
    internal const string UseAMonospacedFontEG = "Use a monospaced font (e.g. Consolas) to view the art.";
    internal const string AsciiArtFileSCreatedOriginals = " ASCII Art file(s) created. Originals kept.";

    // Files
    internal const string SakiRotate = "SAKI | Rotate";
    internal const string ChooseTransformation = "Choose transformation:";
    internal const string MirrorHorizontalLeftRight = "Mirror horizontal (left / right)";
    internal const string MirrorVerticalTopBottom = "Mirror vertical (top / bottom)";
    internal const string Text90Clockwise = "90° clockwise";
    internal const string Text270Clockwise = "270° clockwise";
    internal const string Apply = "Apply";
    internal const string Rotated = "Rotated: ";
    internal const string OriginalCopiesKeptInBackup = "\r\nOriginal copies kept in BACKUP.";
    internal const string Rename = "Rename ";
    internal const string Files = " files";
    internal const string NewBaseName = "New Base Name:";
    internal const string Photo = "Photo";
    internal const string RenameAll = "Rename All";
    internal const string Image = "Image";
    internal const string InvalidBaseName = "Invalid base name.";
    internal const string SakiRename = "SAKI | Rename";
    internal const string Renamed = "Renamed: ";
    internal const string AlreadyNamed = "\r\nAlready named: ";

    // Windows Explorer
    internal const string SakiUninstall = "SAKI | Uninstall";
    internal const string Uninstalled = "SAKI was removed from the current user account.";
    internal const string UninstallationIncompleteReviewTheDetailsBelow = "Uninstallation incomplete. Review the details below.";

    // Viewer
    internal const string ViewerSwissArmyKnifeForImages = "Viewer | Swiss Army Knife for Images";
    internal const string Loading = "Loading | ";
    internal const string ErrorLoading = "Error loading ";
    internal const string ViewerTitle = "View - [{0}/{1}] - {2} | I: Info";

    // Collage
    internal const string AutomaticGrid = "Automatic grid";
    internal const string CustomGrid = "Custom grid";
    internal const string HorizontalStrip = "Horizontal strip";
    internal const string VerticalStrip = "Vertical strip";
    internal const string FitKeepWholeImage = "Fit - keep whole image";
    internal const string FillCenterCrop = "Fill - center crop";
    internal const string White = "White";
    internal const string Black = "Black";
    internal const string Transparent = "Transparent";
    internal const string CustomColor = "Custom color";
    internal const string SaveCollage = "Save collage";
    internal const string Choose = "Choose...";
    internal const string SakiCreateCollage = "SAKI | Create Collage";
    internal const string ImagesInCollageOrder = "Images (in collage order)";
    internal const string Add = "Add...";
    internal const string Remove = "Remove";
    internal const string MoveUp = "Move up";
    internal const string MoveDown = "Move down";
    internal const string Layout = "Layout:";
    internal const string Columns = "Columns:";
    internal const string ImageFit = "Image fit:";
    internal const string WidthPx = "Width (px):";
    internal const string HeightPx = "Height (px):";
    internal const string GapPx = "Gap (px):";
    internal const string MarginPx = "Margin (px):";
    internal const string Background = "Background:";
    internal const string Format = "Format:";
    internal const string CollagePreview = "Collage preview";
    internal const string ImageFilter = "Images|*.jpg;*.jpeg;*.jfif;*.png;*.gif;*.bmp;*.webp;*.tif;*.tiff;*.heic;*.heif;*.avif|All files|*.*";
    internal const string ACollageCanContainUpTo = "A collage can contain up to 100 images. Additional images were not added.";
    internal const string AddAtLeastTwoImages = "Add at least two images.";
    internal const string MaximumOutput40Megapixels = "Maximum output: 40 megapixels.";
    internal const string ReduceSpacingOrIncreaseTheCanvas = "Reduce spacing or increase the canvas size.";
    internal const string CannotRead = "Cannot read ";
    internal const string RemoveOrReplaceIt = ". Remove or replace it. ";
    internal const string Images = " images | ";
    internal const string PxOriginalsKept = " px. Originals kept.";
    internal const string JpegUsesWhiteInsteadOfTransparency = " JPEG uses white instead of transparency.";
    internal const string JpegImageJpgJpeg = "JPEG image|*.jpg;*.jpeg";
    internal const string PngImagePng = "PNG image|*.png";
    internal const string ChooseAFilenameMatchingTheSelected = "Choose a filename matching the selected output format.";
    internal const string ThisFileAlreadyExistsChooseA = "This file already exists. Choose a new name.";
    internal const string JpegEncoderNotAvailable = "JPEG encoder not available.";
    internal const string CollageSavedOriginalImagesWereNot = "Collage saved. Original images were not modified.\n\n";
    internal const string CouldNotSaveCollage = "Could not save collage: ";
    internal const string TemporaryCollageFileCouldNotBe = "Temporary collage file could not be removed:\n";

    // PDF
    internal const string SakiPdfView = "SAKI - PDF View";
    internal const string EmptyPdf = "Empty PDF.";
    internal const string CouldNotOpenThePdfPdfium = "Could not open the PDF (PDFium error ";
    internal const string PdfHasNoPages = "PDF has no pages.";
    internal const string CouldNotReadThePage = "Could not read the page.";
    internal const string InvalidPageDimensions = "Invalid page dimensions.";
    internal const string IncompatibleBitmapStride = "Incompatible bitmap stride.";
    internal const string FailedToCreateThePdfiumBitmap = "Failed to create the PDFium bitmap.";
    internal const string PdfTitle = "PDF View - [{0}/{1}] - {2} | Zoom {3:0}%";

    // Real-ESRGAN
    internal const string UnsupportedScale = "Unsupported scale.";
    internal const string ToUseAiResizeInstallReal = "To use AI Resize, install Real-ESRGAN-ncnn-vulkan locally.\n\n";
    internal const string PlaceItsExeAndModelsFolder = "Place its EXE and 'models' folder in:\n";
    internal const string DownloadOfficialHttpsGithubComXinntao = "Download (official):\nhttps://github.com/xinntao/Real-ESRGAN-ncnn-vulkan/releases\n\n";
    internal const string MissingEngineOrModel = "Missing engine or model: ";
    internal const string AVulkanCapableGraphicsDriverIs = "A Vulkan-capable graphics driver is required. Original images were not changed.";
    internal const string PreparingAiUpscale = "Preparing AI upscale ";
    internal const string WaitingForTheRunningUpscaleTo = "Waiting for the running upscale to stop...";
    internal const string InputNotFound = "Input not found";
    internal const string CouldNotLaunchRealEsrgan = "Could not launch Real-ESRGAN.";
    internal const string RealEsrganExitCode = "Real-ESRGAN exit code: ";
    internal const string AiToolDidNotProduceA = "AI tool did not produce a valid output file.";
    internal const string Processing2 = "Processing...";
    internal const string ImageSSavedAsNewPng = " image(s) saved as new PNG files (originals kept).";
    internal const string OperationCancelled = "\n\nOperation cancelled.";
    internal const string Failed2 = "\n\nFailed: ";

    #endregion

    #region Absolute CINEMA

    // Processing
    internal const string GpuDisabledByUser = "GPU disabled by user";
    internal const string CpuImageOutsideGpuSizePolicy = "CPU: image outside GPU size policy";
    internal const string CpuHardHueRangeBoundaries = "CPU: hard hue-range boundaries";
    internal const string CpuFallback = "CPU fallback: ";
    internal const string CpuFallbackGpuColorCheckExceeded = "CPU fallback: GPU color check exceeded tolerance";
    internal const string NullHandle = ": null handle";
    internal const string GpuNameSize = "GPU name size";
    internal const string GpuName = "GPU name";
    internal const string CreateContext = "Create context";
    internal const string CreateQueue = "Create queue";
    internal const string CreateProgram = "Create program";
    internal const string OpenclBuild = "OpenCL build ";
    internal const string CreateKernel = "Create kernel";
    internal const string FindOpenclPlatforms = "Find OpenCL platforms";
    internal const string ReadOpenclPlatforms = "Read OpenCL platforms";
    internal const string NoCompatibleOpenclGpu = "No compatible OpenCL GPU";
    internal const string CreateGpuBuffer = "Create GPU buffer";
    internal const string BindGpuBuffer = "Bind GPU buffer";
    internal const string SetGpuOffset = "Set GPU offset";
    internal const string RunGpuKernel = "Run GPU kernel";
    internal const string ReadGpuResult = "Read GPU result";

    // Absolute CINEMA!
    internal const string NoneOriginal = "None / Original";
    internal const string ShowOriginals = "Show originals";
    internal const string SaveXmpOnExport = "Save XMP on export";
    internal const string SaveXmp = "Save XMP";
    internal const string LoadXmp = "Load XMP";
    internal const string KeepMetadata = "Keep metadata (incl. GPS)";
    internal const string Copy = "Copy";
    internal const string Paste = "Paste";
    internal const string ApplyToSelected = "Apply to selected";
    internal const string ApplyToAll = "Apply to all";
    internal const string SelectAll = "Select all";
    internal const string Export2 = "Export...";
    internal const string MultiSelect = "Multi-select";
    internal const string SelectPhoto = "Select photo ";
    internal const string CopyEffect = "Copy effect";
    internal const string PasteGlobalAdjustmentsFrom = "Paste global adjustments from ";
    internal const string AdjustmentsCopied = "Adjustments copied";
    internal const string PasteEffect = "Paste effect";
    internal const string OneUpdated = "1 updated";
    internal const string PasteToSelectedCount = "Paste to selected (";
    internal const string Images2 = " images";
    internal const string SelectEveryPhotoAcrossAllPages = "Select every photo across all pages (Ctrl+A)";
    internal const string CopyGlobalAdjustmentsFromTheActive = "Copy global adjustments from the active photo (Ctrl+Shift+C)";
    internal const string PasteCopiedGlobalAdjustmentsToThe = "Paste copied global adjustments to the selection (Ctrl+Shift+V)";
    internal const string MatchSelectedPhotosToTheActive = "Match selected photos to the active photo. Local edits and crops stay individual.";
    internal const string MatchAllPagesToTheActive = "Match all pages to the active photo. Local edits and crops stay individual.";
    internal const string SelectedSuffix = " selected";
    internal const string ClickForOnePhotoCtrlClick = "Click for one photo. Ctrl+click adds or removes photos. Shift+click selects a range. Double-click to enlarge.";
    internal const string Updated = " updated";
    internal const string ExportSelected = "Export selected";
    internal const string ExportAll = "Export all";
    internal const string ExportSelected2 = "Export selected (";
    internal const string ExportAll2 = "Export all (";

    // Controls
    internal const string CopySupportedDescriptiveAndCaptureMetadata = "Copy supported descriptive and capture metadata, including GPS, to new exports using ExifTool. Uncheck to skip copying. Originals are kept.";
    internal const string ResetSelected = "Reset selected";
    internal const string ColorizeTheSelectedPhotographOtherPhotographs = "Colorize the selected photograph. Other photographs keep their own settings.";
    internal const string ExportEachPhotoWithItsOwn = "Export each photo with its own adjustments. Originals are kept.";
    internal const string SaveEachSelectedPhotoToIts = "Save each selected photo to its own .saki.xmp (Ctrl+S).";
    internal const string RestoreTheActivePhotoOnlyCtrl = "Restore the active photo only (Ctrl+O).";
    internal const string AlsoSaveEditableXmpRecipesBefore = "Also save editable XMP recipes before export. Original photographs are not changed.";
    internal const string CheckPhotosAcrossPagesClickTo = "Check photos across pages. Click to add or remove. Shift+click for a range.";
    internal const string LowprofileTip = "LowProfile - review all photos for duplicate or similar frames, exposure, brightness and framing";
    internal const string LensCorrectionManualSelectedPhotos = "Lens Correction (manual, selected photos)";
    internal const string RedEyeRemovalSelectedPhoto = "Red Eye Removal (selected photo)";
    internal const string AdjustmentBrushKActivePhotoOnly = "Adjustment Brush (K) - active photo only";
    internal const string ColorGradingShadowsMidtonesAndHighlights = "Color Grading - shadows, midtones and highlights";
    internal const string ClippingWarningJRedHighlightsBlue = "Clipping Warning (J) - red highlights, blue shadows. Preview only.";
    internal const string WhiteBalanceEyedropperSelectedPhoto = "White balance eyedropper (selected photo)";
    internal const string LateralChromaticAberrationCorrectionSelectedPhoto = "Lateral chromatic aberration correction (selected photo)";
    internal const string SpotRemovalFeatheredCloningSelectedPhoto = "Spot Removal · Heal / Clone · Active photo";
    internal const string RadialAndGraduatedLocalAdjustmentsSelected = "Radial and graduated local adjustments (selected photo)";
    internal const string UndoLastEditingStepCtrlZ = "Undo last editing step (Ctrl+Z)";
    internal const string RedoEditingStepCtrlY = "Redo editing step (Ctrl+Y)";
    internal const string CropTheSelectedPhotographC = "Crop the selected photograph (C).";
    internal const string CorrectTheSelectedPhotographSHorizon = "Correct the selected photograph's horizon (H).";
    internal const string CompareTheOriginalAndEditedPreview = "Compare the original and edited preview. Drag the vertical line. B toggles comparison.";
    internal const string RawBaseDevelopmentForSelectedPhotos = "RAW base development for selected photos. Neutral preserves the previous SAKI rendering.";
    internal const string ShowTheCameraSEmbeddedJpeg = "Show the camera's embedded JPEG for reference only. Never used for editing or export.";
    internal const string CameraPreviewEmbeddedJpeg = "Camera Preview (embedded JPEG) | ";
    internal const string Controls = "Controls";
    internal const string UseOpenclGpuWhenAvailableUncheck = "Use OpenCL GPU when available; uncheck for CPU multicore only.";
    internal const string Reset = "Reset";
    internal const string ClickDragPointsRightClickTo = "Click / drag points. Right-click to remove.";
    internal const string AdaptiveLocalExposureCorrectionProtectsDeep = "Adaptive local exposure correction. Protects deep blacks and bright regions; no detail synthesis.";
    internal const string AdvancedAdjustments = "Advanced adjustments";
    internal const string WhiteBalanceTintGreenToMagenta = "White balance tint: green (-) to magenta (+).";
    internal const string SingleImageHdrLookTonalCompression = "Single-image HDR look: tonal compression and local detail. Not true HDR capture.";
    internal const string AdaptiveMultiscaleLuminanceDetailWaterFoliage = "Adaptive multiscale luminance detail: water, foliage, clouds and night skies. Does not synthesize missing detail.";
    internal const string LuminanceSharpeningPreservesAlphaFullResolution = "Luminance sharpening; preserves alpha. Full-resolution output uses the native pixel grid.";

    // Preview
    internal const string LoadingPreviews = "Loading previews...";
    internal const string Select = "Select ";
    internal const string RawUsesFloat32CpuMulticoreOpencl = "RAW uses Float32 CPU multicore; OpenCL is available for conventional images.";
    internal const string CpuOnly2 = "CPU only";
    internal const string EditColorization = "Edit Colorization";
    internal const string ActiveCtrlClickToAddShift = " (active) | Ctrl+click to add, Shift+click for a range.";
    internal const string RawBasePreview = "RAW base preview: ";
    internal const string PreviewError = "Preview error: ";
    internal const string GpuActive = "GPU active";
    internal const string SmallPreviewsMayUseCpuUncheck = ". Small previews may use CPU; uncheck to disable GPU.";
    internal const string OpenClRawNote = "RAW uses Float32 CPU multicore; OpenCL remains available for conventional images.";
    internal const string HistogramError = "Histogram error: ";

    // Actions
    internal const string SelectAReadablePreviewImageFirst = "Select a readable preview image first.";
    internal const string LutLibrary = "LUT library: ";
    internal const string SaveIndividualAdjustmentsFor = "Save individual adjustments for ";
    internal const string SelectedPhotosExistingSakiRecipesFor = " selected photos? Existing SAKI recipes for those photos will be replaced.";
    internal const string SakiSaveXmp = "SAKI | Save XMP";
    internal const string Saving = "Saving: ";
    internal const string SavedAdjustmentRecipes = "Saved adjustment recipes: ";
    internal const string OriginalPhotosWereNotModified = ". Original photos were not modified.";
    internal const string RestoreTheSavedXmpAdjustments = "Restore the saved XMP adjustments?";
    internal const string RestoreTheSelectedPhotoSXmp = "Restore the selected photo's XMP adjustments?";
    internal const string OnlyTheActivePhotoWillChange = " Only the active photo will change.";
    internal const string SakiLoadXmp = "SAKI | Load XMP";

    // Geometry
    internal const string Free = "Free";
    internal const string DragHandlesToResizeDragInside = "Drag handles to resize; drag inside to move. Shift+drag starts a new crop.";

    // Split
    internal const string AbsoluteCinemaPhotoPreview = "Absolute CINEMA! | Photo preview";
    internal const string LoadingPreview = "Loading preview...";
    internal const string EscClickClose = "  |  Esc / Click: close";

    // Presets
    internal const string ImportCube = "Import .cube...";
    internal const string RefreshLuts = "Refresh LUTs";
    internal const string GetMoreLuts = "Get more LUTs";
    internal const string Credits = "Credits";
    internal const string FilmGrainTip = "Film grain profile, not camera sensitivity. Set Film grain above zero to see the effect.";
    internal const string Filters = " filters";
    internal const string NoLutsFound = "No LUTs found";
    internal const string LoadingPreviews2 = " | Loading previews: ";
    internal const string Selected = "Selected: ";
    internal const string OkToConfirm = " | OK to confirm";
    internal const string AllCategories = "All categories";
    internal const string PlaceLutsCreditsTxtInThe = "Place luts_credits.txt in the SAKI_LUTS folder.";
    internal const string CouldNotOpenLutCredits = "Could not open LUT credits: ";
    internal const string CouldNotOpenCubelut = "Could not open CubeLUT: ";
    internal const string ImportColorLookupTables = "Import color lookup tables";
    internal const string SakiImportLuts = "SAKI | Import LUTs";
    internal const string Importing = "Importing: ";
    internal const string SakiLutImport = "SAKI | LUT import";
    internal const string SomeLutsCouldNotBeLoaded = "Some LUTs could not be loaded.";
    internal const string Uncategorized = "Uncategorized";
    internal const string InvalidLutNumber = "Invalid LUT number: ";
    internal const string LutExceeds128Mb = "LUT exceeds 128 MB.";
    internal const string CombinedOrDuplicateLutSizesAre = "Combined or duplicate LUT sizes are not supported.";
    internal const string UnsupportedLutSize = "Unsupported LUT size.";
    internal const string InvalidLutDomain = "Invalid LUT domain.";
    internal const string InvalidLutInputRange = "Invalid LUT input range.";
    internal const string UnexpectedLutData = "Unexpected LUT data: ";
    internal const string IncompleteLutTable = "Incomplete LUT table.";
    internal const string LutDomainMaximumMustExceedMinimum = "LUT domain maximum must exceed minimum.";

    // Smart Colorization
    internal const string SourceChangedSinceColorizationResetThe = "Source changed since colorization. Reset the adjustments and reopen the photograph.";
    internal const string PaintAtLeastOneColorOn = "Paint at least one color on a visible region.";
    internal const string ChooseColor = "Choose color...";
    internal const string ApplyToPhoto = "Apply to photo";
    internal const string CancelProcessing = "Cancel processing";
    internal const string MarkDifferentRegionsWithTheirIntended = "Mark different regions with their intended colors, then click Colorize.";
    internal const string ColorizationRestoredRefineTheMarksOr = "Colorization restored. Refine the marks or apply to the photograph.";
    internal const string RemoveColorization = "Remove colorization";
    internal const string PaintShortStrokesOnSkinSky = "Paint short strokes on skin, sky, clothes, vegetation and other regions.";
    internal const string EraserActive = "Eraser active";
    internal const string Marks = "Marks";
    internal const string ColorizationResult = "Result";
    internal const string FitImage = "Fit image";
    internal const string WheelZoomRightDragPan = "Wheel: zoom | Right drag: pan";
    internal const string Color = "Color ";
    internal const string GenerateANewPreviewFirst = "Generate a new preview first.";
    internal const string RemoveAllColorMarks = "Remove all color marks?";
    internal const string MarksOrSettingsChangedGenerateA = "Marks or settings changed. Generate a new preview.";
    internal const string Cancelling = "Cancelling...";
    internal const string PaintAtLeastOneColorOn2 = "Paint at least one color on the photograph.";
    internal const string OptimizingColorPropagation = "Optimizing color propagation...";
    internal const string Cancelled = "Cancelled.";
    internal const string Error = "Error: ";
    internal const string PreviewReadyAddMarksToRefine = "Preview ready. Add marks to refine, or apply to the photograph.";

    // RAW
    internal const string RawRequiresTheX64BuildOf = "RAW requires the x64 build of SAKI.";
    internal const string RawLibraryMissing = "RAW requires libraw.dll (x64) next to SAKI.exe.";
    internal const string RawLibraryLoadError = "Cannot load libraw.dll x64 or one of its dependencies.";
    internal const string LibrawInitializationFailed = "LibRaw initialization failed.";
    internal const string NoSupportedEmbeddedJpegPreviewIs = "No supported embedded JPEG preview is available.";
    internal const string InvalidEmbeddedJpegSize = "Invalid embedded JPEG size.";
    internal const string EmbeddedPreviewIsNotJpeg = "Embedded preview is not JPEG.";
    internal const string ThisLibrawBuildDoesNotExpose = "This LibRaw build does not expose the embedded preview API.";
    internal const string LibrawReturnedNoImage = "LibRaw returned no image.";
    internal const string IncompatibleLibrawCApiUseA = "Incompatible LibRaw C API. Use a recent official x64 build.";
    internal const string LibrawDidNotReturnASupported = "LibRaw did not return a supported 16-bit RGB bitmap.";
    internal const string RawExceedsThe100MpMemory = "RAW exceeds the 100 MP memory safety limit.";
    internal const string RawOutputFormatUnavailable = "RAW output format unavailable.";
    internal const string Png16ValidationFailed = "PNG16 validation failed.";
    internal const string Png16MissingIend = "PNG16 missing IEND.";
    internal const string MetadataWriteChangedTheRawExport = "Metadata write changed the RAW export pixel data or RGB16 layout.";
    internal const string PngSignatureInvalid = "PNG signature invalid.";
    internal const string PngChunkOutsideFile = "PNG chunk outside file.";
    internal const string InvalidPngIhdrLength = "Invalid PNG IHDR length.";
    internal const string PngIsNotRgb16 = "PNG is not RGB16.";
    internal const string IncompleteRgb16Png = "Incomplete RGB16 PNG.";
    internal const string Rgb16TiffByteOrderChanged = "RGB16 TIFF byte order changed.";
    internal const string TiffIfdOutsideFile = "TIFF IFD outside file.";
    internal const string TiffRgb16PixelLayoutChanged = "TIFF RGB16 pixel layout changed.";
    internal const string TiffIsNotRgb16 = "TIFF is not RGB16.";
    internal const string Tiff16HeaderValidationFailed = "TIFF16 header validation failed.";
    internal const string Tiff16TagsValidationFailed = "TIFF16 tags validation failed.";
    internal const string Tiff16BitDepthValidationFailed = "TIFF16 bit depth validation failed.";

    // Metadata
    internal const string CopyAll = "Copy all";
    internal const string SakiClipboard = "SAKI | Clipboard";
    internal const string ReadingMetadata = "Reading metadata...";
    internal const string MetadataReadError = "Metadata could not be read: ";
    internal const string MetadataWindowClosed = "Metadata window closed: ";
    internal const string FileSize = "File size: ";
    internal const string Modified = "Modified: ";
    internal const string NoDescription = "(no description)";
    internal const string XmpPropertyReadError = "XMP property read error: ";
    internal const string Warning = "Warning: ";
    internal const string EmbeddedMetadataCouldNotBeRead = "Embedded metadata could not be read: ";
    internal const string ExternalXmpSidecarReadOnly = "External XMP sidecar (read only)";
    internal const string AdditionalSidecarContentOmitted = "[Additional sidecar content omitted]";
    internal const string SidecarReadError = "Sidecar read error: ";
    internal const string EditMetadata = "Edit metadata";
    internal const string ImageMetadataExifIptcXmp = "Image metadata (EXIF / IPTC / XMP)";
    internal const string SelectAnImage = "Select an image.";

    // ExifTool
    internal const string MetadataPreservationSkippedExiftoolIsNot = "Metadata preservation skipped: ExifTool is not installed. Images are still exported.";
    internal const string MetadataPreservationUnavailableFor = ": metadata preservation unavailable for ";
    internal const string MetadataSuffix = " | metadata: ";
    internal const string ExiftoolOutputIsEmpty = "ExifTool output is empty.";
    internal const string PreviousExportTemporaryCleanup = "Previous export temporary cleanup: ";
    internal const string MetadataPreservationFailedOriginalRenderedExport = " | metadata preservation failed; original rendered export retained: ";
    internal const string MetadataTemporaryCleanup = "Metadata temporary cleanup: ";
    internal const string InstallExiftoolExiftoolExeWithIts = "Install ExifTool/exiftool.exe with its exiftool_files folder to enable editing.";
    internal const string SakiEditMetadata = "SAKI | Edit Metadata";
    internal const string RawPreservedChangesAreStoredIn = "RAW preserved. Changes are stored in ";
    internal const string ChangesModifyThisFileExiftoolKeeps = "Changes modify this file; ExifTool keeps its original backup.";
    internal const string CheckOnlyTheFieldsToChange = "Check only the fields to change. Checked empty values remove the field.";
    internal const string Save = "Save";
    internal const string UseSingleLineValues = "Use single-line values.";
    internal const string RatingMustBe0To5 = "Rating must be 0 to 5.";
    internal const string WriteTheSelectedFields = "Write the selected fields?";
    internal const string SavingMetadata = "Saving metadata...";
    internal const string MetadataWriteFailedReviewTheFile = "Metadata write failed. Review the file and backup before retrying.";
    internal const string SourceImageNotFound = "Source image not found.";
    internal const string ExiftoolArgumentsCannotContainLineBreaks = "ExifTool arguments cannot contain line breaks or NUL characters.";
    internal const string ExiftoolCouldNotStart = "ExifTool could not start.";
    internal const string ExiftoolTimedOutInspectTheOriginal = "ExifTool timed out; inspect the original and backup before retrying.";
    internal const string ExiftoolCommunicationDidNotFinishInspect = "ExifTool communication did not finish. Inspect the file and backup before retrying.";
    internal const string ExiftoolCommunicationFailed = "ExifTool communication failed. ";
    internal const string ExiftoolExitCode = "ExifTool exit code: ";
    internal const string ExpectedMetadataOutputWasNotCreated = "Expected metadata output was not created: ";
    internal const string ExiftoolReturnedNoConfirmationCheckThe = "ExifTool returned no confirmation. Check the file before retrying.";
    internal const string ExiftoolDidNotExitAfterTermination = "ExifTool did not exit after termination.";
    internal const string ExiftoolFailedAndItsProcessCould = "ExifTool failed and its process could not be stopped. ";
    internal const string InspectTheOriginalAndBackupBefore = "Inspect the original and backup before retrying.";

    // Retouch
    internal const string ClickANeutralGrayOrWhite = "Click a neutral gray or white area. Avoid clipped highlights and dark shadows.";
    internal const string ShowGuides = "Show guides";
    internal const string ResetThisTool = "Reset this tool";
    internal const string PreviewBeforeLensCorrectionCropStraighten = "Preview before Lens Correction, Perspective, Crop and Straighten. Edits affect the active photo only.";
    internal const string DragToPaintRightDragTo = "Drag to paint. Right-drag to erase. Wheel to zoom. Tone controls affect the painted area.";
    internal const string MaskLimitReachedUndoAStroke = "Mask limit reached. Undo a stroke to continue.";
    internal const string Strokes = "Strokes: ";
    internal const string RightDragToEraseCtrlZ = ". Right-drag to erase. Ctrl+Z / Ctrl+Y to undo or redo.";
    internal const string AlignRedAndBlueWithGreen = "Align red and blue with green. Adjust scale to reduce lateral color fringes.";
    internal const string QuadTool = "Perspective (P) · Four corners · Active photo by default";
    internal const string QuadActive = "Active photo only";
    internal const string QuadHint = "Drag the four corners to outline a flat surface. Preview fills the original frame with the marked area, before Crop and Straighten.";
    internal const string QuadPreview = "Live Preview";
    internal const string QuadGrid = "Grid";
    internal const string BlurTool = "Lens Blur (L) · Camera, Subject, Magic Wand";
    internal const string MasksTool = "Masks (M) · Radial, Linear, Adjustment Brush (K) and Sky Mask (S)";
    internal const string MasksTitle = "Masks · Local adjustments";
    internal const string ShowMaskOverlay = "Show Mask (O)";
    internal const string InvertMask = "Invert mask";
    internal const string NewMaskAction = "New mask";
    internal const string UndoPaint = "Undo stroke";
    internal const string RedoPaint = "Redo stroke";
    internal const string SkyHint = "Refine the sky with Paint or Erase. W switches to Magic Wand. O toggles Show Mask.";
    internal const string SkySensitivity = "Sensitivity (%)";
    internal const string BlurFocusHint = "Drag to position the focus. Set the F-Stop for bokeh. Press O to hide the mask.";
    internal const string BlurSkyHint = "Refine the sky with Magic Wand or the brush. Adjust the F-Stop for bokeh.";
    internal const string BlurPaintHint = "Paint to add blur. Right-drag to protect details. Set the F-Stop to control the blur.";
    internal const string PaintHint = "Paint adds to the mask. Right-drag to erase.";
    internal const string EraseHint = "Erase removes parts of the mask. Use Paint to add them back.";
    internal const string SetFocus = "Set Focus";
    internal const string FocusRadius = "Focus radius (%)";
    internal const string ClearPick = "Clear";
    internal const string WandTolerance = "Tolerance (%)";
    internal const string WandContiguous = "Contiguous";
    internal const string SubjectHint = "Click the subject to keep it sharp. Right-click the background. O shows the blur mask.";
    internal const string PickHint = "Click to add a color. Right-click to subtract. W switches to the brush. O shows the mask.";
    internal const string PickLimit = "Selection limit reached. Undo a sample or clear the selection.";
    internal const string BlurAmount = "Amount (%)";
    internal const string SubjectMeters = "Focus distance (m)";
    internal const string BackgroundMeters = "Background (m)";
    internal const string RoundIris = "Bokeh · Round";
    internal const string HealHint = "Click or paint over the blemish. Heal samples nearby texture. Shift starts a new repair.";
    internal const string SpotSampleHint = "1. Start on clean texture. 2. Drag to the blemish and release. Heal matches the surrounding light.";
    internal const string SpotCloneHint = "1. Start on the source. 2. Drag to the target and release to copy the pixels.";
    internal const string SpotAwaitTarget = "Source set. Click the area to repair. Right-click to cancel.";
    internal const string SpotAddedDragHandlesToMove = "Drag anywhere inside either circle. Shift starts a new repair. H toggles guides.";
    internal const string SpotSource = "Source";
    internal const string SpotTarget = "Target";
    internal const string ZoomPanHint = "Drag to pan while zoomed in, or hold the middle mouse button.";
    internal const string ClickThePupilWheelToZoom = "Click the pupil. Wheel to zoom; drag the center to reposition. Adjust radius to cover only the pupil.";
    internal const string DragFromCenterStartToEnd = "Drag from center / start to end, or click both. Drag existing handles to move them.";
    internal const string RemoveSelected = "Remove selected";
    internal const string NeutralSampleAppliedClickAgainTo = "Neutral sample applied. Click again to replace it.";
    internal const string SampleTooDarkOrClippedChoose = "Sample too dark or clipped. Choose another neutral point.";
    internal const string WhiteBalanceFailed = "White balance failed: ";
    internal const string NowClickTheMaskEndRadius = "Now click the mask end / radius.";
    internal const string ChooseTwoDistinctPoints = "Choose two distinct points.";
    internal const string MaskAddedDragHandlesToMove = "Mask added. Drag handles to move it, or add another.";

    // LUTs
    internal const string StoredLutHasChanged = "Stored LUT has changed: ";
    internal const string LutChangedWhileLoading = "LUT changed while loading.";
    internal const string Maximum128LoadedLutsPerEditor = "Maximum 128 loaded LUTs per editor session.";
    internal const string LoadedLutMemoryLimitReached128 = "Loaded LUT memory limit reached (128 MiB).";
    internal const string LutLookup = "LUT lookup: ";
    internal const string LutChangedWhileImporting = "LUT changed while importing.";
    internal const string InvalidStoredLutIdentifier = "Invalid stored LUT identifier.";
    internal const string MissingLutInSakiLuts = "Missing LUT in SAKI_LUTS: ";
    internal const string SakiLutLibrary = "SAKI | LUT library";
    internal const string ScanningSakiLuts = "Scanning SAKI_LUTS...";
    internal const string Loading2 = "Loading: ";
    internal const string Maximum128LutsLoadedRemainingFiles = "Maximum 128 LUTs loaded; remaining files were kept on disk.";
    internal const string LutLibraryUpdated = "LUT library updated.";
    internal const string SomeStoredLutsWereNotLoaded = "Some stored LUTs were not loaded.";

    // XMP
    internal const string InvalidXmp = "Invalid or unsupported SAKI XMP recipe.";
    internal const string SourcePhotographNotFound = "Source photograph not found.";
    internal const string SakiRecipeIsTooLarge = "SAKI recipe is too large.";
    internal const string ImportTheSelectedLutIntoSaki = "Import the selected LUT into SAKI_LUTS before saving.";
    internal const string UnknownSavedPreset = "Unknown saved preset: ";
    internal const string SourceHasChangedSinceTheColorization = "Source has changed since the colorization was saved.";

    // Lens Correction
    internal const string LensBatchCaption = "";
    internal const string ShowOriginal = "Show original";
    internal const string OfCount = " of ";
    internal const string PhotosSelected = " photos selected";
    internal const string ApplyCount = "Apply (";

    // LowProfile
    internal const string AlreadyInLowprofile = "Already in Lowprofile.";
    internal const string FileChangedDuringReview = "File changed during review.";
    internal const string VeryDark = "Very dark";
    internal const string VeryBright = "Very bright";
    internal const string ComparingPhotos = "Comparing photos...";
    internal const string NoFreeDestinationName = "No free destination name.";
    internal const string RejectedOnly = "Only rejected photos may move.";
    internal const string SourceChangedMissingOrProtectedScan = "Source changed, missing or protected. Scan again.";
    internal const string ReferencePhotoChangedOrMissingScan = "Reference photo changed or missing. Scan again.";
    internal const string LowprofileIsALinkMoveSkipped = "Lowprofile is a link. Move skipped.";
    internal const string LinkedXmpMoveSkipped = "Linked XMP. Move skipped.";
    internal const string PhotoChangedWhileMoving = "Photo changed while moving.";
    internal const string RestoreXmpManuallyFrom = " | Restore XMP manually from ";
    internal const string Review = "Review";
    internal const string Keep = "Keep";
    internal const string MoveRejected = "Move rejected";
    internal const string RejectSuggested = "Reject suggested";
    internal const string ClearChecks = "Clear checks";
    internal const string Reject = "Reject";
    internal const string Reason = "Reason";
    internal const string SourceFolder = "Source folder";
    internal const string ReadingOriginals = "Reading originals...";
    internal const string Closing = "Closing...";
    internal const string MovedToLowprofile = "Rejected photos moved to Lowprofile: ";
    internal const string Reviewing = "Reviewing: ";
    internal const string Moving = "Moving: ";
    internal const string SkippedFiles = "Skipped files: ";
    internal const string NoCandidatesFoundInTheReadable = "No candidates found in the readable photos.";
    internal const string ExactDuplicate = "Exact duplicate";
    internal const string SimilarFrame = "Similar frame";
    internal const string RejectedSuffix = " rejected / ";
    internal const string ReviewNote = " candidates. Check Reject to move originals to Lowprofile. Unchecked files stay in place.";
    internal const string MoveRejectedCount = "Move rejected (";
    internal const string ReviewTitle = "Review  ·  ";
    internal const string KeepTitle = "Keep  ·  ";
    internal const string Move = "Move ";
    internal const string ConfirmMove = " rejected original file(s) and their associated XMP files into Lowprofile inside each source folder?\r\n\r\n";
    internal const string UnsavedWarning = "Moved photos leave this batch, including any unsaved edits on those photos. Existing files will not be overwritten.";

    #endregion
}
