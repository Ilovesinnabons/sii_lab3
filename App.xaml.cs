namespace FuzzyLab;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(new MainPage()) { Title = "ЛР3. Нечёткий логический вывод", Width = 1400, Height = 900 };
}
