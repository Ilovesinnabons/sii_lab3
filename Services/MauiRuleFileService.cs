namespace FuzzyLab.Services;

/// <summary>Реализация для MAUI: файлы из пакета приложения и системный диалог выбора файла.</summary>
public sealed class MauiRuleFileService : IRuleFileService
{
    public async Task<string> ReadBundledAsync(string fileName)
    {
        using var stream = await FileSystem.Current.OpenAppPackageFileAsync(fileName);
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync();
    }

    public async Task<(string name, string text)?> PickAsync()
    {
        var result = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Файл базы правил (.txt)" });
        if (result == null) return null;
        using var stream = await result.OpenReadAsync();
        using var reader = new StreamReader(stream);
        return (result.FileName, await reader.ReadToEndAsync());
    }
}
