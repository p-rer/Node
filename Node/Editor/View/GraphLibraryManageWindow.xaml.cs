using System.Windows;
using Node.Editor.ViewModel;

namespace Node.Editor.View;

public partial class GraphLibraryManageWindow : Window
{
    public GraphLibraryManageWindow(GraphLibraryViewModel? viewModel = null)
    {
        InitializeComponent();
        DataContext = viewModel ?? GraphLibraryViewModel.Current;
    }
}
