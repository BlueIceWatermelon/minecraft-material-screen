using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace MaterialScreen
{
    /// <summary>One aggregated material entry read from a Litematica export.</summary>
    public sealed class MaterialItem
    {
        public string Name { get; set; }
        public long Total { get; set; }

        public MaterialItem()
        {
        }

        public MaterialItem(string name, long total)
        {
            Name = name;
            Total = total;
        }
    }

    /// <summary>The parsed contents of one material-list TXT file.</summary>
    public sealed class ParsedMaterialList
    {
        public string Title { get; set; }
        public List<MaterialItem> Items { get; set; }

        public ParsedMaterialList()
        {
            Title = string.Empty;
            Items = new List<MaterialItem>();
        }
    }

    /// <summary>A row shown on the small screen. IsChecked drives both the shadow look and the tick.</summary>
    public sealed class MaterialRow : INotifyPropertyChanged
    {
        private readonly string _name;
        private readonly long _total;
        private bool _isChecked;
        private bool _isSelected;
        private string _iconPath;

        public event PropertyChangedEventHandler PropertyChanged;

        public MaterialRow(string name, long total, bool isChecked)
        {
            _name = name;
            _total = total;
            _isChecked = isChecked;
        }

        public string Name
        {
            get { return _name; }
        }

        public long Total
        {
            get { return _total; }
        }

        public string TotalText
        {
            get { return _total.ToString(CultureInfo.InvariantCulture); }
        }

        public string StackText
        {
            get { return MaterialQueue.FormatStacks(_total); }
        }

        public string IconPath
        {
            get { return _iconPath; }
            set
            {
                if (string.Equals(_iconPath, value, StringComparison.Ordinal))
                {
                    return;
                }

                _iconPath = value;
                OnPropertyChanged("IconPath");
            }
        }

        public bool IsChecked
        {
            get { return _isChecked; }
            set
            {
                if (_isChecked == value)
                {
                    return;
                }

                _isChecked = value;
                OnPropertyChanged("IsChecked");
                OnPropertyChanged("CheckToolTip");
                OnPropertyChanged("CheckAutomationName");
            }
        }

        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (_isSelected == value)
                {
                    return;
                }

                _isSelected = value;
                OnPropertyChanged("IsSelected");
            }
        }

        public string CheckToolTip
        {
            get { return _isChecked ? "取消勾选，并排到队尾" : "打勾，并排到队尾"; }
        }

        public string CheckAutomationName
        {
            get { return (_isChecked ? "取消勾选 " : "勾选 ") + _name; }
        }

        public string IgnoreAutomationName
        {
            get { return "忽略 " + _name; }
        }

        public string CancelIgnoreAutomationName
        {
            get { return "取消忽略 " + _name; }
        }

        public string RestoreCheckToolTip
        {
            get { return "打勾并放回主列表（已完成）"; }
        }

        public string RestoreCheckAutomationName
        {
            get { return "打勾并放回主列表 " + _name; }
        }

        private void OnPropertyChanged(string propertyName)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs(propertyName));
            }
        }
    }

    /// <summary>The persisted active queue, checked names and ignored queue for one TXT file.</summary>
    public sealed class FileProgress
    {
        public List<string> Queue { get; set; }
        public List<string> Checked { get; set; }
        public List<string> Ignored { get; set; }

        public FileProgress()
        {
            Queue = new List<string>();
            Checked = new List<string>();
            Ignored = new List<string>();
        }
    }

    /// <summary>Small JSON document kept in the current user's local app data folder.</summary>
    public sealed class AppState
    {
        public int Version { get; set; }
        public string LastFolder { get; set; }
        public string LastFile { get; set; }
        // Runtime-only: always-on-top deliberately resets to false on every launch.
        [System.Web.Script.Serialization.ScriptIgnore]
        public bool Topmost { get; set; }
        public bool ShortcutCreated { get; set; }
        // Null until a placement has been captured; older state documents simply leave these unset.
        public double? WindowLeft { get; set; }
        public double? WindowTop { get; set; }
        public double? WindowWidth { get; set; }
        public double? WindowHeight { get; set; }
        public int PinHotkeyModifiers { get; set; }
        public int PinHotkeyKey { get; set; }
        public int ListUpModifiers { get; set; }
        public int ListUpKey { get; set; }
        public int ListDownModifiers { get; set; }
        public int ListDownKey { get; set; }
        public int ListCheckModifiers { get; set; }
        public int ListCheckKey { get; set; }
        public int ListIgnoreModifiers { get; set; }
        public int ListIgnoreKey { get; set; }
        public Dictionary<string, FileProgress> Files { get; set; }

        public AppState()
        {
            Version = 2;
            PinHotkeyKey = HotkeyConfig.DefaultVirtualKey;
            ListUpKey = HotkeyConfig.DefaultListUpKey;
            ListDownKey = HotkeyConfig.DefaultListDownKey;
            ListCheckKey = HotkeyConfig.DefaultListCheckKey;
            ListIgnoreKey = HotkeyConfig.DefaultListIgnoreKey;
            Files = new Dictionary<string, FileProgress>(StringComparer.OrdinalIgnoreCase);
        }

        public void NormalizeListShortcuts()
        {
            ListUpModifiers = (int)HotkeyConfig.NormalizeModifiers(ListUpModifiers);
            ListDownModifiers = (int)HotkeyConfig.NormalizeModifiers(ListDownModifiers);
            ListCheckModifiers = (int)HotkeyConfig.NormalizeModifiers(ListCheckModifiers);
            ListIgnoreModifiers = (int)HotkeyConfig.NormalizeModifiers(ListIgnoreModifiers);
            ListUpKey = HotkeyConfig.NormalizeListVirtualKey(ListUpKey, HotkeyConfig.DefaultListUpKey);
            ListDownKey = HotkeyConfig.NormalizeListVirtualKey(ListDownKey, HotkeyConfig.DefaultListDownKey);
            ListCheckKey = HotkeyConfig.NormalizeListVirtualKey(ListCheckKey, HotkeyConfig.DefaultListCheckKey);
            ListIgnoreKey = HotkeyConfig.NormalizeListVirtualKey(ListIgnoreKey, HotkeyConfig.DefaultListIgnoreKey);
        }
    }
}
