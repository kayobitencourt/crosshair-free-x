using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CrosshairFree
{
    /// <summary>
    /// Janela da mira: transparente por pixel, sempre por cima, o mouse "atravessa",
    /// nao aparece na barra de tarefas nem no Alt+Tab e nunca rouba o foco do jogo.
    /// Nao toca no processo do jogo (nada de injecao/hook no jogo).
    /// </summary>
    internal sealed class OverlayForm : Form
    {
        private int[] lastPixels;
        private int lastSize, lastX, lastY;

        public OverlayForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Text = "Crosshair Free Overlay";
            Bounds = new System.Drawing.Rectangle(-32000, -32000, 16, 16);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOPMOST
                            | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_NCHITTEST) { m.Result = new IntPtr(Native.HTTRANSPARENT); return; }
            base.WndProc(ref m);
        }

        public void SetContent(int[] pixels, int size, int x, int y, byte alpha)
        {
            lastPixels = pixels; lastSize = size; lastX = x; lastY = y;
            Push(alpha);
        }

        public void SetAlpha(byte alpha)
        {
            if (lastPixels != null) Push(alpha);
        }

        private void Push(byte alpha)
        {
#if UITEST
            return;
#endif
            if (!IsHandleCreated) CreateHandle();
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            IntPtr memDc = Native.CreateCompatibleDC(screenDc);
            var bmi = new Native.BITMAPINFOHEADER
            {
                biSize = Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER)),
                biWidth = lastSize,
                biHeight = -lastSize, // top-down
                biPlanes = 1,
                biBitCount = 32,
            };
            IntPtr bits;
            IntPtr hBmp = Native.CreateDIBSection(memDc, ref bmi, 0, out bits, IntPtr.Zero, 0);
            IntPtr old = IntPtr.Zero;
            try
            {
                if (hBmp == IntPtr.Zero) return;
                Marshal.Copy(lastPixels, 0, bits, lastPixels.Length);
                old = Native.SelectObject(memDc, hBmp);
                var pos = new Native.POINT(lastX, lastY);
                var sz = new Native.SIZE(lastSize, lastSize);
                var src = new Native.POINT(0, 0);
                var blend = new Native.BLENDFUNCTION
                {
                    BlendOp = Native.AC_SRC_OVER,
                    BlendFlags = 0,
                    SourceConstantAlpha = alpha,
                    AlphaFormat = Native.AC_SRC_ALPHA
                };
                Native.UpdateLayeredWindow(Handle, screenDc, ref pos, ref sz, memDc, ref src, 0, ref blend, Native.ULW_ALPHA);
            }
            finally
            {
                if (old != IntPtr.Zero) Native.SelectObject(memDc, old);
                if (hBmp != IntPtr.Zero) Native.DeleteObject(hBmp);
                Native.DeleteDC(memDc);
                Native.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        public void BringToTop()
        {
#if UITEST
            return;
#endif
            if (IsHandleCreated && Visible)
                Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }
    }
}
