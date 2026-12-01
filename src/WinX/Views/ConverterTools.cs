using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinX.Helpers;

namespace WinX.Views;

// ==================== כלי תמונות ====================
public sealed class ImageToolsPage : ToolPage
{
    protected override string ToolId => "imagetools";
    private readonly List<string> _files = new();
    private readonly TextBlock _count = new() { Opacity = 0.7 };
    private readonly NumberBox _maxW = new() { Header = "רוחב מרבי (px, 0 = ללא)", Value = 1920, Width = 200 };
    private readonly ComboBox _format = new() { Header = "פורמט יעד", MinWidth = 160 };
    private readonly TextBlock _status = new() { Opacity = 0.8 };

    protected override void BuildContent(StackPanel root)
    {
        _format.Items.Add("JPG"); _format.Items.Add("PNG"); _format.Items.Add("BMP"); _format.Items.Add("שמור מקורי");
        _format.SelectedIndex = 0;

        var pick = new Button { Content = "בחר תמונות" };
        pick.Click += async (_, _) =>
        {
            var files = await PickerHelper.PickFilesAsync(".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tiff", ".webp");
            _files.Clear(); _files.AddRange(files.Select(f => f.Path));
            _count.Text = $"{_files.Count} תמונות נבחרו";
        };
        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { pick, _count } });

        var opts = new StackPanel { Spacing = 10 };
        opts.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { _maxW, _format } });
        root.Children.Add(Ui.Card(opts, "הגדרות המרה"));

        var run = new Button { Content = "עבד ושמור בתיקיית יעד" };
        run.Click += async (_, _) => await Process_();
        root.Children.Add(run);
        root.Children.Add(_status);
    }

    private async System.Threading.Tasks.Task Process_()
    {
        if (_files.Count == 0) { _status.Text = "לא נבחרו תמונות."; return; }
        var dst = await PickerHelper.PickFolderAsync();
        if (dst == null) return;
        int ok = 0, fail = 0;
        await System.Threading.Tasks.Task.Run(() =>
        {
            foreach (var path in _files)
            {
                try { ProcessOne(path, dst.Path); ok++; } catch { fail++; }
            }
        });
        _status.Text = $"הושלם: {ok} הצליחו, {fail} נכשלו. התיקייה: {dst.Path}";
    }

    private void ProcessOne(string path, string dstDir)
    {
        using var src = new Bitmap(path);
        int maxW = (int)_maxW.Value;
        Bitmap outBmp = src;
        bool resized = false;
        if (maxW > 0 && src.Width > maxW)
        {
            int h = (int)(src.Height * (maxW / (double)src.Width));
            outBmp = new Bitmap(src, new Size(maxW, h));
            resized = true;
        }
        var (ext, fmt) = _format.SelectedIndex switch
        {
            1 => (".png", ImageFormat.Png),
            2 => (".bmp", ImageFormat.Bmp),
            3 => (Path.GetExtension(path), GuessFormat(path)),
            _ => (".jpg", ImageFormat.Jpeg)
        };
        var name = Path.GetFileNameWithoutExtension(path) + "_winx" + ext;
        outBmp.Save(Path.Combine(dstDir, name), fmt);
        if (resized) outBmp.Dispose();
    }

    private static ImageFormat GuessFormat(string path) => Path.GetExtension(path).ToLower() switch
    { ".png" => ImageFormat.Png, ".bmp" => ImageFormat.Bmp, _ => ImageFormat.Jpeg };
}

// ==================== ממיר יחידות וטקסט ====================
public sealed class ConverterPage : ToolPage
{
    protected override string ToolId => "converter";
    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(BaseConverter());
        root.Children.Add(Base64Tool());
        root.Children.Add(TextTools());
        root.Children.Add(TimeTool());
    }

    private Border BaseConverter()
    {
        var input = new TextBox { Header = "מספר עשרוני", Width = 240 };
        var outp = new TextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        input.TextChanged += (_, _) =>
        {
            if (long.TryParse(input.Text, out var v))
                outp.Text = $"בינארי: {Convert.ToString(v, 2)}\nהקסדצימלי: {Convert.ToString(v, 16).ToUpper()}\nאוקטלי: {Convert.ToString(v, 8)}";
            else outp.Text = "הזן מספר שלם תקין.";
        };
        var sp = new StackPanel { Spacing = 8 }; sp.Children.Add(input); sp.Children.Add(outp);
        return Ui.Card(sp, "המרת בסיסי ספירה");
    }

    private Border Base64Tool()
    {
        var input = new TextBox { Header = "טקסט", AcceptsReturn = true, Height = 70, TextWrapping = TextWrapping.Wrap };
        var outp = new TextBox { Header = "תוצאה", AcceptsReturn = true, Height = 70, TextWrapping = TextWrapping.Wrap, IsReadOnly = true };
        var enc = new Button { Content = "קודד Base64" };
        enc.Click += (_, _) => { try { outp.Text = Convert.ToBase64String(Encoding.UTF8.GetBytes(input.Text)); } catch { } };
        var dec = new Button { Content = "פענח Base64" };
        dec.Click += (_, _) => { try { outp.Text = Encoding.UTF8.GetString(Convert.FromBase64String(input.Text.Trim())); } catch { outp.Text = "קלט Base64 לא תקין."; } };
        var copy = new Button { Content = "העתק" };
        copy.Click += (_, _) => Ui.CopyToClipboard(outp.Text);
        var sp = new StackPanel { Spacing = 8 };
        sp.Children.Add(input);
        sp.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { enc, dec, copy } });
        sp.Children.Add(outp);
        return Ui.Card(sp, "קידוד Base64");
    }

    private Border TextTools()
    {
        var input = new TextBox { Header = "טקסט", AcceptsReturn = true, Height = 70, TextWrapping = TextWrapping.Wrap };
        var info = new TextBlock { Opacity = 0.8 };
        input.TextChanged += (_, _) =>
        {
            var t = input.Text;
            int words = t.Split(new[] { ' ', '\n', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries).Length;
            info.Text = $"תווים: {t.Length} · מילים: {words} · שורות: {t.Split('\n').Length}";
        };
        var upper = new Button { Content = "אותיות גדולות" };
        upper.Click += (_, _) => input.Text = input.Text.ToUpperInvariant();
        var lower = new Button { Content = "אותיות קטנות" };
        lower.Click += (_, _) => input.Text = input.Text.ToLowerInvariant();
        var reverse = new Button { Content = "היפוך" };
        reverse.Click += (_, _) => input.Text = new string(input.Text.Reverse().ToArray());
        var sp = new StackPanel { Spacing = 8 };
        sp.Children.Add(input); sp.Children.Add(info);
        sp.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { upper, lower, reverse } });
        return Ui.Card(sp, "כלי טקסט");
    }

    private Border TimeTool()
    {
        var input = new TextBox { Header = "Unix Timestamp (שניות)", Width = 240 };
        var outp = new TextBlock { IsTextSelectionEnabled = true };
        input.TextChanged += (_, _) =>
        {
            if (long.TryParse(input.Text, out var v))
                outp.Text = DateTimeOffset.FromUnixTimeSeconds(v).LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss");
            else outp.Text = "";
        };
        var now = new Button { Content = "כעת" };
        now.Click += (_, _) => input.Text = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var sp = new StackPanel { Spacing = 8 };
        sp.Children.Add(input); sp.Children.Add(now); sp.Children.Add(outp);
        return Ui.Card(sp, "המרת זמן");
    }
}

// ==================== כלי אבטחה ====================
public sealed class SecurityToolsPage : ToolPage
{
    protected override string ToolId => "security";
    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(PasswordGen());
        root.Children.Add(HashTool());
        root.Children.Add(CryptoTool());
    }

    private Border PasswordGen()
    {
        var len = new NumberBox { Header = "אורך", Value = 16, Width = 120, Minimum = 4, Maximum = 128 };
        var sym = new CheckBox { Content = "תווים מיוחדים", IsChecked = true };
        var dig = new CheckBox { Content = "ספרות", IsChecked = true };
        var outp = new TextBox { IsReadOnly = true, FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas") };
        var gen = new Button { Content = "צור סיסמה" };
        gen.Click += (_, _) =>
        {
            string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz";
            if (dig.IsChecked == true) chars += "23456789";
            if (sym.IsChecked == true) chars += "!@#$%^&*()-_=+[]{}";
            var bytes = RandomNumberGenerator.GetBytes((int)len.Value);
            outp.Text = new string(bytes.Select(b => chars[b % chars.Length]).ToArray());
        };
        var copy = new Button { Content = "העתק" };
        copy.Click += (_, _) => Ui.CopyToClipboard(outp.Text);
        var sp = new StackPanel { Spacing = 8 };
        sp.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { len, dig, sym } });
        sp.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { gen, copy } });
        sp.Children.Add(outp);
        return Ui.Card(sp, "גנרטור סיסמאות");
    }

    private Border HashTool()
    {
        var input = new TextBox { Header = "טקסט", AcceptsReturn = true, Height = 60, TextWrapping = TextWrapping.Wrap };
        var outp = new TextBox { IsReadOnly = true, AcceptsReturn = true, Height = 90, TextWrapping = TextWrapping.Wrap, FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas") };
        input.TextChanged += (_, _) =>
        {
            var b = Encoding.UTF8.GetBytes(input.Text);
            outp.Text =
                "MD5:    " + Convert.ToHexString(MD5.HashData(b)) + "\n" +
                "SHA1:   " + Convert.ToHexString(SHA1.HashData(b)) + "\n" +
                "SHA256: " + Convert.ToHexString(SHA256.HashData(b));
        };
        var sp = new StackPanel { Spacing = 8 }; sp.Children.Add(input); sp.Children.Add(outp);
        return Ui.Card(sp, "חישוב Hash");
    }

    private Border CryptoTool()
    {
        var pass = new PasswordBox { Header = "סיסמת הצפנה", Width = 260 };
        var input = new TextBox { Header = "טקסט", AcceptsReturn = true, Height = 70, TextWrapping = TextWrapping.Wrap };
        var outp = new TextBox { IsReadOnly = true, AcceptsReturn = true, Height = 70, TextWrapping = TextWrapping.Wrap };
        var enc = new Button { Content = "הצפן" };
        enc.Click += (_, _) => { try { outp.Text = Encrypt(input.Text, pass.Password); } catch (Exception ex) { outp.Text = ex.Message; } };
        var dec = new Button { Content = "פענח" };
        dec.Click += (_, _) => { try { outp.Text = Decrypt(input.Text.Trim(), pass.Password); } catch { outp.Text = "פענוח נכשל (סיסמה או טקסט שגויים)."; } };
        var copy = new Button { Content = "העתק" };
        copy.Click += (_, _) => Ui.CopyToClipboard(outp.Text);
        var sp = new StackPanel { Spacing = 8 };
        sp.Children.Add(pass); sp.Children.Add(input);
        sp.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { enc, dec, copy } });
        sp.Children.Add(outp);
        return Ui.Card(sp, "הצפנת טקסט (AES)");
    }

    private static string Encrypt(string text, string pass)
    {
        using var aes = Aes.Create();
        var salt = RandomNumberGenerator.GetBytes(16);
        using var kdf = new Rfc2898DeriveBytes(pass, salt, 100_000, HashAlgorithmName.SHA256);
        aes.Key = kdf.GetBytes(32); aes.GenerateIV();
        using var enc = aes.CreateEncryptor();
        var data = Encoding.UTF8.GetBytes(text);
        var cipher = enc.TransformFinalBlock(data, 0, data.Length);
        return Convert.ToBase64String(salt.Concat(aes.IV).Concat(cipher).ToArray());
    }

    private static string Decrypt(string b64, string pass)
    {
        var all = Convert.FromBase64String(b64);
        var salt = all[..16]; var iv = all[16..32]; var cipher = all[32..];
        using var aes = Aes.Create();
        using var kdf = new Rfc2898DeriveBytes(pass, salt, 100_000, HashAlgorithmName.SHA256);
        aes.Key = kdf.GetBytes(32); aes.IV = iv;
        using var dec = aes.CreateDecryptor();
        return Encoding.UTF8.GetString(dec.TransformFinalBlock(cipher, 0, cipher.Length));
    }
}
