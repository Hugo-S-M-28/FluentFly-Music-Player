using System;
using System.ComponentModel;
using System.Threading;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using FluentFlyoutWPF.Helpers.Utils;
using Xunit;

namespace FluentFlyout.Tests;

public class MessageBoxCompatibilityTests
{
    [Fact]
    public void EnsureRegistered_AddsBrushPropertiesToMessageBox()
    {
        MessageBoxCompatibilityHelper.EnsureRegistered();

        var properties = TypeDescriptor.GetProperties(typeof(Wpf.Ui.Controls.MessageBox));

        string[] expectedProperties =
        [
            "PressedForeground",
            "PressedBackground",
            "PressedBorderBrush",
            "MouseOverBackground",
            "MouseOverBorderBrush"
        ];

        foreach (var propName in expectedProperties)
        {
            var propDesc = properties[propName];
            Assert.NotNull(propDesc);
            Assert.Equal(typeof(Brush), propDesc.PropertyType);
            Assert.True(propDesc.IsReadOnly);
        }
    }

    [Fact]
    public void BindingExpression_PressedForegroundOnMessageBox_EvaluatesSuccessfullyWithoutErrors()
    {
        Exception? threadException = null;

        var thread = new Thread(() =>
        {
            try
            {
                MessageBoxCompatibilityHelper.EnsureRegistered();

                var messageBox = new Wpf.Ui.Controls.MessageBox();
                var button = new Button();

                var binding = new Binding("PressedForeground")
                {
                    Source = messageBox
                };

                BindingOperations.SetBinding(button, Control.ForegroundProperty, binding);

                var bindingExpr = BindingOperations.GetBindingExpression(button, Control.ForegroundProperty);
                Assert.NotNull(bindingExpr);
                Assert.False(bindingExpr.HasError);
                Assert.Equal(BindingStatus.Active, bindingExpr.Status);
            }
            catch (Exception ex)
            {
                threadException = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (threadException != null)
        {
            throw new AggregateException("STA test failed", threadException);
        }
    }

    [Fact]
    public void BrushPropertyDescriptors_GetValue_DoesNotThrow()
    {
        MessageBoxCompatibilityHelper.EnsureRegistered();

        var properties = TypeDescriptor.GetProperties(typeof(Wpf.Ui.Controls.MessageBox));
        string[] testProperties =
        [
            "PressedForeground",
            "PressedBackground",
            "PressedBorderBrush",
            "MouseOverBackground",
            "MouseOverBorderBrush"
        ];

        foreach (var name in testProperties)
        {
            var prop = properties[name];
            Assert.NotNull(prop);
            // Calling GetValue should not throw
            var value = prop.GetValue(null);
            if (value != null)
            {
                Assert.IsAssignableFrom<Brush>(value);
            }
        }
    }
}
