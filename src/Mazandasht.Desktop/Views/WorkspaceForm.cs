using System;
using System.Windows;
using System.Windows.Controls;

namespace Mazandasht.Desktop.Views
{
    public class WorkspaceForm : UserControl
    {
        public event Action Saved;
        protected void Complete() { Saved?.Invoke(); }

        protected void OpenRelated(string title, WorkspaceForm form, Action afterSave)
        {
            ((MainWindow)Window.GetWindow(this)).OpenEditor(title, form, afterSave);
        }
    }
}
