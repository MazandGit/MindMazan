using System;
using System.Windows.Controls;

namespace Mazandasht.Desktop.Views
{
    public class DeskPage : UserControl
    {
        public event EventHandler CloseRequested;
        protected void Close() { CloseRequested?.Invoke(this, EventArgs.Empty); }
    }
}