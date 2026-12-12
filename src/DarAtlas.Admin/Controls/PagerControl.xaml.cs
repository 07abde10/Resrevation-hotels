using System.Windows;
using System.Windows.Controls;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core.Services;

namespace DarAtlas.Admin.Controls;

public partial class PagerControl : UserControl
{
    private bool _ready;

    public PagerControl()
    {
        InitializeComponent();
        _ready = true;
    }

    public ListState? State { get; set; }

    /// <summary>Raised when the page or the page size changes.</summary>
    public event Action? Changed;

    public void Update<T>(PagedResult<T> result)
    {
        Summary.Text = result.Total == 0
            ? "Aucun résultat"
            : $"{result.From}–{result.To} sur {result.Total}";
        PageText.Text = $"{result.Page} / {result.TotalPages}";
        PrevButton.IsEnabled = result.HasPrevious;
        NextButton.IsEnabled = result.HasNext;
        if (State is not null) State.Page = result.Page;
    }

    private void Prev_Click(object sender, RoutedEventArgs e)
    {
        if (State is null) return;
        State.Page--;
        Changed?.Invoke();
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        if (State is null) return;
        State.Page++;
        Changed?.Invoke();
    }

    private void SizeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || State is null) return;
        if (SizeBox.SelectedItem is ComboBoxItem item && int.TryParse(item.Content?.ToString(), out var size))
        {
            State.PageSize = size;
            State.Page = 1;
            Changed?.Invoke();
        }
    }
}
