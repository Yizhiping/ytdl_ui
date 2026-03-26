using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;

namespace yt_dl_UI
{
    public partial class MainUI : Form
    {
        StringBuilder sb = new StringBuilder();
        private Process process;

        // 定义一个任务队列
        private readonly Queue<string> jobQueue = new Queue<string>();
        private bool isRunning = false;

        public MainUI()
        {
            InitializeComponent();

            comboBox1.SelectedIndex = 0;
            comboBox2.SelectedIndex = 3;
            comboBox3.SelectedIndex = 0;
            comboBox4.SelectedIndex = 0;

            this.Text = $"Ytdl {Application.ProductVersion} build: 2026-03-24";

            LoadPaths();
        }

        private void linkLabel2_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            var ofd = new FolderBrowserDialog();
            if (ofd.ShowDialog() == DialogResult.OK)
            {
                lbSaveFolder.Text = ofd.SelectedPath;
            }
        }

        private void cbSaveAs_CheckedChanged(object sender, EventArgs e)
        {
            txtOutputFileName.Enabled = cbSaveAs.Checked;
        }

        private void cbResolution_CheckedChanged(object sender, EventArgs e)
        {
            txtResolution.Enabled = cbResolution.Checked;
        }

        private void checkBox1_CheckedChanged(object sender, EventArgs e)
        {
            dateTimePicker1.Enabled = dateTimePicker2.Enabled = checkBox1.Checked;
        }



        private void checkBox5_CheckedChanged(object sender, EventArgs e)
        {
            numericUpDown1.Enabled = checkBox5.Checked;
        }

        private void linkLabel4_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            if (!CheckExePath())
            {
                return;
            }

            BuildCmdLine();
        }

        private bool CheckExePath()
        {
            if (!File.Exists(lbYtdlPath.Text))
            {
                MessageBox.Show("ytdl.exe路径不存在!!", "错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (!Directory.Exists(lbSaveFolder.Text))
            {
                MessageBox.Show("工作目录不存在!!", "错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            return true;
        }

        private void BuildCmdLine()
        {
            sb.Clear();
            sb.Append($" -P \"{lbSaveFolder.Text}\"");
            if (cbSaveAs.Checked) sb.Append($" -o \"{txtOutputFileName.Text}_%(playlist_index)s.%(ext)s\"");
            if (!string.IsNullOrEmpty(lbFFMpegPath.Text))
            {
                if (!File.Exists(lbFFMpegPath.Text))
                {
                    MessageBox.Show("指定的ffmpeg执行档路径不存在", "错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                sb.Append($"  --ffmpeg-location \"{lbFFMpegPath.Text}\"");
            }


            if (cbResolution.Checked) sb.Append($" -f \"{txtResolution.Text}\"");
            if (checkBox6.Checked) sb.Append($" --playlist-items {textBox2.Text}");
            if (checkBox1.Checked && (dateTimePicker1.Checked || dateTimePicker2.Checked))
            {
                string begin = "", end = "";
                if (dateTimePicker1.Checked)
                {
                    begin = dateTimePicker1.Value.ToString("HH:mm:ss");
                }
                if (dateTimePicker2.Checked)
                {
                    end = dateTimePicker2.Value.ToString("HH:mm:ss");
                }
                sb.Append($" --download-sections \"*{begin}-{end}\"");
            }
            if (cbExtractAudio.Checked) sb.Append($" --extract-audio  --audio-format {comboBox1.Text}  --audio-quality {comboBox2.Text}");
            if (checkBox2.Checked) sb.Append($" --{comboBox3.Text}-video {comboBox4.Text}");


            if (checkBox5.Checked) sb.Append($" -R {numericUpDown1.Value}");

            sb.Append($" {txtPlayUrl.Text}");

            lbCmdLine.Text = $"{lbYtdlPath.Text} {sb}"; //sb.ToString();

            SavePaths();
        }

        private void checkBox6_CheckedChanged(object sender, EventArgs e)
        {
            textBox2.Enabled = checkBox6.Enabled;
        }

        private void linkLabel6_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Clipboard.SetText(lbCmdLine.Text);
        }

        private async void linkLabel5_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            if (!CheckExePath())
            {
                return;
            }

            await RunCmd(lbYtdlPath.Text, $"-F -I 1 --no-download {txtPlayUrl.Text}");
            BuildCmdLine();//(txtMsg.Text.Contains("Downloading item 1 of "));

            jobQueue.Enqueue(sb.ToString());
            txtMsg.AppendText("任务已加入队列" + Environment.NewLine);

            if (!isRunning)
            {
                _ = ProcessQueueAsync(); // 启动队列处理
            }

        }

        // 队列处理方法
        private async Task ProcessQueueAsync()
        {
            isRunning = true;

            while (jobQueue.Count > 0)
            {
                var job = jobQueue.Dequeue();
                await RunCmd(lbYtdlPath.Text, job);
            }

            isRunning = false;
            txtMsg.AppendText("所有任务已完成" + Environment.NewLine);
        }

        // 你已有的 RunCmd 方法（稍微改造）
        private async Task RunCmd(string exePath, string arguments)
        {
            var tcs = new TaskCompletionSource<bool>();

            process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                },
                EnableRaisingEvents = true
            };

            txtMsg.Clear();

            process.OutputDataReceived += OnDataReceive;
            process.ErrorDataReceived += OnDataReceive;

            process.Exited += (s, ev) =>
            {
                txtMsg.Invoke(new Action(() =>
                {
                    txtMsg.AppendText("进程已退出" + Environment.NewLine);
                    tcs.TrySetResult(true);
                }));
            };

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            await tcs.Task;
            await Task.Delay(1000);
            process.OutputDataReceived -= OnDataReceive;
            process.ErrorDataReceived -= OnDataReceive;
            process.Dispose();
        }


        void OnDataReceive(object s, DataReceivedEventArgs ev)
        {
            if (!string.IsNullOrEmpty(ev.Data))
            {
                txtMsg.Invoke(new Action(() =>
                {
                    txtMsg.AppendText(ev.Data + Environment.NewLine);
                }));
            }
        }

        private void linkLabel7_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            // 选择 exe 文件路径
            var ofd = new OpenFileDialog()
            {
                Filter = "Executable (*.exe)|*.exe|All files (*.*)|*.*"
            };

            if (ofd.ShowDialog() == DialogResult.OK)
            {
                lbYtdlPath.Text = ofd.FileName;
            }

        }

        private async void linkLabel3_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            await RunCmd(lbYtdlPath.Text, $" --list-formats --playlist-items 1 {txtPlayUrl.Text}");
        }

        private void linkLabel8_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            if (process != null && !process.HasExited)
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "taskkill",
                    Arguments = $"/PID {process.Id} /T /F",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            }
        }

        private void linkLabel1_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            txtPlayUrl.Text = Clipboard.GetText();
        }

        private void cbExtractAudio_CheckedChanged(object sender, EventArgs e)
        {
            comboBox1.Enabled = comboBox2.Enabled = cbExtractAudio.Checked;
        }

        private void checkBox2_CheckedChanged(object sender, EventArgs e)
        {
            comboBox3.Enabled = comboBox4.Enabled = checkBox2.Checked;
        }

        private void linkLabel9_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            var ofd = new OpenFileDialog()
            {
                Filter = "Executable (*.exe)|*.exe|All files (*.*)|*.*"
            };

            if (ofd.ShowDialog() == DialogResult.OK)
            {
                lbFFMpegPath.Text = ofd.FileName;
            }
        }

        private void linkLabel10_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            lbFFMpegPath.Text = "";
        }

        void SavePaths()
        {
            //ytdl.exe, savepath, ffmpegpath, url
            List<string> paths = new List<string>();
            paths.Add(lbYtdlPath.Text);
            paths.Add(lbSaveFolder.Text);
            paths.Add(lbFFMpegPath.Text);
            paths.Add(txtPlayUrl.Text);

            File.WriteAllLines("paths.txt", paths, Encoding.UTF8);
        }

        void LoadPaths()
        {
            if (!File.Exists("paths.txt"))
            {
                MessageBox.Show("路径文件不存在", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            var paths = File.ReadAllLines("paths.txt", Encoding.UTF8);
            if (paths.Length >= 1) lbYtdlPath.Text = paths[0];
            if (paths.Length >= 2) lbSaveFolder.Text = paths[1];
            if (paths.Length >= 3) lbFFMpegPath.Text = paths[2];
            if (paths.Length >= 4) txtPlayUrl.Text = paths[3];

        }

        private void linkLabel11_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(new ProcessStartInfo("https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe") { UseShellExecute = true });
        }

        private void linkLabel12_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(new ProcessStartInfo("https://www.gyan.dev/ffmpeg/builds/ffmpeg-git-essentials.7z") { UseShellExecute = true });
        }

        private void linkLabel13_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(new ProcessStartInfo("https://github.com/Yizhiping/ytdl_ui/releases/download/latest/yt-dl_UI.exe") { UseShellExecute = true });
        }
    }
}
