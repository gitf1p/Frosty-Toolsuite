using Frosty.Controls;
using Frosty.Core.Controls;
using Frosty.Core.Windows;
using FrostyEditor.Windows;
using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Input;

namespace FrostyEditor.Commands
{
    class ExportModMenuItemCommand : ICommand
    {
        public event EventHandler CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }

        public bool CanExecute(object parameter)
        {
            return (App.AssetManager != null && App.AssetManager.GetModifiedCount() != 0);
        }

        public void Execute(object parameter)
        {
            MainWindow mainWin = parameter as MainWindow;
            ModSettingsWindow win = new ModSettingsWindow(mainWin.Project);
            win.ShowDialog();

            if (win.DialogResult == true)
            {
                // ask about overwriting with Frosty's own message box instead of the system dialog's prompt
                FrostySaveFileDialog sfd = new FrostySaveFileDialog("Save Mod", "*.fbmod (Frosty Mod)|*.fbmod", "Mod", overwritePrompt: false);
                if (sfd.ShowDialog())
                {
                    string filename = sfd.FileName;

                    if (File.Exists(filename) && FrostyMessageBox.Show(Path.GetFileName(filename) + " already exists. Replace it?", "Frosty Editor", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                        return;

                    // write to a temporary file first, so a failed or cancelled export keeps the existing mod
                    string tempFilename = filename + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    Exception error = null;
                    bool cancelled = false;

                    // setup ability to cancel the process
                    CancellationTokenSource cancelToken = new CancellationTokenSource();

                    FrostyTaskWindow.Show("Saving Mod", "", (task) =>
                    {
                        try
                        {
                            // third argument is editorLaunch and must stay false for a normal export
                            mainWin.Project.WriteToMod(tempFilename, mainWin.Project.GetModSettings(), false, cancelToken.Token);
                        }
                        catch (OperationCanceledException)
                        {
                            // process was cancelled
                            cancelled = true;
                        }
                        catch (Exception ex)
                        {
                            error = ex;
                        }
                    }, showCancelButton: true, cancelCallback: (task) => cancelToken.Cancel());

                    bool exported = !cancelled && error == null;
                    if (exported)
                    {
                        try
                        {
                            if (File.Exists(filename))
                                File.Delete(filename);
                            File.Move(tempFilename, filename);
                            App.Logger.Log("Mod saved to {0}", filename);
                        }
                        catch (Exception ex)
                        {
                            error = ex;
                        }
                    }
                    else if (File.Exists(tempFilename))
                    {
                        File.Delete(tempFilename);
                    }

                    if (cancelled)
                        App.Logger.Log("Export Cancelled");

                    if (error != null)
                    {
                        App.Logger.Log("EXPORT ERROR: {0}", error);
                        string message = "The mod could not be saved:\n\n" + error.Message;
                        if (exported && File.Exists(tempFilename))
                            message += "\n\nThe new mod was kept as:\n" + tempFilename;
                        FrostyMessageBox.Show(message, "Frosty Editor");
                    }
                }
            }
        }
    }
}
