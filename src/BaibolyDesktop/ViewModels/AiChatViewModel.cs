using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using BaibolyDesktop.Models;
using BaibolyDesktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Discussion IA du PC : conversation continue, historique restauré au
/// démarrage et réponses Markdown. Reprend AiExplanationActivity côté
/// mobile, avec une mise en page adaptée à une fenêtre de bureau.
/// </summary>
public partial class AiChatViewModel : ObservableObject
{
    private readonly GeminiExplanationService _ai = new();
    private readonly ChatHistoryService _store = new();
    private bool _sending;

    [ObservableProperty] private string _draft = "";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _status = "";

    public ObservableCollection<ChatMessage> Messages { get; } = new();

    public bool HasMessages => Messages.Count > 0;
    public bool IsEmpty => Messages.Count == 0;
    public bool HasStatus => Status.Length > 0;
    public bool IsConfigured => _ai.IsConfigured;
    public bool ShowKeyHelp => !_ai.IsConfigured;

    public string EngineLabel => _ai.IsConfigured
        ? "Gemini - historique local"
        : "GEMINI_API_KEY tsy voafaritra";

    public AiChatViewModel()
    {
        Restore();
    }

    private void Restore()
    {
        var saved = _store.Load();
        foreach (var message in saved)
            Messages.Add(message);

        OnMessagesChanged();

        // On ne réinjecte que les paires complètes dans le transcript.
        var exchanges = new List<(string, string)>();
        for (var i = 0; i < saved.Count - 1; i++)
        {
            if (saved[i].Role == "user" && saved[i + 1].Role == "assistant")
            {
                exchanges.Add((saved[i].Text, saved[i + 1].Text));
                i++;
            }
        }
        _ai.RestoreConversation(exchanges);
    }

    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(HasStatus));

    private void OnMessagesChanged()
    {
        OnPropertyChanged(nameof(HasMessages));
        OnPropertyChanged(nameof(IsEmpty));
    }

    private void Persist()
    {
        // On borne le fichier : les 200 derniers messages suffisent.
        var kept = Messages.Skip(Math.Max(0, Messages.Count - 200)).ToList();
        _store.Save(kept);
    }

    [RelayCommand]
    private async Task SendAsync()
    {
        var text = Draft.Trim();
        if (text.Length == 0 || _sending) return;
        Draft = "";
        await AskAsync(text);
    }

    /// <summary>Envoi direct (menu d'un verset, bouton « Expliquer »).</summary>
    public async Task AskAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || _sending) return;
        _sending = true;
        IsBusy = true;
        Status = "";

        Add("user", text);
        OnPropertyChanged(nameof(HasMessages));

        try
        {
            var answer = await _ai.ExplainAsync(text);
            Add("assistant", answer ?? "Tsy nahazo valiny — tsy nisy modely nandeha.");
            Persist();
        }
        catch (Exception ex)
        {
            Status = "Erreur IA : " + ex.Message;
        }
        finally
        {
            _sending = false;
            IsBusy = false;
        }
    }

    private void Add(string role, string text)
    {
        Messages.Add(new ChatMessage
        {
            Role = role,
            Text = text,
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        });
        OnMessagesChanged();
    }

    /// <summary>Les suggestions de départ, comme les puces de l'écran mobile.</summary>
    public string[] Suggestions { get; } =
    {
        "Explique-moi le Psaume 23 verset par verset.",
        "Quel est le contexte historique de Matthieu 5 ?",
        "Aide-moi à préparer une méditation sur Jean 3:16."
    };

    [RelayCommand]
    private async Task Suggest(string? text) => await AskAsync(text ?? "");

    /// <summary>Nouvelle conversation : efface l'historique et le transcript.</summary>
    [RelayCommand]
    private void NewConversation()
    {
        if (_sending) return;
        Messages.Clear();
        OnMessagesChanged();
        _store.Clear();
        _ai.ResetConversation();
        Status = "";
    }

    /// <summary>Copie toute la conversation dans le presse-papiers.</summary>
    public string BuildTranscript()
    {
        return string.Join("\n\n", Messages.Select(m =>
            (m.Role == "user" ? "Moi : " : "IA : ") + m.Text));
    }
}
