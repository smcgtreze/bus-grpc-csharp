namespace BusGrpc.Maui;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();
		Routing.RegisterRoute(nameof(RoutesPage), typeof(RoutesPage));
		Routing.RegisterRoute(nameof(TranslatedRoutesPage), typeof(TranslatedRoutesPage));
	}
}
