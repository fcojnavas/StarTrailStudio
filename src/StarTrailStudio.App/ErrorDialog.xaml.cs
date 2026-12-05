using System.Windows;

namespace StarTrailStudio.App;

public partial class ErrorDialog : Window
{
    public ErrorDialog(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        InitializeComponent();
        DetailsTextBox.Text = exception.ToString();
    }

    private void CopyDetails(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(DetailsTextBox.Text);
            CopyConfirmation.Visibility = Visibility.Visible;
        }
        catch (Exception)
        {
            DetailsTextBox.Focus();
            DetailsTextBox.SelectAll();
        }
    }

    private void CloseDialog(object sender, RoutedEventArgs e) => Close();
}
