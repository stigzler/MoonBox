using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using MoonBox.WPF.Resources;
using Unbroken.LaunchBox.Plugins;

namespace MoonBox.WPF.Plugins
{
    /// <summary>
    /// Represents the MoonBox item shown in the system menu.
    /// </summary>
    internal class SystemMenuItemLb : ISystemMenuItemPlugin
    {
        string ISystemMenuItemPlugin.Caption => "MoonBox";

        Image ISystemMenuItemPlugin.IconImage => AppResources.Icon32;

        bool ISystemMenuItemPlugin.ShowInLaunchBox => true;

        bool ISystemMenuItemPlugin.ShowInBigBox => false; 

        bool ISystemMenuItemPlugin.AllowInBigBoxWhenLocked => false;

        void ISystemMenuItemPlugin.OnSelected()
        {
            PluginHost.Instance.ShowAdminWindow();
        }
    }
}
