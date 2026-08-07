using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.App.ViewModels;

public sealed record ProductPropertyOptionViewModel(string Id, string Text, bool Disabled)
{
    public string DisplayText => Disabled ? $"{Text}（当前不可购买）" : Text;
}

public sealed class ProductPropertyGroupViewModel : INotifyPropertyChanged
{
    private readonly Action _selectionChanged;
    private ProductPropertyOptionViewModel? _selectedOption;

    public ProductPropertyGroupViewModel(ProductPropertyGroup group, Action selectionChanged)
    {
        Key = group.Key;
        Name = group.Name;
        _selectionChanged = selectionChanged;
        foreach (var option in group.Options.Where(option => !option.Disabled))
        {
            Options.Add(new ProductPropertyOptionViewModel(option.Id, option.Text, option.Disabled));
        }

        var selected = group.Options.Where(option => option.Selected && !option.Disabled).ToList();
        if (selected.Count == 1)
        {
            _selectedOption = Options.Single(option => option.Id == selected[0].Id && option.Text == selected[0].Text);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Key { get; }

    public string Name { get; }

    public ObservableCollection<ProductPropertyOptionViewModel> Options { get; } = [];

    public bool HasOptions => Options.Count > 0;

    public ProductPropertyOptionViewModel? SelectedOption
    {
        get => _selectedOption;
        set
        {
            if (Equals(_selectedOption, value))
            {
                return;
            }

            _selectedOption = value;
            OnPropertyChanged();
            _selectionChanged();
        }
    }

    public ProductPropertySelection? ToSelection() => SelectedOption is null
        ? null
        : new ProductPropertySelection(Key, Name, SelectedOption.Id, SelectedOption.Text);

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
