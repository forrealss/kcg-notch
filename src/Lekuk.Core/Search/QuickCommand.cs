namespace Lekuk.Core.Search;

public enum CommandKind { Task, Reminder, Timer, Note }

/// <summary>Perintah yang diketik di kolom cari, misalnya "tugas belanja besok" atau "timer 10 menit".</summary>
/// <param name="Text">Isinya, tanpa kata perintahnya.</param>
/// <param name="Language">Bahasa kata perintahnya, yang biasanya juga bahasa isinya; kosong bila sama di beberapa bahasa.</param>
public sealed record QuickCommand(CommandKind Kind, string Text, string Language = "")
{
    // Semua bahasa berlaku sekaligus, karena banyak yang memakai tampilan Inggris tetapi menulis dalam bahasanya sendiri.
    private static readonly (string Word, CommandKind Kind, string Language)[] Words = [.. new[]
    {
        All(CommandKind.Task, "", "todo", "to do", "to-do"),
        All(CommandKind.Task, "id", "tugas", "tambah tugas", "buat tugas"),
        All(CommandKind.Task, "ms", "tugasan", "tambah tugasan"),
        All(CommandKind.Task, "en", "task", "add task", "new task"),
        All(CommandKind.Task, "es", "tarea", "añadir tarea", "nueva tarea"),
        All(CommandKind.Task, "ru", "задача", "добавить задачу", "новая задача"),
        All(CommandKind.Reminder, "id", "ingatkan", "ingatkan saya", "ingatkan aku", "ingatkan untuk", "ingatkan saya untuk", "ingatkan aku untuk", "pengingat"),
        All(CommandKind.Reminder, "ms", "peringatan"),
        All(CommandKind.Reminder, "en", "remind", "remind me", "remind me to", "reminder"),
        All(CommandKind.Reminder, "es", "recuérdame", "recuerdame", "recordatorio"),
        All(CommandKind.Reminder, "ru", "напомни", "напомни мне", "напоминание"),
        All(CommandKind.Timer, "", "timer", "set timer", "pasang timer", "pemasa", "temporizador", "таймер"),
        All(CommandKind.Note, "", "catat", "catatan", "buat catatan", "note", "new note", "nota", "anota", "заметка", "запиши"),
    }.SelectMany(w => w).OrderByDescending(w => w.Word.Length)];

    private static IEnumerable<(string Word, CommandKind Kind, string Language)> All(CommandKind kind, string language, params string[] words) => words.Select(w => (w, kind, language));

    /// <returns>Null bila bukan perintah atau isinya belum ditulis.</returns>
    public static QuickCommand? Read(string text)
    {
        text = text.Trim();
        // Yang terpanjang menang: "ingatkan saya untuk minum" bukan pengingat berjudul "saya untuk minum".
        foreach (var (word, kind, language) in Words)
        {
            if (text.Length <= word.Length || !text.StartsWith(word, StringComparison.OrdinalIgnoreCase) || text[word.Length] is not (' ' or ':')) continue;
            string rest = text[word.Length..].Trim(' ', ':');
            return rest.Length > 0 ? new(kind, rest, language) : null;
        }
        return null;
    }
}
