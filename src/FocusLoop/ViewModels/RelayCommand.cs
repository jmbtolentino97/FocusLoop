using System.Windows.Input;

namespace FocusLoop.ViewModels;

/// <summary>Always-executable command. Availability is expressed through bound visibility instead.</summary>
public sealed class RelayCommand(Action execute) : ICommand
{
    event EventHandler? ICommand.CanExecuteChanged { add { } remove { } }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => execute();
}
