using System;
using System.Text.RegularExpressions;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;
using BaibolyDesktop.Data;

namespace BaibolyDesktop.Controls;

/// <summary>
/// Texte de lecture qui transforme les références bibliques présentes dans
/// un paragraphe ("Sal 24.7-10", "Lev 5: 1 -6", "2Pet 3:1-10") en liens
/// cliquables. Le clic passe par la même commande que les boutons de
/// l'application : ouverture directe, sans choix chapitre/verset.
/// </summary>
public class LinkedTextBlock : SelectableTextBlock
{
    public static readonly StyledProperty<string?> SourceTextProperty =
        AvaloniaProperty.Register<LinkedTextBlock, string?>(nameof(SourceText));

    public static readonly StyledProperty<ICommand?> OpenCommandProperty =
        AvaloniaProperty.Register<LinkedTextBlock, ICommand?>(nameof(OpenCommand));

    public string? SourceText
    {
        get => GetValue(SourceTextProperty);
        set => SetValue(SourceTextProperty, value);
    }

    public ICommand? OpenCommand
    {
        get => GetValue(OpenCommandProperty);
        set => SetValue(OpenCommandProperty, value);
    }

    // Un mot éventuellement précédé de "1/2/3", puis un chapitre et une
    // plage facultative. La validation finale est faite par BibleRefParser,
    // donc "faha 13" ou "toko 5" ne deviennent pas des liens.
    private static readonly Regex ReferencePattern = new(
        @"(?<![A-Za-zÀ-ÿ])(?:[1-3]\s*)?" +
        @"[A-Za-zÀ-ÿ'’]+(?:\s+[A-Za-zÀ-ÿ'’]+)?" +
        @"\s*[.]?\s*\d{1,3}" +
        @"(?:\s*[:.,]\s*\d{1,3})?" +
        @"(?:\s*[.]\s*\d{1,3})?" +
        @"(?:\s*-\s*\d{1,3}(?:\s*[:.,]\s*\d{1,3})?)?",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly char[] Digits = "0123456789".ToCharArray();

    static LinkedTextBlock()
    {
        SourceTextProperty.Changed.AddClassHandler<LinkedTextBlock>(
            (control, _) => control.Render());
    }

    public LinkedTextBlock()
    {
        TextWrapping = TextWrapping.Wrap;
    }

    private void Render()
    {
        if (Inlines is null) return;
        Inlines.Clear();

        var text = SourceText ?? "";
        if (text.Length == 0) return;

        var index = 0;
        foreach (Match match in ReferencePattern.Matches(text))
        {
            if (match.Index < index) continue;

            var reference = TryGetReference(match.Value);
            if (reference is null)
            {
                // Pas une vraie référence : on garde le texte tel quel.
                Inlines.Add(new Run(text[index..match.Index]));
                Inlines.Add(new Run(match.Value));
                index = match.Index + match.Length;
                continue;
            }

            if (match.Index > index)
                Inlines.Add(new Run(text[index..match.Index]));

            Inlines.Add(new InlineUIContainer
            {
                Child = CreateLink(reference),
                BaselineAlignment = BaselineAlignment.Baseline
            });
            index = match.Index + match.Length;
        }

        if (index < text.Length)
            Inlines.Add(new Run(text[index..]));
    }

    private Control CreateLink(string reference)
    {
        var link = new TextBlock
        {
            Text = reference,
            Foreground = new SolidColorBrush(Color.Parse("#264653")),
            Cursor = new Cursor(StandardCursorType.Hand),
            Padding = new Thickness(0),
            Margin = new Thickness(0)
        };

        // Même taille et même police que le paragraphe qui l'entoure.
        link.Bind(TextBlock.FontSizeProperty, this.GetObservable(FontSizeProperty));
        link.Bind(TextBlock.FontFamilyProperty, this.GetObservable(FontFamilyProperty));

        // Pas de soulignement au survol : seulement au clic/toucher.
        link.PointerPressed += (_, e) =>
        {
            link.TextDecorations = Avalonia.Media.TextDecorations.Underline;
            if (OpenCommand is null || !OpenCommand.CanExecute(reference)) return;
            OpenCommand.Execute(reference);
            e.Handled = true;
        };

        return link;
    }

    /// <summary>
    /// Valide le candidat avec le parseur central, puis enlève les mots qui
    /// précèdent le vrai nom du livre ("Amin'ny Salamo 23:1" → "Salamo 23:1").
    /// </summary>
    private static string? TryGetReference(string candidate)
    {
        var parsed = BibleRefParser.Parse(candidate);
        if (parsed is null || parsed.BookNumber <= 0) return null;

        var prefix = Regex.Match(candidate, @"^[1-3]\s*");
        var rest = candidate[prefix.Length..];
        var digit = rest.IndexOfAny(Digits);
        if (digit <= 0) return candidate;

        // On garde le préfixe numérique ("2" de "2 Petera") dans les tokens.
        var bookTokens = (prefix.Value + rest[..digit])
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        for (var start = 0; start < bookTokens.Length; start++)
        {
            var suffix = string.Join(" ", bookTokens, start, bookTokens.Length - start);
            if (BibleRefParser.ResolveBookNumber(suffix) != parsed.BookNumber) continue;

            var position = candidate.IndexOf(suffix, StringComparison.OrdinalIgnoreCase);
            if (position >= 0) return candidate[position..].Trim();
        }

        return candidate;
    }
}
