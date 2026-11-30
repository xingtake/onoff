using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OnOff
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main()
        {
            try
            {
                SetProcessDPIAware();
            }
            catch (Exception)
            {
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal sealed class MainForm : Form
    {
        // 到点后交给系统的关机缓冲时间（秒），期间可取消
        private const int WarnLeadSeconds = 30;
        private static readonly Color AccentColor = Color.FromArgb(0, 120, 212);
        private static readonly Color WarnColor = Color.FromArgb(203, 65, 45);

        private RadioButton rbCountdown;
        private RadioButton rbFixedTime;
        private NumericUpDown numHours;
        private NumericUpDown numMinutes;
        private DateTimePicker dtpTime;
        private Label lblTimeHint;
        private CheckBox chkForce;
        private Label lblCountdown;
        private Label lblStatus;
        private Button btnStart;
        private Button btnCancel;
        private Timer timer;

        private DateTime targetTime;
        private bool running;
        private bool shutdownIssued;

        public MainForm()
        {
            SetupUi();

            timer = new Timer();
            timer.Interval = 500;
            timer.Tick += OnTick;

            ResetTask();
            lblStatus.Text = "设置好时间后，点击「开始计时」";
        }

        private void SetupUi()
        {
            Text = "ONOFF 定时关机";
            Icon = LoadAppIcon();
            Font = new Font("Microsoft YaHei UI", 9.5F);
            ClientSize = new Size(468, 432);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Color.FromArgb(247, 248, 250);
            AutoScaleMode = AutoScaleMode.Font;

            GroupBox box = new GroupBox();
            box.Text = "关机方式";
            box.Location = new Point(12, 10);
            box.Size = new Size(444, 152);
            Controls.Add(box);

            rbCountdown = new RadioButton();
            rbCountdown.Text = "倒计时";
            rbCountdown.AutoSize = true;
            rbCountdown.Location = new Point(16, 30);
            rbCountdown.Checked = true;
            rbCountdown.CheckedChanged += OnModeChanged;
            box.Controls.Add(rbCountdown);

            numHours = MakeNumber(110, 28, 0, 99, 0);
            box.Controls.Add(numHours);

            Label lblHours = new Label();
            lblHours.Text = "小时";
            lblHours.AutoSize = true;
            lblHours.Location = new Point(180, 32);
            box.Controls.Add(lblHours);

            numMinutes = MakeNumber(222, 28, 0, 59, 30);
            box.Controls.Add(numMinutes);

            Label lblMinutes = new Label();
            lblMinutes.Text = "分钟";
            lblMinutes.AutoSize = true;
            lblMinutes.Location = new Point(292, 32);
            box.Controls.Add(lblMinutes);

            rbFixedTime = new RadioButton();
            rbFixedTime.Text = "指定时间";
            rbFixedTime.AutoSize = true;
            rbFixedTime.Location = new Point(16, 76);
            rbFixedTime.CheckedChanged += OnModeChanged;
            box.Controls.Add(rbFixedTime);

            dtpTime = new DateTimePicker();
            dtpTime.Format = DateTimePickerFormat.Custom;
            dtpTime.CustomFormat = "HH:mm";
            dtpTime.ShowUpDown = true;
            dtpTime.Location = new Point(110, 74);
            dtpTime.Size = new Size(100, 25);
            dtpTime.ValueChanged += OnTimeValueChanged;
            box.Controls.Add(dtpTime);

            lblTimeHint = new Label();
            lblTimeHint.AutoSize = false;
            lblTimeHint.Location = new Point(222, 78);
            lblTimeHint.Size = new Size(206, 20);
            lblTimeHint.ForeColor = Color.Gray;
            box.Controls.Add(lblTimeHint);

            chkForce = new CheckBox();
            chkForce.Text = "强制关闭未保存的程序（/f）";
            chkForce.AutoSize = true;
            chkForce.Location = new Point(16, 116);
            box.Controls.Add(chkForce);

            lblCountdown = new Label();
            lblCountdown.Text = "00:00:00";
            lblCountdown.Location = new Point(12, 180);
            lblCountdown.Size = new Size(444, 62);
            lblCountdown.TextAlign = ContentAlignment.MiddleCenter;
            lblCountdown.Font = new Font("Consolas", 30F, FontStyle.Bold);
            lblCountdown.ForeColor = Color.FromArgb(175, 180, 190);
            Controls.Add(lblCountdown);

            lblStatus = new Label();
            lblStatus.Location = new Point(12, 246);
            lblStatus.Size = new Size(444, 22);
            lblStatus.TextAlign = ContentAlignment.MiddleCenter;
            lblStatus.ForeColor = Color.Gray;
            Controls.Add(lblStatus);

            btnStart = new Button();
            btnStart.Text = "开始计时";
            btnStart.Location = new Point(104, 284);
            btnStart.Size = new Size(120, 40);
            btnStart.Font = new Font(Font.FontFamily, 10.5F, FontStyle.Bold);
            btnStart.FlatStyle = FlatStyle.Flat;
            btnStart.FlatAppearance.BorderSize = 0;
            btnStart.BackColor = AccentColor;
            btnStart.ForeColor = Color.White;
            btnStart.Cursor = Cursors.Hand;
            btnStart.Click += OnStartClick;
            Controls.Add(btnStart);

            btnCancel = new Button();
            btnCancel.Text = "取消关机";
            btnCancel.Location = new Point(244, 284);
            btnCancel.Size = new Size(120, 40);
            btnCancel.Font = new Font(Font.FontFamily, 10.5F);
            btnCancel.FlatStyle = FlatStyle.Flat;
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(200, 203, 210);
            btnCancel.BackColor = Color.White;
            btnCancel.Cursor = Cursors.Hand;
            btnCancel.Enabled = false;
            btnCancel.Click += OnCancelClick;
            Controls.Add(btnCancel);

            Label lblTip = new Label();
            lblTip.Location = new Point(12, 340);
            lblTip.Size = new Size(444, 70);
            lblTip.TextAlign = ContentAlignment.MiddleCenter;
            lblTip.ForeColor = Color.Gray;
            lblTip.Font = new Font(Font.FontFamily, 8.5F);
            lblTip.Text = "到点后由系统执行关机，并附带 30 秒倒计时，期间可点击「取消关机」中止。\r\n关闭本程序也会取消尚未执行的任务。";
            Controls.Add(lblTip);

            FormClosing += OnFormClosing;

            OnModeChanged(null, EventArgs.Empty);
        }

        private static Icon LoadAppIcon()
        {
            try
            {
                using (Stream stream = typeof(MainForm).Assembly.GetManifestResourceStream("OnOff.app.ico"))
                {
                    if (stream != null)
                    {
                        return new Icon(stream);
                    }
                }
            }
            catch (Exception)
            {
            }
            return null;
        }

        private NumericUpDown MakeNumber(int x, int y, int min, int max, int value)
        {
            NumericUpDown n = new NumericUpDown();
            n.Location = new Point(x, y);
            n.Size = new Size(64, 25);
            n.Minimum = min;
            n.Maximum = max;
            n.Value = value;
            n.TextAlign = HorizontalAlignment.Right;
            return n;
        }

        private void OnModeChanged(object sender, EventArgs e)
        {
            if (rbCountdown == null || dtpTime == null || numHours == null)
            {
                return;
            }

            bool countdown = rbCountdown.Checked;
            numHours.Enabled = countdown;
            numMinutes.Enabled = countdown;
            dtpTime.Enabled = !countdown;
            UpdateTimeHint();
        }

        private void OnTimeValueChanged(object sender, EventArgs e)
        {
            UpdateTimeHint();
        }

        private void UpdateTimeHint()
        {
            if (lblTimeHint == null || dtpTime == null)
            {
                return;
            }

            if (rbCountdown.Checked)
            {
                lblTimeHint.Text = "";
                return;
            }

            DateTime now = DateTime.Now;
            DateTime t = now.Date + dtpTime.Value.TimeOfDay;
            lblTimeHint.Text = t > now
                ? "今天 " + t.ToString("HH:mm") + " 关机"
                : "明天 " + t.ToString("HH:mm") + " 关机";
        }

        private void OnStartClick(object sender, EventArgs e)
        {
            DateTime now = DateTime.Now;
            DateTime t;

            if (rbCountdown.Checked)
            {
                int minutes = (int)numHours.Value * 60 + (int)numMinutes.Value;
                if (minutes <= 0)
                {
                    MessageBox.Show(this, "请设置大于 0 的倒计时时间。", "ONOFF 定时关机",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                t = now.AddMinutes(minutes);
            }
            else
            {
                t = now.Date + dtpTime.Value.TimeOfDay;
                if (t <= now)
                {
                    t = t.AddDays(1);
                }
            }

            targetTime = t;
            running = true;
            shutdownIssued = false;

            SetInputsEnabled(false);
            btnStart.Enabled = false;
            btnCancel.Enabled = true;
            lblCountdown.ForeColor = AccentColor;

            timer.Start();
            UpdateCounter();
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!running)
            {
                return;
            }
            UpdateCounter();
        }

        private void UpdateCounter()
        {
            if (!shutdownIssued)
            {
                TimeSpan left = targetTime - DateTime.Now;
                if (left < TimeSpan.Zero)
                {
                    left = TimeSpan.Zero;
                }

                lblCountdown.Text = string.Format("{0:00}:{1:00}:{2:00}",
                    (int)left.TotalHours, left.Minutes, left.Seconds);
                lblStatus.Text = "计划关机时间：" + targetTime.ToString("yyyy-MM-dd HH:mm:ss");

                if (left.TotalSeconds < 0.5)
                {
                    IssueShutdown();
                }
                return;
            }

            TimeSpan grace = targetTime - DateTime.Now;
            if (grace < TimeSpan.Zero)
            {
                grace = TimeSpan.Zero;
            }

            lblCountdown.Text = string.Format("00:00:{0:00}", grace.Seconds);

            if (grace.TotalSeconds <= 0)
            {
                timer.Stop();
                running = false;
                lblCountdown.Text = "00:00:00";
                lblStatus.Text = "关机指令已执行，系统即将关闭。";
                return;
            }

            lblStatus.Text = "系统将在 " + ((int)grace.TotalSeconds) + " 秒后关机，点击「取消关机」可立即中止";
        }

        private void IssueShutdown()
        {
            string args = "/s /t " + WarnLeadSeconds
                + (chkForce.Checked ? " /f" : "")
                + " /c \"ONOFF 定时关机：系统即将关闭，如需取消请点击「取消关机」。\"";

            int code = RunShutdown(args);
            if (code != 0)
            {
                ResetTask();
                lblStatus.Text = "提交关机任务失败（错误码 " + code + "）";
                MessageBox.Show(this,
                    "未能向系统提交关机任务（错误码 " + code + "）。\r\n"
                    + "请确认当前账户具备关机权限，或稍后重试。",
                    "ONOFF 定时关机", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            shutdownIssued = true;
            targetTime = DateTime.Now.AddSeconds(WarnLeadSeconds);
            lblCountdown.ForeColor = WarnColor;
            try
            {
                SystemSounds.Exclamation.Play();
            }
            catch (Exception)
            {
            }
        }

        private void OnCancelClick(object sender, EventArgs e)
        {
            if (shutdownIssued)
            {
                int code = RunShutdown("/a");
                if (code != 0)
                {
                    MessageBox.Show(this,
                        "中止系统关机失败（错误码 " + code + "），关机可能已经开始执行。",
                        "ONOFF 定时关机", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }

            ResetTask();
            lblStatus.Text = "已取消关机任务";
        }

        private void ResetTask()
        {
            timer.Stop();
            running = false;
            shutdownIssued = false;

            lblCountdown.Text = "00:00:00";
            lblCountdown.ForeColor = Color.FromArgb(175, 180, 190);
            lblStatus.Text = "当前没有关机任务";
            btnStart.Enabled = true;
            btnCancel.Enabled = false;
            SetInputsEnabled(true);
        }

        private void SetInputsEnabled(bool enabled)
        {
            if (rbCountdown == null)
            {
                return;
            }

            rbCountdown.Enabled = enabled;
            rbFixedTime.Enabled = enabled;
            chkForce.Enabled = enabled;
            numHours.Enabled = enabled && rbCountdown.Checked;
            numMinutes.Enabled = enabled && rbCountdown.Checked;
            dtpTime.Enabled = enabled && rbFixedTime.Checked;
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!running && !shutdownIssued)
            {
                return;
            }

            DialogResult result = MessageBox.Show(this,
                "定时关机任务正在运行，退出程序会取消该任务。\r\n确定要退出吗？",
                "ONOFF 定时关机", MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);

            if (result != DialogResult.Yes)
            {
                e.Cancel = true;
                return;
            }

            if (shutdownIssued)
            {
                RunShutdown("/a");
            }
        }

        private static int RunShutdown(string arguments)
        {
            try
            {
                ProcessStartInfo info = new ProcessStartInfo("shutdown.exe", arguments);
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.WindowStyle = ProcessWindowStyle.Hidden;

                using (Process p = Process.Start(info))
                {
                    if (p == null)
                    {
                        return -1;
                    }
                    if (!p.WaitForExit(8000))
                    {
                        try
                        {
                            p.Kill();
                        }
                        catch (Exception)
                        {
                        }
                        return -1;
                    }
                    return p.ExitCode;
                }
            }
            catch (Exception)
            {
                return -1;
            }
        }
    }
}
