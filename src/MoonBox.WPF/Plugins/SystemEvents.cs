using System;
using System.Collections.Generic;
using System.Text;
using Unbroken.LaunchBox.Plugins;

namespace MoonBox.WPF.Plugins
{
    internal class SystemEvents : ISystemEventsPlugin
    {
        public void OnEventRaised(string eventType)
        {
            PluginHost.Instance.LaunchboxEventReceived(eventType);
        }
    }
}
