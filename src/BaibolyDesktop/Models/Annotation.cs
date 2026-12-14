namespace BaibolyDesktop.Models;

/// <summary>
/// Annotation d'un mot dans un verset (table bible_annotations), miroir de
/// com.fa.baiboly.models.Annotation. Un mot est repéré par ses positions
/// (start/end) dans le texte du verset tel qu'il est en base.
/// </summary>
public class Annotation
{
    public int Id { get; set; }
    public string Word { get; set; } = "";
    public string Text { get; set; } = "";
    public int StartPosition { get; set; }
    public int EndPosition { get; set; }
}