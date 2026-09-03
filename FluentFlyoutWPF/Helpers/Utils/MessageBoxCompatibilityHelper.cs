using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace FluentFlyoutWPF.Helpers.Utils;

/// <summary>
/// Provee descriptores de propiedad dinámicos para <see cref="Wpf.Ui.Controls.MessageBox"/>
/// para evitar 'System.Windows.Data Error: 40' cuando el ControlTemplate interno de
/// <see cref="Wpf.Ui.Controls.Button"/> busca propiedades de pincel como 'PressedForeground'
/// en su TemplatedParent (que en un cuadro de diálogo de Wpf.Ui es MessageBox).
/// </summary>
public static class MessageBoxCompatibilityHelper
{
    private static bool _isRegistered;
    private static readonly object _syncLock = new();

    public static void EnsureRegistered()
    {
        if (_isRegistered)
        {
            return;
        }

        lock (_syncLock)
        {
            if (_isRegistered)
            {
                return;
            }

            TypeDescriptor.AddProvider(
                new MessageBoxTypeDescriptionProvider(),
                typeof(Wpf.Ui.Controls.MessageBox));

            _isRegistered = true;
        }
    }

    private sealed class MessageBoxTypeDescriptionProvider : TypeDescriptionProvider
    {
        public MessageBoxTypeDescriptionProvider()
            : base(TypeDescriptor.GetProvider(typeof(Wpf.Ui.Controls.MessageBox)))
        {
        }

        public override ICustomTypeDescriptor GetTypeDescriptor(Type objectType, object? instance)
        {
            return new MessageBoxCustomTypeDescriptor(base.GetTypeDescriptor(objectType, instance));
        }
    }

    private sealed class MessageBoxCustomTypeDescriptor : CustomTypeDescriptor
    {
        private static readonly string[] CompatibleProperties =
        [
            "PressedForeground",
            "PressedBackground",
            "PressedBorderBrush",
            "MouseOverBackground",
            "MouseOverBorderBrush"
        ];

        public MessageBoxCustomTypeDescriptor(ICustomTypeDescriptor? parent)
            : base(parent!)
        {
        }

        public override PropertyDescriptorCollection GetProperties()
        {
            var props = new List<PropertyDescriptor>(base.GetProperties().Cast<PropertyDescriptor>());
            foreach (var propName in CompatibleProperties)
            {
                if (props.All(p => p.Name != propName))
                {
                    props.Add(new MessageBoxBrushPropertyDescriptor(propName));
                }
            }
            return new PropertyDescriptorCollection(props.ToArray());
        }

        public override PropertyDescriptorCollection GetProperties(Attribute[]? attributes)
        {
            var props = new List<PropertyDescriptor>(base.GetProperties(attributes).Cast<PropertyDescriptor>());
            foreach (var propName in CompatibleProperties)
            {
                if (props.All(p => p.Name != propName))
                {
                    props.Add(new MessageBoxBrushPropertyDescriptor(propName));
                }
            }
            return new PropertyDescriptorCollection(props.ToArray());
        }
    }

    private sealed class MessageBoxBrushPropertyDescriptor : PropertyDescriptor
    {
        private readonly string _name;

        public MessageBoxBrushPropertyDescriptor(string name)
            : base(name, null)
        {
            _name = name;
        }

        public override Type ComponentType => typeof(Wpf.Ui.Controls.MessageBox);
        public override bool IsReadOnly => true;
        public override Type PropertyType => typeof(Brush);
        public override bool CanResetValue(object component) => false;

        public override object? GetValue(object? component)
        {
            return _name switch
            {
                "PressedForeground" => Application.Current?.TryFindResource("TextFillColorSecondaryBrush") as Brush
                                       ?? ThemeResourceHelper.GetPrimaryTextSolidBrush(),
                "PressedBackground" => Application.Current?.TryFindResource("ControlFillColorTertiaryBrush") as Brush,
                "PressedBorderBrush" => Application.Current?.TryFindResource("ControlStrokeColorDefaultBrush") as Brush,
                "MouseOverBackground" => Application.Current?.TryFindResource("ControlFillColorSecondaryBrush") as Brush,
                "MouseOverBorderBrush" => Application.Current?.TryFindResource("ControlStrokeColorDefaultBrush") as Brush,
                _ => null
            };
        }

        public override void ResetValue(object component) { }
        public override void SetValue(object? component, object? value) { }
        public override bool ShouldSerializeValue(object component) => false;
    }
}
