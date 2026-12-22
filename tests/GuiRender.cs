using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using DeltaTweakKit;

static class GuiRender
{
    [STAThread]
    static void Main()
    {
        using (var form = new MainForm())
        using (var bmp = new Bitmap(form.Width, form.Height))
        {
            form.StartPosition = FormStartPosition.Manual;
            form.ShowInTaskbar = false;
            form.Location = new Point(-4000, -4000);
            form.Show();
            Application.DoEvents();

            form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
            bmp.Save("gui_render.png", ImageFormat.Png);
            Console.WriteLine("rendered " + form.Width + "x" + form.Height);
        }
    }
}
