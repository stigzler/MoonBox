using iNKORE.UI.WPF.Modern.Common.IconKeys;
using MoonBox.WPF.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Data;

namespace MoonBox.WPF.Converters
{
    internal class MessageTypeToIconConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // WPF passes DependencyProperty.UnsetValue while the path is unresolved (e.g. DataContext not set yet),
            // so an unguarded cast here would throw and silently break the binding.
            if (value is not MessageType messagetype)
            {
                return DependencyProperty.UnsetValue;
            }

            switch (messagetype)
            {
                case MessageType.Error:
                    return SegoeFluentIcons.Error;
                case MessageType.Warning:
                    return SegoeFluentIcons.Warning;
                case MessageType.Success:
                    return SegoeFluentIcons.Info;
                case MessageType.None:
                    return null;
                default:
                    return SegoeFluentIcons.Info;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
