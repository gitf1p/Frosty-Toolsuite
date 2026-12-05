using Frosty.Core.Attributes;
using FrostySdk.Interfaces;
using System;
using System.ComponentModel;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;

namespace FrostyCore
{
    public class FrostyLogger : ILogger, INotifyPropertyChanged
    {
        // The log TextBox is re-assigned the whole string on every update, so keep it bounded.
        private const int MaxLogLength = 64 * 1024;

        public string LogText { get { lock (sb) return sb.ToString(); } }
        private readonly StringBuilder sb = new StringBuilder();

        // Coalescing flag for deferred PropertyChanged notifications.
        private bool pendingNotify = false;

        public void Log(string text, params object[] vars)
        {
            Assembly assembly = Assembly.GetCallingAssembly();
            string category = "[Core] ";
            var attr = assembly.GetCustomAttribute<PluginDisplayNameAttribute>();

            if (attr != null)
                category = "[" + attr.DisplayName + "] ";

            Append(string.Format("[" + DateTime.Now.ToLongTimeString() + "]: " + category + text, vars));
        }

        public void LogWarning(string text, params object[] vars)
        {
            Assembly assembly = Assembly.GetCallingAssembly();
            string category = "[Core] ";
            var attr = assembly.GetCustomAttribute<PluginDisplayNameAttribute>();

            if (attr != null)
                category = "[" + attr.DisplayName + "] ";

            Append(string.Format("[" + DateTime.Now.ToLongTimeString() + "]: " + category + "(WARNING) " + text, vars));
        }

        public void LogError(string text, params object[] vars)
        {
            Assembly assembly = Assembly.GetCallingAssembly();
            string category = "[Core] ";
            var attr = assembly.GetCustomAttribute<PluginDisplayNameAttribute>();

            if (attr != null)
                category = "[" + attr.DisplayName + "] ";

            Append(string.Format("[" + DateTime.Now.ToLongTimeString() + "]: " + category + "(ERROR) " + text, vars));
        }

        private void Append(string line)
        {
            lock (sb)
            {
                sb.AppendLine(line);
                if (sb.Length > MaxLogLength)
                {
                    // drop the oldest half, then cut forward to the next line break
                    sb.Remove(0, sb.Length - MaxLogLength / 2);
                    int i = 0;
                    while (i < sb.Length && sb[i] != '\n')
                        i++;
                    if (i < sb.Length - Environment.NewLine.Length)
                        sb.Remove(0, i + 1);
                }

                if (pendingNotify)
                    return;
                pendingNotify = true;
            }

            // Always post to the UI dispatcher. Dispatcher.CurrentDispatcher on a worker
            // thread is never pumped, which would leave pendingNotify stuck at true.
            Dispatcher dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
            dispatcher.BeginInvoke(new Action(() =>
            {
                lock (sb)
                    pendingNotify = false;
                RaisePropertyChanged("LogText");
            }), DispatcherPriority.Background);
        }

        public void AddBinding(UIElement elementToBind, DependencyProperty propertyToBind)
        {
            Binding b = new Binding("LogText")
            {
                Source = this,
                Mode = BindingMode.OneWay
            };

            BindingOperations.SetBinding(elementToBind, propertyToBind, b);
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void RaisePropertyChanged(string name)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}