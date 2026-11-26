using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using BaibolyDesktop.Models;

namespace BaibolyDesktop.Services;

/// <summary>
/// Sauvegarde locale de la conversation IA (équivalent ChatHistoryDbHelper
/// côté mobile) : on garde les échanges d'une session à l'autre dans un
/// fichier JSON du dossier utilisateur.
/// </summary>
public class ChatHistoryService
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BaibolyDesktop");

    private static readonly string FilePath = Path.Combine(Folder, "ai-chat.json");

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public List<ChatMessage> Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new List<ChatMessage>();
            var json = File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize<List<ChatMessage>>(json, Options)
                   ?? new List<ChatMessage>();
        }
        catch
        {
            return new List<ChatMessage>();
        }
    }

    public void Save(IEnumerable<ChatMessage> messages)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(messages, Options));
        }
        catch
        {
            // L'historique de chat ne doit jamais bloquer la discussion.
        }
    }

    public void Clear()
    {
        try
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
        }
        catch
        {
            // Silencieux : même comportement que le mobile hors-ligne.
        }
    }
}
