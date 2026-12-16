using System;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>Choix de type de nœud pour les listes déroulantes.</summary>
public sealed class LitTypeOption
{
    public string Value { get; init; } = "";
    public string Label { get; init; } = "";
}

/// <summary>Ligne aplatie de l'arbre (indentation comprise).</summary>
public class LitNodeRow
{
    public LitNode Node { get; init; } = new();
    public Thickness Indent { get; init; }
    public bool IsHidden => Node.Hidden;
    public bool RowVisible => !Node.Hidden;
    public string Title => Node.DisplayTitle;
    public string Summary => Node.DisplaySummary;
    public string Icon => Node.Icon;
    public string Color => Node.TypeColor;
    public bool IsIncomplete => Node.IsIncomplete;
    public bool IsContainer => Node.IsContainer;

    public IBrush ColorBrush
    {
        get
        {
            try { return new SolidColorBrush(Avalonia.Media.Color.Parse(Color)); }
            catch { return new SolidColorBrush(Avalonia.Media.Color.Parse("#6B7280")); }
        }
    }
}

/// <summary>
/// Écran Litorjia : programmes de culte, catalogue de gabarits,
/// génération depuis le perikopa, édition de l'arbre et import/export JSON.
/// Portage de LitorjiaListActivity / LitorjiaDetailActivity.
/// </summary>
public partial class LitorjiaViewModel : ObservableObject
{
    private readonly LitorjiaRepository _repo = new();
    private readonly Action<LitNode> _openNode;
    private bool _loaded;

    public LitorjiaViewModel(Action<LitNode> openNode)
    {
        _openNode = openNode;
        _newNodeTypeOption = TypeOptions.FirstOrDefault(o => o.Value == NewNodeType);
    }

    // =========================================================
    // PROGRAMMES / GABARITS
    // =========================================================

    [ObservableProperty] private ObservableCollection<LitProgram> _programs = new();
    [ObservableProperty] private LitProgram? _selectedProgram;
    [ObservableProperty] private ObservableCollection<LitTemplateInfo> _templates = new();
    [ObservableProperty] private LitTemplateInfo? _selectedTemplate;
    [ObservableProperty] private string _newTitle = "";
    [ObservableProperty] private string _newDate = DateTime.Today.ToString("yyyy-MM-dd");
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private bool _showSimpleTemplate;

    public bool HasPrograms => Programs.Count > 0;
    public bool HasSelection => SelectedProgram is not null;
    public bool HasStatus => Status.Length > 0;

    public string SelectedTitle => SelectedProgram?.Title ?? "Fandaharana";
    public string SelectedSubtitle => SelectedProgram is null
        ? ""
        : $"{SelectedProgram.DateLabel} · {SelectedProgram.Summary}";

    partial void OnProgramsChanged(ObservableCollection<LitProgram> value) =>
        OnPropertyChanged(nameof(HasPrograms));
    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(HasStatus));

    public void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        Templates = new ObservableCollection<LitTemplateInfo>(_repo.Templates());
        SelectedTemplate = Templates.FirstOrDefault();
        Refresh();
    }

    [RelayCommand]
    public void Refresh()
    {
        var currentId = SelectedProgram?.Id;
        Programs = new ObservableCollection<LitProgram>(_repo.GetAllPrograms());
        SelectedProgram = currentId is not null
            ? Programs.FirstOrDefault(p => p.Id == currentId) ?? Programs.FirstOrDefault()
            : Programs.FirstOrDefault();

        if (SelectedProgram is null) ClearNodeEditor();
        OnPropertyChanged(nameof(SelectedSubtitle));
    }

    partial void OnSelectedProgramChanged(LitProgram? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectedTitle));
        OnPropertyChanged(nameof(SelectedSubtitle));

        if (value is not null && (value.Root is null || value.Root.Children.Count == 0))
        {
            // La liste des programmes ne charge pas l'arbre : on récupère
            // l'instance complète et on la garde comme sélection courante
            // (sinon Save()/Export() travaillent sur une racine nulle).
            var loaded = _repo.GetProgram(value.Id);
            if (loaded?.Root is not null)
            {
                _selectedProgram = loaded;
                value = loaded;
            }
        }

        if (value?.Root is null)
        {
            Rows = new ObservableCollection<LitNodeRow>();
            ClearNodeEditor();
            return;
        }
        Rows = new ObservableCollection<LitNodeRow>(
            value.Flatten().Select(n => new LitNodeRow
            {
                Node = n,
                Indent = new Thickness(n.Depth * 18, 0, 0, 0)
            }));
        SelectedRow = null;
    }

    [RelayCommand]
    private void CreateFromTemplate()
    {
        if (SelectedTemplate is null)
        {
            Status = "Tsy misy gabarit.";
            return;
        }

        var program = _repo.CreateFromTemplate(
            string.IsNullOrWhiteSpace(NewTitle) ? SelectedTemplate.Label : NewTitle,
            string.IsNullOrWhiteSpace(NewDate) ? null : NewDate,
            SelectedTemplate.Id);

        if (program is null)
        {
            Status = "Tsy afaka namorona ny fandaharana.";
            return;
        }

        Refresh();
        SelectedProgram = Programs.FirstOrDefault(p => p.Id == program.Id);
        OnPropertyChanged(nameof(SelectedSubtitle));
        Status = $"Vita : {program.Title}";
        NewTitle = "";
    }

    [RelayCommand]
    private void CreateBlank()
    {
        var program = _repo.CreateProgram(
            string.IsNullOrWhiteSpace(NewTitle) ? "Fivoriana" : NewTitle,
            string.IsNullOrWhiteSpace(NewDate) ? null : NewDate, null, null);
        Refresh();
        SelectedProgram = Programs.FirstOrDefault(p => p.Id == program.Id);
        Status = "Vita ny fandaharana tsy misy gabarit.";
        NewTitle = "";
    }

    public void RenameSelected(string? title, string? date)
    {
        if (SelectedProgram is null) return;
        _repo.RenameProgram(SelectedProgram.Id,
            string.IsNullOrWhiteSpace(title) ? SelectedProgram.Title : title,
            string.IsNullOrWhiteSpace(date) ? SelectedProgram.ServiceDate : date);
        Refresh();
        Status = "Voatahiry ny fandaharana.";
    }

    [RelayCommand]
    private void DeleteProgram()
    {
        if (SelectedProgram is null) return;
        _repo.DeleteProgram(SelectedProgram.Id);
        SelectedProgram = null;
        Refresh();
        Status = "Voafafa ny fandaharana.";
    }

    [RelayCommand]
    private void DuplicateProgram()
    {
        if (SelectedProgram is null) return;
        var copy = _repo.DuplicateProgram(SelectedProgram.Id);
        Refresh();
        SelectedProgram = copy is null
            ? Programs.FirstOrDefault()
            : Programs.FirstOrDefault(p => p.Id == copy.Id);
        Status = "Nadika ny fandaharana.";
    }

    private void Save()
    {
        if (SelectedProgram?.Root is null) return;
        _repo.SaveTree(SelectedProgram, SelectedProgram.Root);
        OnPropertyChanged(nameof(SelectedSubtitle));

        // Recharge l'arbre pour garder les positions à jour.
        var id = SelectedProgram.Id;
        var currentRowId = SelectedRow?.Node.Id;
        var refreshed = _repo.GetProgram(id);
        if (refreshed is null) return;
        SelectedProgram = refreshed;
        if (currentRowId is not null)
            SelectedRow = Rows.FirstOrDefault(r => r.Node.Id == currentRowId);
    }

    // =========================================================
    // ARBRE
    // =========================================================

    [ObservableProperty] private ObservableCollection<LitNodeRow> _rows = new();
    [ObservableProperty] private LitNodeRow? _selectedRow;
    [ObservableProperty] private string _newNodeType = LitNode.TypeCustom;

    public string[] NodeTypes => new[]
    {
        LitNode.TypeSection, LitNode.TypeTitle, LitNode.TypeHymn,
        LitNode.TypeBible, LitNode.TypePrayer, LitNode.TypeCreed,
        LitNode.TypeChoir, LitNode.TypeText, LitNode.TypeOffering,
        LitNode.TypeCustom
    };

    public LitTypeOption[] TypeOptions { get; } = LitNode.AllTypes
        .Select(type => new LitTypeOption { Value = type, Label = TypeLabel(type) })
        .ToArray();

    [ObservableProperty] private LitTypeOption? _selectedTypeOption;
    [ObservableProperty] private LitTypeOption? _newNodeTypeOption;

    partial void OnSelectedTypeOptionChanged(LitTypeOption? value)
    {
        if (value is not null) NodeType = value.Value;
    }

    partial void OnNewNodeTypeOptionChanged(LitTypeOption? value)
    {
        if (value is not null) NewNodeType = value.Value;
    }

    public static string TypeLabel(string type) => type switch
    {
        LitNode.TypeSection => "Sampana",
        LitNode.TypeTitle => "Lohateny",
        LitNode.TypeHymn => "Hira",
        LitNode.TypeBible => "Vakiteny",
        LitNode.TypePrayer => "Vavaka",
        LitNode.TypeCreed => "Fanekem-pinoana",
        LitNode.TypeChoir => "Antsan'ny Salema",
        LitNode.TypeText => "Lahatsoratra",
        LitNode.TypeOffering => "Rakitra",
        _ => "Hafa"
    };

    // Champs de l'éditeur
    [ObservableProperty] private string _nodeTitle = "";
    [ObservableProperty] private string _nodeType = LitNode.TypeCustom;
    [ObservableProperty] private string _nodeReference = "";
    [ObservableProperty] private string _nodeBody = "";
    [ObservableProperty] private string _nodeNote = "";
    [ObservableProperty] private string _nodeHymnBook = "FFPM";
    [ObservableProperty] private string _nodeHymnNumber = "";
    [ObservableProperty] private string _nodeStanzas = "";
    [ObservableProperty] private string _nodePrayerKind = "fiderana";
    [ObservableProperty] private int _nodeCreedVersion = 1;
    [ObservableProperty] private bool _nodeHidden;

    public string[] PrayerKinds { get; } = { "fiderana", "fisaorana", "fangatahana", "keloka", "hira" };

    public bool HasNode => SelectedRow is not null;
    public bool IsHymnNode => NodeType == LitNode.TypeHymn;
    public bool IsBibleNode => NodeType == LitNode.TypeBible;
    public bool IsPrayerNode => NodeType == LitNode.TypePrayer;
    public bool IsCreedNode => NodeType == LitNode.TypeCreed;
    public bool IsTextNode => NodeType is LitNode.TypeText or LitNode.TypeCustom or LitNode.TypeOffering or LitNode.TypeChoir;
    public bool IsTitleLike => NodeType is LitNode.TypeTitle or LitNode.TypeSection;

    partial void OnSelectedRowChanged(LitNodeRow? value)
    {
        OnPropertyChanged(nameof(HasNode));
        if (value is null)
        {
            ClearNodeEditor();
            return;
        }
        LoadNodeEditor(value.Node);
    }

    partial void OnNodeTypeChanged(string value)
    {
        SelectedTypeOption = TypeOptions.FirstOrDefault(o => o.Value == value);
        OnPropertyChanged(nameof(IsHymnNode));
        OnPropertyChanged(nameof(IsBibleNode));
        OnPropertyChanged(nameof(IsPrayerNode));
        OnPropertyChanged(nameof(IsCreedNode));
        OnPropertyChanged(nameof(IsTextNode));
        OnPropertyChanged(nameof(IsTitleLike));
    }

    private void ClearNodeEditor()
    {
        NodeTitle = "";
        NodeType = LitNode.TypeCustom;
        NodeReference = "";
        NodeBody = "";
        NodeNote = "";
        NodeHymnBook = "FFPM";
        NodeHymnNumber = "";
        NodeStanzas = "";
        NodePrayerKind = "fiderana";
        NodeCreedVersion = 1;
        NodeHidden = false;
    }

    private void LoadNodeEditor(LitNode node)
    {
        NodeTitle = node.Title ?? "";
        NodeType = node.Type;
        NodeHidden = node.Hidden;
        NodeNote = node.Note;

        switch (node.Type)
        {
            case LitNode.TypeHymn:
                NodeHymnBook = node.HymnBook;
                NodeHymnNumber = node.HymnNumber?.ToString() ?? "";
                NodeStanzas = string.Join(",", node.HymnStanzas);
                break;
            case LitNode.TypeBible:
                NodeReference = string.Join("; ", node.BibleRefs.Select(r => r.Label ?? r.Display));
                break;
            case LitNode.TypePrayer:
                NodePrayerKind = string.IsNullOrWhiteSpace(node.PrayerKind)
                    ? "fiderana" : node.PrayerKind;
                break;
            case LitNode.TypeCreed:
                NodeCreedVersion = node.CreedVersion ?? 1;
                break;
            default:
                NodeBody = node.Body;
                break;
        }
    }

    [RelayCommand]
    private void SaveNode()
    {
        if (SelectedRow is null) return;
        var node = SelectedRow.Node;

        node.Title = string.IsNullOrWhiteSpace(NodeTitle) ? null : NodeTitle.Trim();
        node.Type = NodeType;
        node.Hidden = NodeHidden;
        node.Origin = LitNode.OriginManual;

        switch (NodeType)
        {
            case LitNode.TypeHymn:
            {
                var stanzas = NodeStanzas
                    .Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => int.TryParse(s, out var n) ? (int?)n : null)
                    .Where(n => n is not null)
                    .Select(n => n!.Value);
                node.Payload = LitPayload.Hymn(
                    string.IsNullOrWhiteSpace(NodeHymnBook) ? "FFPM" : NodeHymnBook.Trim().ToUpperInvariant(),
                    int.TryParse(NodeHymnNumber, out var number) ? number : null,
                    stanzas);
                break;
            }
            case LitNode.TypeBible:
            {
                var refs = NodeReference
                    .Split(new[] { ';', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .SelectMany(LitorjiaRepository.ParseReading)
                    .ToList();
                node.Payload = LitPayload.Bible(refs);
                break;
            }
            case LitNode.TypePrayer:
                node.Payload = LitPayload.Prayer(NodePrayerKind, NodeNote);
                break;
            case LitNode.TypeCreed:
                node.Payload = LitPayload.Creed(NodeCreedVersion);
                break;
            default:
                node.Payload = LitPayload.Body(NodeBody);
                break;
        }

        Save();
        Status = "Voatahiry ny singa.";
    }

    [RelayCommand]
    private void AddNode()
    {
        if (SelectedProgram?.Root is null) return;

        var type = string.IsNullOrWhiteSpace(NewNodeType) ? LitNode.TypeCustom : NewNodeType;
        var node = new LitNode
        {
            Id = Guid.NewGuid().ToString(),
            Type = type,
            Title = type == LitNode.TypeHymn ? "Hira" : null,
            Origin = LitNode.OriginManual,
            Payload = type switch
            {
                LitNode.TypeHymn => LitPayload.Hymn("FFPM", null, null),
                LitNode.TypePrayer => LitPayload.Prayer("fiderana"),
                LitNode.TypeCreed => LitPayload.Creed(1),
                _ => LitPayload.Body("")
            }
        };

        var selected = SelectedRow?.Node;
        if (selected is null)
        {
            node.Position = SelectedProgram.Root.Children.Count;
            SelectedProgram.Root.Children.Add(node);
        }
        else if (selected.IsContainer)
        {
            node.Position = selected.Children.Count;
            selected.Children.Add(node);
        }
        else
        {
            var parent = SelectedProgram.Root.FindParent(selected) ?? SelectedProgram.Root;
            var index = parent.Children.IndexOf(selected);
            parent.Children.Insert(index >= 0 ? index + 1 : parent.Children.Count, node);
        }

        SelectedProgram.Root.Reassign();
        Save();
        SelectedRow = Rows.FirstOrDefault(r => r.Node.Id == node.Id);
        Status = "Nampidirina ny singa vaovao.";
    }

    [RelayCommand]
    private void DeleteNode()
    {
        if (SelectedRow is null || SelectedProgram?.Root is null) return;
        var node = SelectedRow.Node;
        if (ReferenceEquals(node, SelectedProgram.Root)) return;

        var parent = SelectedProgram.Root.FindParent(node) ?? SelectedProgram.Root;
        parent.Children.Remove(node);
        SelectedProgram.Root.Reassign();
        Save();
        SelectedRow = null;
        Status = "Voafafa ny singa.";
    }

    [RelayCommand]
    private void DuplicateNode()
    {
        if (SelectedRow is null || SelectedProgram?.Root is null) return;
        var node = SelectedRow.Node;
        var parent = SelectedProgram.Root.FindParent(node) ?? SelectedProgram.Root;
        var index = parent.Children.IndexOf(node);
        var copy = node.Clone();
        parent.Children.Insert(index >= 0 ? index + 1 : parent.Children.Count, copy);
        SelectedProgram.Root.Reassign();
        Save();
        SelectedRow = Rows.FirstOrDefault(r => r.Node.Id == copy.Id);
        Status = "Nadika ny singa.";
    }

    [RelayCommand]
    private void MoveNodeUp()
    {
        if (SelectedRow is null || SelectedProgram?.Root is null) return;
        var node = SelectedRow.Node;
        var parent = SelectedProgram.Root.FindParent(node);
        if (parent is null) return;
        var index = parent.Children.IndexOf(node);
        if (index <= 0) return;
        (parent.Children[index - 1], parent.Children[index]) =
            (parent.Children[index], parent.Children[index - 1]);
        parent.Reassign();
        SelectedProgram.Root.Reassign();
        var id = node.Id;
        Save();
        SelectedRow = Rows.FirstOrDefault(r => r.Node.Id == id);
    }

    [RelayCommand]
    private void MoveNodeDown()
    {
        if (SelectedRow is null || SelectedProgram?.Root is null) return;
        var node = SelectedRow.Node;
        var parent = SelectedProgram.Root.FindParent(node);
        if (parent is null) return;
        var index = parent.Children.IndexOf(node);
        if (index < 0 || index >= parent.Children.Count - 1) return;
        (parent.Children[index + 1], parent.Children[index]) =
            (parent.Children[index], parent.Children[index + 1]);
        SelectedProgram.Root.Reassign();
        var id = node.Id;
        Save();
        SelectedRow = Rows.FirstOrDefault(r => r.Node.Id == id);
    }

    [RelayCommand]
    private void IndentNode()
    {
        if (SelectedRow is null || SelectedProgram?.Root is null) return;
        var node = SelectedRow.Node;
        var parent = SelectedProgram.Root.FindParent(node);
        if (parent is null) return;
        var index = parent.Children.IndexOf(node);
        if (index <= 0) return;

        var newParent = parent.Children[index - 1];
        parent.Children.Remove(node);
        node.ParentId = newParent.Id;
        newParent.Children.Add(node);
        SelectedProgram.Root.Reassign();
        var id = node.Id;
        Save();
        SelectedRow = Rows.FirstOrDefault(r => r.Node.Id == id);
    }

    [RelayCommand]
    private void OutdentNode()
    {
        if (SelectedRow is null || SelectedProgram?.Root is null) return;
        var node = SelectedRow.Node;
        var parent = SelectedProgram.Root.FindParent(node);
        if (parent is null) return;
        var grandParent = SelectedProgram.Root.FindParent(parent);
        if (grandParent is null) return;

        var parentIndex = grandParent.Children.IndexOf(parent);
        parent.Children.Remove(node);
        grandParent.Children.Insert(parentIndex + 1, node);
        SelectedProgram.Root.Reassign();
        var id = node.Id;
        Save();
        SelectedRow = Rows.FirstOrDefault(r => r.Node.Id == id);
    }

    [RelayCommand]
    private void OpenSelectedNode()
    {
        if (SelectedRow is not null) _openNode(SelectedRow.Node);
    }

    [RelayCommand]
    private void ToggleHidden()
    {
        if (SelectedRow is null) return;
        SelectedRow.Node.Hidden = !SelectedRow.Node.Hidden;
        NodeHidden = SelectedRow.Node.Hidden;
        Save();
    }

    // =========================================================
    // IMPORT / EXPORT
    // =========================================================

    [ObservableProperty] private bool _isImportOpen;
    [ObservableProperty] private string _importJson = "";
    [ObservableProperty] private string _importReport = "";
    private LitorjiaJsonService.Report? _report;

    [RelayCommand]
    private void ToggleImport() => IsImportOpen = !IsImportOpen;

    [RelayCommand]
    private void ValidateImport()
    {
        _report = LitorjiaJsonService.Parse(ImportJson);
        if (!_report.Ok)
        {
            ImportReport = "Tsy mety : " + _report.Error;
            return;
        }

        var warnings = _report.Warnings.Count == 0
            ? "Tsy misy fampitandremana."
            : string.Join("\n", _report.Warnings.Take(8)
                .Select(w => $"• {w.Path} : {w.Reason}"));

        ImportReport = $"Programme : {_report.Title}\n" +
                       $"{_report.NodeCount} singa\n\n{warnings}\n\n" +
                       "Tsindrio « Ampidiro » raha mety.";
    }

    [RelayCommand]
    private void ConfirmImport()
    {
        if (_report is null || !_report.Ok || _report.Root is null)
        {
            ImportReport = "Diniho aloha ny JSON.";
            return;
        }

        var program = _repo.CreateProgram(_report.Title, _report.Date,
            _report.Template ?? Templates.FirstOrDefault()?.Id, _report.Notes);
        _report.Root.Reassign();
        program.Root = _report.Root;
        _repo.SaveTree(program, program.Root);
        ImportJson = "";
        ImportReport = "";
        _report = null;
        IsImportOpen = false;
        Refresh();
        SelectedProgram = Programs.FirstOrDefault(p => p.Id == program.Id);
        Status = "Vita ny import.";
    }

    [RelayCommand]
    private void CopyExport()
    {
        if (SelectedProgram is null) return;
        var json = LitorjiaJsonService.Export(SelectedProgram);
        ExportText = json;
        Status = "Vonona ny JSON — adikao avy eo.";
    }

    [ObservableProperty] private string _exportText = "";

    [RelayCommand]
    private async Task SaveExport()
    {
        if (SelectedProgram is null) return;
        try
        {
            var json = LitorjiaJsonService.Export(SelectedProgram);
            var folder = Path.GetDirectoryName(BibleDatabase.DefaultPath) ?? ".";
            var safe = string.Join("_", SelectedProgram.Title.Split(
                Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
            var path = Path.Combine(folder, $"fandaharana_{safe}.json");
            await File.WriteAllTextAsync(path, json);
            Status = "Voatahiry : " + path;
        }
        catch (Exception ex)
        {
            Status = "Tsy afaka nanoratra : " + ex.Message;
        }
    }
}
