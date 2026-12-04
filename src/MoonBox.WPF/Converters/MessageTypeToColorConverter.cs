using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows.Data;
using MoonBox.WPF.Models;

namespace MoonBox.WPF.Converters
{
    internal class MessageTypeToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not MessageType messagetype)
            {
                return System.Windows.DependencyProperty.UnsetValue;
            }

            switch (messagetype)
            {
                case MessageType.Error:
                    return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(255,255,40,40));
                case MessageType.Warning:
                    return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(255, 255, 165, 0));
                case MessageType.Success:
                    return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(255, 0,255,0));
                default:
                    return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(255, 240,240,240));
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
