using Tptre4.Models;
using Tptre4.Services;

namespace Tptre4.Forms
{
    public class MainForm : Form
    {
        private readonly ListBox listBox;
        private readonly TextBox txtAddress;
        private readonly TextBox txtGameName;
        private readonly Button btnTeleport;
        private readonly Button btnCancelar;
        private readonly Label lblStatus;
        private readonly System.Windows.Forms.Timer statusTimer;
        private readonly TeleportService _teleportService = new();
        private bool _teleportCooldownActive;

        public MainForm()
        {
            Text = "Teleport Tool - RE4 2007 - feito por tomazm";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Width = 420;
            Height = 560;
            MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            StartPosition = FormStartPosition.CenterScreen;

            listBox = new ListBox
            {
                Dock = DockStyle.Top,
                Height = 420,
                Font = new Font("Consolas", 12),
                BackColor = Color.FromArgb(249, 249, 249),
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 22
            };
            listBox.DrawItem += (sender, e) =>
            {
                if (e.Index < 0)
                {
                    return;
                }

                e.DrawBackground();
                string label = listBox.Items[e.Index].ToString();
                bool isBold = !label.Contains(">>", StringComparison.Ordinal);
                using Font itemFont = new(e.Font, isBold ? e.Font.Style | FontStyle.Bold : e.Font.Style & ~FontStyle.Bold);
                TextRenderer.DrawText(
                    e.Graphics,
                    label,
                    itemFont,
                    e.Bounds,
                    e.ForeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                e.Graphics.DrawLine(Pens.Black, e.Bounds.Left, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Top);
                e.Graphics.DrawLine(Pens.Black, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right - 1, e.Bounds.Bottom - 1);
                e.Graphics.DrawLine(Pens.Black, e.Bounds.Left, e.Bounds.Top, e.Bounds.Left, e.Bounds.Bottom - 1);
                e.Graphics.DrawLine(Pens.Black, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom - 1);
                e.DrawFocusRectangle();
            };
            foreach (var o in ScenarioService.OptionsTeleport)
            {
                listBox.Items.Add(o.Label);
            }
            Controls.Add(listBox);

            var panel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 120,
                Font = new Font("Consolas", 11),
                BackColor = Color.FromArgb(220, 220, 220)
            };
            Controls.Add(panel);

            txtAddress = new TextBox
            {
                Text = "0x00000000",
                Visible = false
            };

            var gameNamePanel = new Panel
            {
                Width = 270,
                Height = 36,
                Top = 5
            };
            panel.Controls.Add(gameNamePanel);

            var lblGameName = new Label
            {
                Text = "Name of Game:",
                Left = 0,
                Top = 10,
                Width = 120
            };
            gameNamePanel.Controls.Add(lblGameName);

            txtGameName = new TextBox
            {
                Text = "game.exe",
                Left = 125,
                Top = 7,
                Width = 145
            };
            gameNamePanel.Controls.Add(txtGameName);

            var buttonPanel = new Panel
            {
                Width = 190,
                Height = 36,
                Top = 40
            };
            panel.Controls.Add(buttonPanel);

            btnTeleport = new Button
            {
                Text = "Teleport",
                Left = 0,
                Top = 6,
                Width = 90,
                Height = 30,
                BackColor = Color.FromArgb(255, 255, 255),
                FlatStyle = FlatStyle.Flat
            };
            btnTeleport.FlatAppearance.BorderColor = Color.Black;
            btnTeleport.FlatAppearance.BorderSize = 1;
            btnTeleport.Click += BtnTeleport_Click;
            buttonPanel.Controls.Add(btnTeleport);

            btnCancelar = new Button
            {
                Text = "Cancelar",
                Left = 100,
                Top = 6,
                Width = 90,
                Height = 30,
                BackColor = Color.FromArgb(255, 255, 255),
                FlatStyle = FlatStyle.Flat
            };
            btnCancelar.FlatAppearance.BorderColor = Color.Black;
            btnCancelar.FlatAppearance.BorderSize = 1;
            btnCancelar.Click += BtnCancelar_Click;
            buttonPanel.Controls.Add(btnCancelar);

            lblStatus = new Label
            {
                Text = "Escolha um cenário e clique em Teleport!",
                Left = 0,
                Top = 80,
                Width = panel.ClientSize.Width,
                Height = 38,
                AutoSize = false,
                Padding = new Padding(8, 0, 8, 0),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 9)
            };
            panel.Controls.Add(lblStatus);

            statusTimer = new System.Windows.Forms.Timer
            {
                Interval = 2000
            };
            statusTimer.Tick += (sender, e) =>
            {
                statusTimer.Stop();
                lblStatus.Text = string.Empty;
            };

            panel.Resize += (sender, e) =>
            {
                gameNamePanel.Left = Math.Max(0, (panel.ClientSize.Width - gameNamePanel.Width) / 2);
                buttonPanel.Left = Math.Max(0, (panel.ClientSize.Width - buttonPanel.Width) / 2);
                lblStatus.Width = panel.ClientSize.Width;
            };
            gameNamePanel.Left = Math.Max(0, (panel.ClientSize.Width - gameNamePanel.Width) / 2);
            buttonPanel.Left = Math.Max(0, (panel.ClientSize.Width - buttonPanel.Width) / 2);
        }

        private void ShowStatus(string message)
        {
            statusTimer.Stop();
            lblStatus.Text = message;
            statusTimer.Start();
        }

        private async void BtnTeleport_Click(object sender, EventArgs e)
        {
            if (_teleportCooldownActive)
            {
                return;
            }
            _teleportCooldownActive = true;
            Task cooldown = Task.Delay(TimeSpan.FromSeconds(2));

            try
            {
                await TeleportAsync();
            }
            finally
            {
                await cooldown;
                _teleportCooldownActive = false;
            }
        }

        private async Task TeleportAsync()
        {
            if (listBox.SelectedIndex < 0)
            {
                ShowStatus(StatusMessages.NenhumSelecionado);
                return;
            }

            Option optTeleport = ScenarioService.OptionsTeleport[listBox.SelectedIndex];

            if (optTeleport.Values == null || optTeleport.Values.Length == 0)
            {
                return;
            }

            string executableName = Path.GetFileName(txtGameName.Text.Trim());
            string processName = Path.GetFileNameWithoutExtension(executableName);
            if (string.IsNullOrWhiteSpace(processName))
            {
                ShowStatus(StatusMessages.NomeExecutavel);
                return;
            }

            if (!MemoryService.TryGetGameProcessId(processName, out int pid))
            {
                ShowStatus(StatusMessages.NaoEstaExecutando(executableName));
                return;
            }

            IntPtr hProc = MemoryService.Open(MemoryService.ProcessAllAccess, false, pid);
            if (hProc == IntPtr.Zero)
            {
                ShowStatus(StatusMessages.ErroAbrirAdmin);
                return;
            }

            // Identificar o numero da fase atual para injetar no AEV do cenario
            byte[] stageBuf = new byte[4];
            MemoryService.Read(hProc, new IntPtr(MemoryService.StageNumberAddress), stageBuf, 4, out _);
            uint stageNum = BitConverter.ToUInt32(stageBuf, 0) & 0xFFFF;
            string stageLabelAtual = stageNum.ToString("X4");

            // Verificar se a fase mudou em relacao a ultima leitura
            if (_teleportService.IsBlockedByInvalidStage(stageLabelAtual, out _))
            {
                ShowStatus(StatusMessages.CenarioNaoFunciona);
                MemoryService.Close(hProc);
                return;
            }

            // Selecionar a lista de busca pelo grupo do cenário
            List<Option> listaBusca = TeleportService.SelectBuscaList(stageNum);

            // Buscar o cenario atual na lista de busca pelo label
            Option optBusca = TeleportService.FindBuscaOption(listaBusca, stageLabelAtual);
            if (optBusca == null)
            {
                ShowStatus(StatusMessages.CenarioNaoFunciona);
                MemoryService.Close(hProc);
                return;
            }

            ShowStatus(StatusMessages.Buscando);
            lblStatus.Refresh();

            (bool success, long foundAddr) = await _teleportService.TryInjectAsync(hProc, optTeleport, optBusca);

            if (foundAddr == 0)
            {
                ShowStatus(StatusMessages.CoordenadasNaoEncontradas);
                MemoryService.Close(hProc);
                return;
            }

            if (!success)
            {
                ShowStatus(StatusMessages.InjecaoFalhou);
                MemoryService.Close(hProc);
                return;
            }

            txtAddress.Text = "0x" + foundAddr.ToString("X");
            ShowStatus(StatusMessages.Feito(optTeleport.Label));
            MemoryService.Close(hProc);
        }

        private void BtnCancelar_Click(object sender, EventArgs e)
        {
            if (listBox.SelectedIndex < 0)
            {
                ShowStatus(StatusMessages.NenhumSelecionadoCancelar);
                return;
            }

            Option optTeleport = ScenarioService.OptionsTeleport[listBox.SelectedIndex];
            if (optTeleport.Values == null || optTeleport.Values.Length == 0)
            {
                return;
            }

            if (!_teleportService.HasActiveTeleport)
            {
                ShowStatus(StatusMessages.CenarioInvalidoCancelar);
                return;
            }

            string executableName = Path.GetFileName(txtGameName.Text.Trim());
            string processName = Path.GetFileNameWithoutExtension(executableName);
            if (string.IsNullOrWhiteSpace(processName))
            {
                ShowStatus(StatusMessages.NomeExecutavel);
                return;
            }

            if (!MemoryService.TryGetGameProcessId(processName, out int pid))
            {
                ShowStatus(StatusMessages.NaoEstaExecutando(executableName));
                return;
            }

            IntPtr addr;
            try
            {
                addr = new IntPtr(Convert.ToInt64(txtAddress.Text, 16));
            }
            catch
            {
                ShowStatus(StatusMessages.EnderecoInvalido);
                return;
            }

            IntPtr hProc = MemoryService.Open(MemoryService.ProcessVmWrite | MemoryService.ProcessVmOperation | MemoryService.ProcessQueryInformation, false, pid);
            if (hProc == IntPtr.Zero)
            {
                ShowStatus(StatusMessages.ErroAbrirAdmin);
                return;
            }

            bool ok = _teleportService.TryCancel(hProc, addr);
            MemoryService.Close(hProc);

            if (ok)
            {
                ShowStatus(StatusMessages.TeleportCancelado);
            }
            else
            {
                ShowStatus(StatusMessages.ErroCancelar);
            }
        }
    }
}
