namespace FuzzyLab.Services;

/// <summary>Доступ к текстовым файлам баз правил.</summary>
public interface IRuleFileService
{
    /// <summary>Прочитать файл, поставляемый вместе с программой (Resources/Raw).</summary>
    Task<string> ReadBundledAsync(string fileName);

    /// <summary>Открыть диалог выбора файла; null, если пользователь отказался.</summary>
    Task<(string name, string text)?> PickAsync();
}
