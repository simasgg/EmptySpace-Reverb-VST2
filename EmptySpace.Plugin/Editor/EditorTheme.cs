namespace EmptySpace.Plugin.Editor;

/// <summary>
/// Owns every GDI+ object the editor paints with — fonts, brushes, pens, string formats and the
/// per-section <see cref="KnobPalette"/>s. The look is a monochrome dark instrument panel — black
/// and neutral grey throughout, no hue anywhere: a condensed sans, soft-cornered flat section cards
/// carrying a grey rule along their top edge, ring-gauge knobs that show their value as an arc on a
/// dark track rather than as a filled disc, and segmented pill selectors along the bottom. Sections
/// separate by lightness instead of colour. Everything here is created once per control and disposed with
/// it, so a repaint creates no native handles and measures no text (the widgets cache their own
/// constant string widths on first paint).
/// </summary>
internal sealed class EditorTheme : IDisposable
{
    // Panel and the flat cards laid on it — neutral, faintly cool greys over near-black.
    public Color BackgroundTop { get; } = Color.FromArgb(0x18, 0x18, 0x1B);
    public Color BackgroundBottom { get; } = Color.FromArgb(0x0A, 0x0A, 0x0C);
    private Color CardFill { get; } = Color.FromArgb(0x16, 0x16, 0x19);
    private Color TrackDark { get; } = Color.FromArgb(0x2E, 0x2E, 0x33);
    private Color TickDark { get; } = Color.FromArgb(0x3C, 0x3C, 0x42);
    private Color PillOutline { get; } = Color.FromArgb(0x38, 0x38, 0x3E);
    private Color MixTone { get; } = Color.FromArgb(0xD2, 0xD2, 0xD8);
    private Color DampingTone { get; } = Color.FromArgb(0xE4, 0xE4, 0xE8);
    private Color ShapeTone { get; } = Color.FromArgb(0xC6, 0xC6, 0xCC);
    private Color EqTone { get; } = Color.FromArgb(0xAA, 0xAA, 0xB2);
    private Color ModTone { get; } = Color.FromArgb(0x92, 0x92, 0x9C);

    private const float DecayArcWidth = 9f;
    private const float DecayArcWidthHeld = 12f;

    private Color DecayArc { get; } = Color.FromArgb(0xF2, 0xF2, 0xF6);
    private Color ValueAccent { get; } = Color.FromArgb(0xC8, 0xC8, 0xD0);
    private Color LatchAccent { get; } = Color.FromArgb(0xFA, 0xFA, 0xFF);
    private Color InfoAccent { get; } = Color.FromArgb(0x6C, 0x6C, 0x74);
    private Color TitleAccent { get; } = Color.FromArgb(0xF4, 0xF4, 0xF8);
    private Color TitleDim { get; } = Color.FromArgb(0x94, 0x94, 0x9C);
    private Color TextBright { get; } = Color.FromArgb(0xE8, 0xE8, 0xEC);
    private Color TextDim { get; } = Color.FromArgb(0x82, 0x82, 0x8A);
    public Font TitleFont { get; }
    public Font TitleLightFont { get; }
    public Font InfoFont { get; }
    public Font SectionFont { get; }
    public Font LabelFont { get; }
    public Font ValueFont { get; }
    public Font BigValueFont { get; }
    public Font BarFont { get; }
    public Font DescriptionFont { get; }

    public SolidBrush TextBrightBrush { get; }
    public SolidBrush TextDimBrush { get; }
    public SolidBrush ValueBrush { get; }
    public SolidBrush InfoBrush { get; }
    public SolidBrush TitleBrush { get; }
    public SolidBrush TitleDimBrush { get; }
    public SolidBrush CardBrush { get; }
    public SolidBrush DecayMarkerBrush { get; }
    public SolidBrush LatchBrush { get; }
    public SolidBrush PanelBrush { get; }
    public SolidBrush ScrimBrush { get; }

    public Pen TrackPen { get; }
    public Pen TrackHeldPen { get; }
    public Pen DecayTrackPen { get; }
    public Pen DecayTrackHeldPen { get; }
    public Pen DecayArcPen { get; }
    public Pen DecayArcHeldPen { get; }
    public Pen TickPen { get; }
    public Pen PillPen { get; }

    public KnobPalette MixPalette { get; }
    public KnobPalette DampingPalette { get; }
    public KnobPalette ShapePalette { get; }
    public KnobPalette EqPalette { get; }
    public KnobPalette ModPalette { get; }

    public StringFormat CenteredFormat { get; }
    public StringFormat BarFormat { get; }
    public StringFormat TitleFormat { get; }
    public StringFormat RightFormat { get; }
    public StringFormat RowFormat { get; }

    private readonly FontFamily family;

    public EditorTheme()
    {
        family = PickFontFamily();
        TitleFont = new Font(family, 30f, FontStyle.Bold, GraphicsUnit.Pixel);
        TitleLightFont = new Font(family, 30f, FontStyle.Regular, GraphicsUnit.Pixel);
        InfoFont = new Font(family, 11f, FontStyle.Regular, GraphicsUnit.Pixel);
        SectionFont = new Font(family, 12f, FontStyle.Bold, GraphicsUnit.Pixel);
        LabelFont = new Font(family, 11f, FontStyle.Regular, GraphicsUnit.Pixel);
        ValueFont = new Font(family, 12f, FontStyle.Bold, GraphicsUnit.Pixel);
        BigValueFont = new Font(family, 26f, FontStyle.Bold, GraphicsUnit.Pixel);
        BarFont = new Font(family, 12f, FontStyle.Bold, GraphicsUnit.Pixel);
        DescriptionFont = new Font(family, 11f, FontStyle.Regular, GraphicsUnit.Pixel);

        TextBrightBrush = new SolidBrush(TextBright);
        TextDimBrush = new SolidBrush(TextDim);
        ValueBrush = new SolidBrush(ValueAccent);
        InfoBrush = new SolidBrush(InfoAccent);
        TitleBrush = new SolidBrush(TitleAccent);
        TitleDimBrush = new SolidBrush(TitleDim);
        CardBrush = new SolidBrush(CardFill);
        DecayMarkerBrush = new SolidBrush(DecayArc);
        LatchBrush = new SolidBrush(LatchAccent);
        PanelBrush = new SolidBrush(BackgroundBottom);
        ScrimBrush = new SolidBrush(Color.FromArgb(160, BackgroundBottom));

        TrackPen = KnobPalette.Stroke(TrackDark, KnobPalette.ArcWidth);
        TrackHeldPen = KnobPalette.Stroke(TrackDark, KnobPalette.ArcWidthHeld);
        DecayTrackPen = KnobPalette.Stroke(TrackDark, DecayArcWidth);
        DecayTrackHeldPen = KnobPalette.Stroke(TrackDark, DecayArcWidthHeld);
        DecayArcPen = KnobPalette.Stroke(DecayArc, DecayArcWidth);
        DecayArcHeldPen = KnobPalette.Stroke(DecayArc, DecayArcWidthHeld);
        TickPen = new Pen(TickDark, 1.6f);
        PillPen = new Pen(PillOutline, 1.2f);

        MixPalette = new KnobPalette(MixTone);
        DampingPalette = new KnobPalette(DampingTone);
        ShapePalette = new KnobPalette(ShapeTone);
        EqPalette = new KnobPalette(EqTone);
        ModPalette = new KnobPalette(ModTone);

        CenteredFormat = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        };

        RightFormat = new StringFormat
        {
            Alignment = StringAlignment.Far,
            FormatFlags = StringFormatFlags.NoWrap
        };

        RowFormat = new StringFormat
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        };

        // GenericTypographic hands out a fresh native format per access, so take one, copy what we
        // need from it and dispose it — copying the property expression itself leaks the source.
        using var typographic = StringFormat.GenericTypographic;
        BarFormat = new StringFormat(typographic)
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            FormatFlags = typographic.FormatFlags | StringFormatFlags.NoWrap
        };

        TitleFormat = new StringFormat(typographic)
        {
            FormatFlags = typographic.FormatFlags | StringFormatFlags.NoWrap
        };
    }

    private static FontFamily PickFontFamily()
    {
        foreach (var name in new[] { "Bahnschrift", "Segoe UI", "Tahoma" })
        {
            try
            {
                var candidate = new FontFamily(name);
                if (candidate.IsStyleAvailable(FontStyle.Regular) && candidate.IsStyleAvailable(FontStyle.Bold))
                    return candidate;

                candidate.Dispose();
            }
            catch (ArgumentException)
            {
                // Family not installed — try the next one.
            }
        }

        return FontFamily.GenericSansSerif;
    }

    public void Dispose()
    {
        TitleFont.Dispose();
        TitleLightFont.Dispose();
        InfoFont.Dispose();
        SectionFont.Dispose();
        LabelFont.Dispose();
        ValueFont.Dispose();
        BigValueFont.Dispose();
        BarFont.Dispose();
        DescriptionFont.Dispose();
        TextBrightBrush.Dispose();
        TextDimBrush.Dispose();
        ValueBrush.Dispose();
        InfoBrush.Dispose();
        TitleBrush.Dispose();
        TitleDimBrush.Dispose();
        CardBrush.Dispose();
        DecayMarkerBrush.Dispose();
        LatchBrush.Dispose();
        PanelBrush.Dispose();
        ScrimBrush.Dispose();
        TrackPen.Dispose();
        TrackHeldPen.Dispose();
        DecayTrackPen.Dispose();
        DecayTrackHeldPen.Dispose();
        DecayArcPen.Dispose();
        DecayArcHeldPen.Dispose();
        TickPen.Dispose();
        PillPen.Dispose();
        MixPalette.Dispose();
        DampingPalette.Dispose();
        ShapePalette.Dispose();
        EqPalette.Dispose();
        ModPalette.Dispose();
        CenteredFormat.Dispose();
        BarFormat.Dispose();
        TitleFormat.Dispose();
        RightFormat.Dispose();
        RowFormat.Dispose();
        family.Dispose();
    }
}
