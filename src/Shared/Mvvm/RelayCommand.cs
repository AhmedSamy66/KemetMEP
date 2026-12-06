using System;
using System.Windows.Input;

namespace KemetUI.Mvvm
{
    /// <summary>
    /// ICommand for buttons: an action plus an optional "can it run now" test.
    /// WPF re-checks CanExecute automatically on user input; a view model that changes state from a background
    /// operation calls <see cref="RaiseCanExecuteChanged"/> on its commands.
    /// </summary>
    internal sealed class RelayCommand : ICommand
    {
        private readonly Action<object> _execute;
        private readonly Func<object, bool> _canExecute;
        private EventHandler _canExecuteChanged;

        public RelayCommand(Action execute, Func<bool> canExecute = null)
            : this(WrapExecute(execute), WrapCanExecute(canExecute))
        {
        }

        public RelayCommand(Action<object> execute, Func<object, bool> canExecute = null)
        {
            if (execute == null) throw new ArgumentNullException("execute");
            _execute = execute;
            _canExecute = canExecute;
        }

        public event EventHandler CanExecuteChanged
        {
            add
            {
                _canExecuteChanged += value;
                CommandManager.RequerySuggested += value;
            }
            remove
            {
                _canExecuteChanged -= value;
                CommandManager.RequerySuggested -= value;
            }
        }

        public bool CanExecute(object parameter)
        {
            return _canExecute == null || _canExecute(parameter);
        }

        public void Execute(object parameter)
        {
            _execute(parameter);
        }

        /// <summary>Tells the buttons bound to this command to ask CanExecute again.</summary>
        public void RaiseCanExecuteChanged()
        {
            EventHandler handler = _canExecuteChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private static Action<object> WrapExecute(Action execute)
        {
            if (execute == null) throw new ArgumentNullException("execute");
            return parameter => execute();
        }

        private static Func<object, bool> WrapCanExecute(Func<bool> canExecute)
        {
            return canExecute == null ? (Func<object, bool>)null : parameter => canExecute();
        }
    }
}
