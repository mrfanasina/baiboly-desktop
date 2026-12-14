using System.IO.Compression;
using System.Text;
using Avalonia.Platform;
using BaibolyDesktop.Models;

namespace BaibolyDesktop.Services;

/// <summary>
/// Écrit un vrai fichier .pptx (Open XML) sans dépendance externe : une
/// diapositive 16:9 par diapositive de projection, avec la même police, la
/// même taille, les mêmes couleurs et le même fond (couleur ou image) que
/// l'écran 2. Le texte est centré et PowerPoint peut le réduire
/// automatiquement (normAutofit) si la diapositive est très remplie.
/// </summary>
public static class PptxWriter
{
    private const long SlideWidth = 12192000;  // 13,333 in (16:9)
    private const long SlideHeight = 6858000;  // 7,5 in
    private const string ImagePrefix = "avares://BaibolyDesktop/images/";

    private const string NsA = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private const string NsR = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string NsP = "http://schemas.openxmlformats.org/presentationml/2006/main";

    private sealed record Media(string FileName, string Name, byte[] Bytes);

    public static void Write(string path, IReadOnlyList<ProjectionSlide> slides, ProjectionStyle style)
    {
        if (slides.Count == 0) throw new InvalidOperationException("Aucune diapositive à écrire.");

        var folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(folder)) Directory.CreateDirectory(folder);
        if (File.Exists(path)) File.Delete(path);

        // Une seule copie de chaque image, même si plusieurs diapositives la partagent.
        var media = new List<Media>();
        var mediaByFile = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var slide in slides)
        {
            var file = style.EffectiveImage(slide);
            if (string.IsNullOrWhiteSpace(file) || mediaByFile.ContainsKey(file)) continue;
            try
            {
                var extension = Path.GetExtension(file);
                if (string.IsNullOrWhiteSpace(extension)) extension = ".jpg";
                var index = media.Count + 1;
                mediaByFile[file] = index;
                media.Add(new Media(file, $"image{index}{extension}", LoadImage(file)));
            }
            catch
            {
                // Image introuvable : on garde le fond uni, le PowerPoint sort quand même.
                mediaByFile[file] = 0;
            }
        }

        using var stream = File.Create(path);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);

        Add(zip, "[Content_Types].xml", ContentTypes(slides.Count, media));
        Add(zip, "_rels/.rels", RootRels());
        Add(zip, "docProps/core.xml", CoreProps(slides));
        Add(zip, "docProps/app.xml", AppProps(slides.Count));
        Add(zip, "ppt/presentation.xml", Presentation(slides.Count));
        Add(zip, "ppt/_rels/presentation.xml.rels", PresentationRels(slides.Count));
        Add(zip, "ppt/theme/theme1.xml", Theme(style.FontFamily));
        Add(zip, "ppt/slideMasters/slideMaster1.xml", SlideMaster());
        Add(zip, "ppt/slideMasters/_rels/slideMaster1.xml.rels", SlideMasterRels());
        Add(zip, "ppt/slideLayouts/slideLayout1.xml", SlideLayout());
        Add(zip, "ppt/slideLayouts/_rels/slideLayout1.xml.rels", SlideLayoutRels());

        for (var index = 0; index < slides.Count; index++)
        {
            var number = index + 1;
            var imageName = "";
            var image = style.EffectiveImage(slides[index]);
            if (!string.IsNullOrWhiteSpace(image) &&
                mediaByFile.TryGetValue(image, out var mediaIndex) &&
                mediaIndex > 0)
            {
                imageName = media[mediaIndex - 1].Name;
            }

            Add(zip, $"ppt/slides/slide{number}.xml",
                SlideXml(slides[index], style, number, imageName.Length > 0 ? 2 : 0));
            Add(zip, $"ppt/slides/_rels/slide{number}.xml.rels", SlideRels(imageName));
        }

        foreach (var item in media)
            AddBytes(zip, $"ppt/media/{item.Name}", item.Bytes);
    }

    // =====================================================
    // CONTENU DES DIAPOSITIVES
    // =====================================================

    private static string SlideXml(
        ProjectionSlide slide, ProjectionStyle style, int number, int imageRelation)
    {
        var background = Color(style.EffectiveBackground(slide), "FFFFFF");
        var textColor = Color(style.EffectiveColor(slide), "1F1F1F");
        var titleColor = Color(style.TitleColor, textColor);
        var font = Escape(style.EffectiveFont(slide));
        var bodySize = Hundredths(style.EffectiveSize(slide));
        var referenceSize = Hundredths(Math.Max(14, style.TitleSize * 0.9));
        var bold = style.EffectiveBold(slide);

        // Une diapositive de section (séparateur) montre un grand titre seul.
        var isSection = slide.IsTitleOnly;
        if (isSection)
        {
            bodySize = Hundredths(Math.Max(style.EffectiveSize(slide), style.TitleSize * 2));
            textColor = titleColor;
        }

        // En-tête : référence + sous-titre ("FFPM 49 · Andininy 2").
        var header = slide.Reference;
        if (!string.IsNullOrWhiteSpace(slide.Title))
        {
            header = string.IsNullOrWhiteSpace(header)
                ? slide.Title
                : $"{header} · {slide.Title}";
        }
        var showReference = style.ShowReference &&
                            !string.IsNullOrWhiteSpace(header) &&
                            !slide.IsTitleOnly;

        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        builder.Append($"<p:sld xmlns:a=\"{NsA}\" xmlns:r=\"{NsR}\" xmlns:p=\"{NsP}\">");

        // Fond : image plein cadre (comme le PowerPoint de référence) ou couleur unie.
        builder.Append("<p:cSld><p:bg><p:bgPr>");
        if (imageRelation > 0)
        {
            builder.Append("<a:blipFill rotWithShape=\"0\"><a:blip r:embed=\"rId")
                .Append(imageRelation)
                .Append("\"/><a:stretch><a:fillRect/></a:stretch></a:blipFill>");
        }
        else
        {
            builder.Append("<a:solidFill><a:srgbClr val=\"").Append(background)
                .Append("\"/></a:solidFill>");
        }
        builder.Append("<a:effectLst/></p:bgPr></p:bg><p:spTree>");
        builder.Append("<p:nvGrpSpPr><p:cNvPr id=\"1\" name=\"\"/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr>");
        builder.Append("<p:grpSpPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/>")
            .Append("<a:chOff x=\"0\" y=\"0\"/><a:chExt cx=\"0\" cy=\"0\"/></a:xfrm></p:grpSpPr>");

        // Voile réglable : le texte reste lisible sur n'importe quelle photo.
        var veil = Math.Clamp(style.ImageVeil, 0, 100) * 1000;
        if (imageRelation > 0 && veil > 0)
        {
            builder.Append(Overlay(ProjectionColor.IsLight(textColor) ? "000000" : "FFFFFF", veil));
        }

        if (showReference)
        {
            builder.Append(TextBox(2, "Reference", 457200, 228600, 11277600, 800100,
                header, referenceSize, textColor, false, font, 72000));
        }

        var top = showReference ? 1188720L : 457200L;
        var height = SlideHeight - top - 457200L;
        builder.Append(TextBox(3, "Texte", 685800, top, SlideWidth - 1371600, height,
            slide.Text, bodySize, textColor, bold, font, 100000));

        builder.Append("</p:spTree></p:cSld><p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr>");

        // Animation entre deux diapositives.
        builder.Append(Transition(style.EffectiveTransition(slide)));

        // Le texte apparaît en fondu au clic (comme le PowerPoint de référence).
        if (style.AnimateText) builder.Append(TextTiming(3));

        builder.Append("</p:sld>");
        return builder.ToString();
    }

    /// <summary>Transition de diapositive : fade, push, wipe, circle, zoom.</summary>
    private static string Transition(string? value)
    {
        var effect = (value ?? "").Trim().ToLowerInvariant() switch
        {
            "fade" => "<p:fade/>",
            "push" => "<p:push dir=\"l\"/>",
            "wipe" => "<p:wipe dir=\"r\"/>",
            "circle" => "<p:circle/>",
            "zoom" => "<p:zoom dir=\"in\"/>",
            _ => ""
        };
        return effect.Length == 0
            ? ""
            : "<p:transition spd=\"med\">" + effect + "</p:transition>";
    }

    /// <summary>Apparition en fondu du texte (forme <paramref name="shapeId"/>) au clic.</summary>
    private static string TextTiming(int shapeId) =>
        "<p:timing><p:tnLst><p:par><p:cTn id=\"1\" dur=\"indefinite\" restart=\"never\" nodeType=\"tmRoot\">"
        + "<p:childTnLst><p:seq concurrent=\"1\" nextAc=\"seek\"><p:cTn id=\"2\" dur=\"indefinite\" nodeType=\"mainSeq\">"
        + "<p:childTnLst><p:par><p:cTn id=\"3\" fill=\"hold\"><p:stCondLst><p:cond delay=\"indefinite\"/></p:stCondLst>"
        + "<p:childTnLst><p:par><p:cTn id=\"4\" fill=\"hold\"><p:stCondLst><p:cond delay=\"0\"/></p:stCondLst>"
        + "<p:childTnLst><p:par><p:cTn id=\"5\" presetID=\"10\" presetClass=\"entr\" presetSubtype=\"0\" fill=\"hold\" nodeType=\"clickEffect\">"
        + "<p:stCondLst><p:cond delay=\"0\"/></p:stCondLst><p:childTnLst>"
        + "<p:set><p:cBhvr><p:cTn id=\"6\" dur=\"1\" fill=\"hold\"><p:stCondLst><p:cond delay=\"0\"/></p:stCondLst></p:cTn>"
        + "<p:tgtEl><p:spTgt spid=\"" + shapeId + "\"/></p:tgtEl><p:attrNameLst><p:attrName>style.visibility</p:attrName></p:attrNameLst>"
        + "</p:cBhvr><p:to><p:strVal val=\"visible\"/></p:to></p:set>"
        + "<p:animEffect transition=\"in\" filter=\"fade\"><p:cBhvr><p:cTn id=\"7\" dur=\"500\"/>"
        + "<p:tgtEl><p:spTgt spid=\"" + shapeId + "\"/></p:tgtEl></p:cBhvr></p:animEffect>"
        + "</p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn></p:par>"
        + "</p:childTnLst></p:cTn>"
        + "<p:prevCondLst><p:cond evt=\"onPrev\" delay=\"0\"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:prevCondLst>"
        + "<p:nextCondLst><p:cond evt=\"onNext\" delay=\"0\"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:nextCondLst>"
        + "</p:seq></p:childTnLst></p:cTn></p:par></p:tnLst></p:timing>";

    private static string TextBox(
        int id, string name, long x, long y, long width, long height,
        string text, int size, string color, bool bold, string font, int alpha)
    {
        var builder = new StringBuilder();
        builder.Append("<p:sp><p:nvSpPr><p:cNvPr id=\"").Append(id)
            .Append("\" name=\"").Append(name)
            .Append("\"/><p:cNvSpPr txBox=\"1\"/><p:nvPr/></p:nvSpPr>");
        builder.Append("<p:spPr><a:xfrm><a:off x=\"").Append(x).Append("\" y=\"").Append(y)
            .Append("\"/><a:ext cx=\"").Append(width).Append("\" cy=\"").Append(height)
            .Append("\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom><a:noFill/></p:spPr>");
        builder.Append("<p:txBody><a:bodyPr wrap=\"square\" lIns=\"0\" tIns=\"0\" rIns=\"0\" bIns=\"0\"")
            .Append(" anchor=\"ctr\"><a:normAutofit/></a:bodyPr><a:lstStyle/>");

        foreach (var line in Lines(text))
        {
            builder.Append("<a:p><a:pPr algn=\"ctr\"/>");
            if (line.Length > 0)
            {
                builder.Append("<a:r><a:rPr lang=\"mg-MG\" sz=\"").Append(size).Append('"');
                if (bold) builder.Append(" b=\"1\"");
                builder.Append(" dirty=\"0\"><a:solidFill><a:srgbClr val=\"").Append(color);
                if (alpha < 100000)
                    builder.Append("\"><a:alpha val=\"").Append(alpha)
                        .Append("\"/></a:srgbClr></a:solidFill>");
                else builder.Append("\"/></a:solidFill>");
                if (font.Length > 0)
                    builder.Append("<a:latin typeface=\"").Append(font).Append("\"/>");
                builder.Append("</a:rPr><a:t>").Append(Escape(line)).Append("</a:t></a:r>");
            }
            builder.Append("</a:p>");
        }

        builder.Append("</p:txBody></p:sp>");
        return builder.ToString();
    }

    /// <summary>Voile sur la photo : le texte reste lisible.</summary>
    private static string Overlay(string color, int alpha) =>
        "<p:sp><p:nvSpPr><p:cNvPr id=\"11\" name=\"Voile\"/><p:cNvSpPr/><p:nvPr/></p:nvSpPr>"
        + "<p:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"" + SlideWidth + "\" cy=\"" + SlideHeight + "\"/></a:xfrm>"
        + "<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom>"
        + "<a:solidFill><a:srgbClr val=\"" + color + "\"><a:alpha val=\"" + alpha + "\"/></a:srgbClr></a:solidFill>"
        + "<a:ln><a:noFill/></a:ln></p:spPr>"
        + "<p:txBody><a:bodyPr/><a:lstStyle/><a:p/></p:txBody></p:sp>";

    // =====================================================
    // PARTIES FIXES DU PAQUET
    // =====================================================

    private static string ContentTypes(int slideCount, IReadOnlyList<Media> media)
    {
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        builder.Append("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">");
        builder.Append("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>");
        builder.Append("<Default Extension=\"xml\" ContentType=\"application/xml\"/>");
        builder.Append("<Default Extension=\"jpg\" ContentType=\"image/jpeg\"/>");
        builder.Append("<Default Extension=\"jpeg\" ContentType=\"image/jpeg\"/>");
        builder.Append("<Default Extension=\"png\" ContentType=\"image/png\"/>");
        builder.Append("<Override PartName=\"/ppt/presentation.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml\"/>");
        builder.Append("<Override PartName=\"/ppt/slideMasters/slideMaster1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.presentationml.slideMaster+xml\"/>");
        builder.Append("<Override PartName=\"/ppt/slideLayouts/slideLayout1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.presentationml.slideLayout+xml\"/>");
        builder.Append("<Override PartName=\"/ppt/theme/theme1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.theme+xml\"/>");
        builder.Append("<Override PartName=\"/docProps/core.xml\" ContentType=\"application/vnd.openxmlformats-package.core-properties+xml\"/>");
        builder.Append("<Override PartName=\"/docProps/app.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.extended-properties+xml\"/>");
        for (var i = 1; i <= slideCount; i++)
        {
            builder.Append("<Override PartName=\"/ppt/slides/slide").Append(i)
                .Append(".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.presentationml.slide+xml\"/>");
        }
        builder.Append("</Types>");
        return builder.ToString();
    }

    private static string RootRels() =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
        + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"ppt/presentation.xml\"/>"
        + "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties\" Target=\"docProps/core.xml\"/>"
        + "<Relationship Id=\"rId3\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/extended-properties\" Target=\"docProps/app.xml\"/>"
        + "</Relationships>";

    private static string CoreProps(IReadOnlyList<ProjectionSlide> slides)
    {
        var now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
        var title = Escape(slides.FirstOrDefault()?.Reference is { Length: > 0 } first
            ? first
            : "Baiboly");
        return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<cp:coreProperties xmlns:cp=\"http://schemas.openxmlformats.org/package/2006/metadata/core-properties\""
            + " xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:dcterms=\"http://purl.org/dc/terms/\""
            + " xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">"
            + "<dc:title>" + title + "</dc:title>"
            + "<dc:creator>Baiboly Desktop</dc:creator>"
            + "<cp:lastModifiedBy>Baiboly Desktop</cp:lastModifiedBy>"
            + "<dcterms:created xsi:type=\"dcterms:W3CDTF\">" + now + "</dcterms:created>"
            + "<dcterms:modified xsi:type=\"dcterms:W3CDTF\">" + now + "</dcterms:modified>"
            + "</cp:coreProperties>";
    }

    private static string AppProps(int slideCount) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<Properties xmlns=\"http://schemas.openxmlformats.org/officeDocument/2006/extended-properties\""
        + " xmlns:vt=\"http://schemas.openxmlformats.org/officeDocument/2006/docPropsVTypes\">"
        + "<Application>Baiboly Desktop</Application>"
        + "<Slides>" + slideCount + "</Slides>"
        + "<PresentationFormat>Widescreen</PresentationFormat>"
        + "</Properties>";

    private static string Presentation(int slideCount)
    {
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        builder.Append($"<p:presentation xmlns:a=\"{NsA}\" xmlns:r=\"{NsR}\" xmlns:p=\"{NsP}\" saveSubsetFonts=\"1\">");
        builder.Append("<p:sldMasterIdLst><p:sldMasterId id=\"2147483648\" r:id=\"rId1\"/></p:sldMasterIdLst>");
        builder.Append("<p:sldIdLst>");
        for (var i = 1; i <= slideCount; i++)
            builder.Append("<p:sldId id=\"").Append(255 + i).Append("\" r:id=\"rId").Append(i + 1).Append("\"/>");
        builder.Append("</p:sldIdLst>");
        builder.Append("<p:sldSz cx=\"").Append(SlideWidth).Append("\" cy=\"").Append(SlideHeight).Append("\"/>");
        builder.Append("<p:notesSz cx=\"6858000\" cy=\"9144000\"/>");
        builder.Append("</p:presentation>");
        return builder.ToString();
    }

    private static string PresentationRels(int slideCount)
    {
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        builder.Append("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
        builder.Append("<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/slideMaster\" Target=\"slideMasters/slideMaster1.xml\"/>");
        for (var i = 1; i <= slideCount; i++)
        {
            builder.Append("<Relationship Id=\"rId").Append(i + 1)
                .Append("\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/slide\" Target=\"slides/slide")
                .Append(i).Append(".xml\"/>");
        }
        builder.Append("</Relationships>");
        return builder.ToString();
    }

    private static string SlideMaster() =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + $"<p:sldMaster xmlns:a=\"{NsA}\" xmlns:r=\"{NsR}\" xmlns:p=\"{NsP}\">"
        + "<p:cSld><p:bg><p:bgRef idx=\"1001\"><a:schemeClr val=\"bg1\"/></p:bgRef></p:bg><p:spTree>"
        + "<p:nvGrpSpPr><p:cNvPr id=\"1\" name=\"\"/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr>"
        + "<p:grpSpPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/>"
        + "<a:chOff x=\"0\" y=\"0\"/><a:chExt cx=\"0\" cy=\"0\"/></a:xfrm></p:grpSpPr>"
        + "</p:spTree></p:cSld>"
        + "<p:clrMap bg1=\"lt1\" tx1=\"dk1\" bg2=\"lt2\" tx2=\"dk2\" accent1=\"accent1\""
        + " accent2=\"accent2\" accent3=\"accent3\" accent4=\"accent4\" accent5=\"accent5\""
        + " accent6=\"accent6\" hlink=\"hlink\" folHlink=\"folHlink\"/>"
        + "<p:sldLayoutIdLst><p:sldLayoutId id=\"2147483649\" r:id=\"rId1\"/></p:sldLayoutIdLst>"
        + "<p:txStyles>"
        + "<p:titleStyle><a:lvl1pPr algn=\"ctr\"><a:defRPr sz=\"3600\" b=\"1\">"
        + "<a:solidFill><a:schemeClr val=\"tx1\"/></a:solidFill><a:latin typeface=\"+mj-lt\"/>"
        + "</a:defRPr></a:lvl1pPr></p:titleStyle>"
        + "<p:bodyStyle><a:lvl1pPr><a:defRPr sz=\"2400\">"
        + "<a:solidFill><a:schemeClr val=\"tx1\"/></a:solidFill><a:latin typeface=\"+mn-lt\"/>"
        + "</a:defRPr></a:lvl1pPr></p:bodyStyle>"
        + "<p:otherStyle><a:defPPr><a:defRPr lang=\"mg-MG\"/></a:defPPr></p:otherStyle>"
        + "</p:txStyles></p:sldMaster>";

    private static string SlideMasterRels() =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
        + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/slideLayout\" Target=\"../slideLayouts/slideLayout1.xml\"/>"
        + "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/theme\" Target=\"../theme/theme1.xml\"/>"
        + "</Relationships>";

    private static string SlideLayout() =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + $"<p:sldLayout xmlns:a=\"{NsA}\" xmlns:r=\"{NsR}\" xmlns:p=\"{NsP}\" type=\"blank\" preserve=\"1\">"
        + "<p:cSld name=\"Vide\"><p:spTree>"
        + "<p:nvGrpSpPr><p:cNvPr id=\"1\" name=\"\"/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr>"
        + "<p:grpSpPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/>"
        + "<a:chOff x=\"0\" y=\"0\"/><a:chExt cx=\"0\" cy=\"0\"/></a:xfrm></p:grpSpPr>"
        + "</p:spTree></p:cSld>"
        + "<p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr></p:sldLayout>";

    private static string SlideLayoutRels() =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
        + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/slideMaster\" Target=\"../slideMasters/slideMaster1.xml\"/>"
        + "</Relationships>";

    private static string SlideRels(string imageName)
    {
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        builder.Append("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
        builder.Append("<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/slideLayout\" Target=\"../slideLayouts/slideLayout1.xml\"/>");
        if (!string.IsNullOrWhiteSpace(imageName))
            builder.Append("<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"../media/")
                .Append(imageName)
                .Append("\"/>");
        builder.Append("</Relationships>");
        return builder.ToString();
    }

    private static string Theme(string fontFamily)
    {
        var font = Escape(string.IsNullOrWhiteSpace(fontFamily) ? "Georgia" : fontFamily);
        return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + $"<a:theme xmlns:a=\"{NsA}\" name=\"Baiboly\"><a:themeElements>"
            + "<a:clrScheme name=\"Baiboly\">"
            + "<a:dk1><a:srgbClr val=\"1F1F1F\"/></a:dk1><a:lt1><a:srgbClr val=\"FFFFFF\"/></a:lt1>"
            + "<a:dk2><a:srgbClr val=\"24312F\"/></a:dk2><a:lt2><a:srgbClr val=\"F4EFE4\"/></a:lt2>"
            + "<a:accent1><a:srgbClr val=\"355C4A\"/></a:accent1>"
            + "<a:accent2><a:srgbClr val=\"C40E5A\"/></a:accent2>"
            + "<a:accent3><a:srgbClr val=\"E9A15B\"/></a:accent3>"
            + "<a:accent4><a:srgbClr val=\"2E7D32\"/></a:accent4>"
            + "<a:accent5><a:srgbClr val=\"7B1FA2\"/></a:accent5>"
            + "<a:accent6><a:srgbClr val=\"1D4ED8\"/></a:accent6>"
            + "<a:hlink><a:srgbClr val=\"0563C1\"/></a:hlink>"
            + "<a:folHlink><a:srgbClr val=\"954F72\"/></a:folHlink>"
            + "</a:clrScheme>"
            + "<a:fontScheme name=\"Baiboly\">"
            + "<a:majorFont><a:latin typeface=\"" + font + "\"/><a:ea typeface=\"\"/><a:cs typeface=\"\"/></a:majorFont>"
            + "<a:minorFont><a:latin typeface=\"" + font + "\"/><a:ea typeface=\"\"/><a:cs typeface=\"\"/></a:minorFont>"
            + "</a:fontScheme>"
            + "<a:fmtScheme name=\"Baiboly\">"
            + "<a:fillStyleLst><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill>"
            + "<a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill>"
            + "<a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill></a:fillStyleLst>"
            + "<a:lnStyleLst>"
            + "<a:ln w=\"6350\" cap=\"flat\" cmpd=\"sng\" algn=\"ctr\"><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill><a:prstDash val=\"solid\"/></a:ln>"
            + "<a:ln w=\"12700\" cap=\"flat\" cmpd=\"sng\" algn=\"ctr\"><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill><a:prstDash val=\"solid\"/></a:ln>"
            + "<a:ln w=\"19050\" cap=\"flat\" cmpd=\"sng\" algn=\"ctr\"><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill><a:prstDash val=\"solid\"/></a:ln>"
            + "</a:lnStyleLst>"
            + "<a:effectStyleLst><a:effectStyle><a:effectLst/></a:effectStyle>"
            + "<a:effectStyle><a:effectLst/></a:effectStyle>"
            + "<a:effectStyle><a:effectLst/></a:effectStyle></a:effectStyleLst>"
            + "<a:bgFillStyleLst><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill>"
            + "<a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill>"
            + "<a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill></a:bgFillStyleLst>"
            + "</a:fmtScheme></a:themeElements></a:theme>";
    }

    // =====================================================
    // UTILITAIRES
    // =====================================================

    private static byte[] LoadImage(string fileName)
    {
        using var source = AssetLoader.Open(new Uri(ImagePrefix + fileName));
        using var memory = new MemoryStream();
        source.CopyTo(memory);
        return memory.ToArray();
    }

    private static IEnumerable<string> Lines(string? text)
    {
        if (string.IsNullOrEmpty(text)) return new[] { "" };
        return text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
    }

    /// <summary>Taille choisie (ex. 100 « Grande ») → centièmes de point PowerPoint,
    /// donc 100 → 100 pt, comme la taille demandée dans PowerPoint.</summary>
    private static int Hundredths(double size) =>
        (int)Math.Clamp(Math.Round(size * 100), 1000, 30000);


    private static string Color(string? value, string fallback)
    {
        var raw = (value ?? "").Trim().TrimStart('#');
        if (raw.Length == 8) raw = raw[2..]; // #AARRGGBB → RRGGBB
        if (raw.Length != 6 || !raw.All(Uri.IsHexDigit)) return fallback;
        return raw.ToUpperInvariant();
    }

    private static string Escape(string? value) =>
        System.Security.SecurityElement.Escape(value ?? "") ?? "";

    private static void Add(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    private static void AddBytes(ZipArchive zip, string name, byte[] bytes)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var target = entry.Open();
        target.Write(bytes, 0, bytes.Length);
    }
}
