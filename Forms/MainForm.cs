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

        private bool _cenarioNaoFuncionaTeleport;
        private string _ultimoStageLabelLido;
        private long _lastInjectedAddr;
        private byte[][] _origBackups;
        private byte[] _origTeleport;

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
                TextRenderer.DrawText(
                    e.Graphics,
                    listBox.Items[e.Index].ToString(),
                    e.Font,
                    e.Bounds,
                    e.ForeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                e.DrawFocusRectangle();
            };
            foreach (var o in OptionService.OptionsTeleport)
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
                Text = "Escolha um cenario e clique em Teleport!",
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
            if (listBox.SelectedIndex < 0)
            {
                ShowStatus("Nenhum cenario foi selecionado!");
                return;
            }

            Option optTeleport = OptionService.OptionsTeleport[listBox.SelectedIndex];

            if (optTeleport.Values == null || optTeleport.Values.Length == 0)
            {
                return;
            }

            string executableName = Path.GetFileName(txtGameName.Text.Trim());
            string processName = Path.GetFileNameWithoutExtension(executableName);
            if (string.IsNullOrWhiteSpace(processName))
            {
                ShowStatus("Digite o nome do executavel do jogo!");
                return;
            }

            if (!MemoryService.TryGetGameProcessId(processName, out int pid))
            {
                ShowStatus(executableName + " nao esta em execucao!");
                return;
            }

            IntPtr hProc = MemoryService.Open(
                PROCESS_ALL_ACCESS, false, pid);
            if (hProc == IntPtr.Zero)
            {
                ShowStatus("Erro ao abrir. Abra a ferramenta no modo administrador!");
                return;
            }

            // Identificar o numero da fase atual para injetar no AEV do cenario
            byte[] stageBuf = new byte[4];
            MemoryService.Read(hProc, new IntPtr(MemoryService.StageNumberAddress), stageBuf, 4, out _);
            uint stageNum = BitConverter.ToUInt32(stageBuf, 0);
            string stageLabelAtual = stageNum.ToString("X4");

            // Verificar se a fase mudou em relacao a ultima leitura
            bool faseMudou = (_ultimoStageLabelLido == null) || (_ultimoStageLabelLido != stageLabelAtual);
            _ultimoStageLabelLido = stageLabelAtual;

            // Se o cenario nao funcionou e a fase nao mudou, bloquear teleport
            if (_cenarioNaoFuncionaTeleport && !faseMudou)
            {
                ShowStatus("O cenario nao funciona o Teleport! Tente em outro cenario!");
                MemoryService.Close(hProc);
                return;
            }

            long addrParaTeleport = 0;

            int stageGroup = (int)((stageNum >> 8) & 0xFF);
            List<Option> listaBusca;
            if (stageGroup >= 1 && stageGroup <= 5)
            {
                listaBusca = stageGroup switch
                {
                    1 => OptionService.OptionsBuscaSt1,
                    2 => OptionService.OptionsBuscaSt2,
                    3 => OptionService.OptionsBuscaSt3,
                    4 => OptionService.OptionsBuscaSt4,
                    5 => OptionService.OptionsBuscaSt5,
                    _ => OptionService.OptionsBuscaSt1
                };
            }
            else
            {
                listaBusca = OptionService.OptionsBuscaSt1;
            }

            // Buscar o cenario atual na lista de busca pelo label
            Option optBusca = listaBusca.FirstOrDefault(o => o.Label.Equals(stageLabelAtual, StringComparison.OrdinalIgnoreCase));
            if (optBusca == null)
            {
                _cenarioNaoFuncionaTeleport = true;
                ShowStatus("O cenario nao funciona o Teleport! Tente em outro cenario!");
                MemoryService.Close(hProc);
                return;
            }

            ShowStatus("Buscando o cenario na memoria...");
            lblStatus.Refresh();

            IntPtr foundAddr = await Task.Run(() => MemoryService.SearchPatternDirect(hProc, optBusca.Values));

            if (foundAddr == IntPtr.Zero)
            {
                ShowStatus("Coordenadas do cenario nao encontradas na memoria! Reinicie a fase e tente novamente!");
                MemoryService.Close(hProc);
                return;
            }

            // Backup dos valores originais do AEV para serem restaurados quando o teleport for cancelado
            _origBackups = new byte[MemoryService.AevFields.Length][];
            for (int i = 0; i < MemoryService.AevFields.Length; i++)
            {
                _origBackups[i] = new byte[MemoryService.AevFields[i].Length];
            }

            _origTeleport = new byte[optBusca.Values.Length];
            MemoryService.Read(hProc, foundAddr, _origTeleport, optBusca.Values.Length, out _);

            for (int i = 0; i < MemoryService.AevFields.Length; i++)
            {
                MemoryService.Read(hProc, new IntPtr(foundAddr.ToInt64() + MemoryService.AevFields[i].Offset), _origBackups[i], MemoryService.AevFields[i].Length, out _);
            }

            // Valores para serem injetados no AEV dos cenarios
            bool okBusca = MemoryService.Write(hProc, foundAddr, optBusca.Values, optBusca.Values.Length, out _);

            bool allOk = okBusca;
            for (int i = 0; i < MemoryService.AevFields.Length; i++)
            {
                byte[] fillBuf = new byte[MemoryService.AevFields[i].Length];
                for (int j = 0; j < fillBuf.Length; j++)
                {
                    fillBuf[j] = MemoryService.AevFields[i].Fill;
                }
                allOk &= MemoryService.Write(hProc, new IntPtr(foundAddr.ToInt64() + MemoryService.AevFields[i].Offset), fillBuf, fillBuf.Length, out _);
            }

            if (allOk)
            {
                _cenarioNaoFuncionaTeleport = false;
                _lastInjectedAddr = foundAddr.ToInt64();
                addrParaTeleport = foundAddr.ToInt64();
                txtAddress.Text = "0x" + foundAddr.ToInt64().ToString("X");
            }
            else
            {
                ShowStatus("Injecao falhou!");
                MemoryService.Close(hProc);
                return;
            }

            // Injetar os valores do cenario selecionado da lista
            IntPtr addr = new(addrParaTeleport);
            bool ok = MemoryService.Write(hProc, addr, optTeleport.Values, optTeleport.Values.Length, out _);
            MemoryService.Close(hProc);

            if (ok)
            {
                ShowStatus("Feito! Teleport para " + optTeleport.Label + " !");
            }
            else
            {
                ShowStatus("Teleport falhou!");
            }
        }

        private void BtnCancelar_Click(object sender, EventArgs e)
        {
            if (listBox.SelectedIndex < 0)
            {
                ShowStatus("Nao e possivel cancelar o Teleport ja que nenhum cenario foi selecionado!");
                return;
            }

            Option optTeleport = OptionService.OptionsTeleport[listBox.SelectedIndex];
            if (optTeleport.Values == null || optTeleport.Values.Length == 0)
            {
                return;
            }

            if (_cenarioNaoFuncionaTeleport || _lastInjectedAddr == 0)
            {
                ShowStatus("Nao e possivel cancelar o Teleport ja que o cenario nao funciona o Teleport!");
                return;
            }

            string executableName = Path.GetFileName(txtGameName.Text.Trim());
            string processName = Path.GetFileNameWithoutExtension(executableName);
            if (string.IsNullOrWhiteSpace(processName))
            {
                ShowStatus("Digite o nome do executavel do jogo!");
                return;
            }

            if (!MemoryService.TryGetGameProcessId(processName, out int pid))
            {
                ShowStatus(executableName + " nao esta em execucao!");
                return;
            }

            IntPtr addr;
            try
            {
                addr = new IntPtr(Convert.ToInt64(txtAddress.Text, 16));
            }
            catch
            {
                ShowStatus("Endereco invalido!");
                return;
            }

            IntPtr hProc = MemoryService.Open(PROCESS_VM_WRITE | PROCESS_VM_OPERATION | PROCESS_QUERY_INFORMATION, false, pid);
            if (hProc == IntPtr.Zero)
            {
                ShowStatus("Erro ao abrir. Abra a ferramenta no modo administrador!");
                return;
            }

            // Cancelar o teleport e restaurar os valores originais do AEV do cenario
            bool allOk = true;
            for (int i = 0; i < MemoryService.AevFields.Length; i++)
            {
                allOk &= MemoryService.Write(hProc, new IntPtr(addr.ToInt64() + MemoryService.AevFields[i].Offset), _origBackups[i], MemoryService.AevFields[i].Length, out _);
            }
            allOk &= MemoryService.Write(hProc, addr, _origTeleport, _origTeleport.Length, out _);
            MemoryService.Close(hProc);

            if (allOk)
            {
                ShowStatus("Teleport cancelado!");
                _cenarioNaoFuncionaTeleport = false;
                _ultimoStageLabelLido = null;
                _lastInjectedAddr = 0;
                _origBackups = null;
                _origTeleport = null;
            }
            else
            {
                ShowStatus("Erro ao cancelar! Reinicie a fase e tente novamente!");
            }
        }

        private const uint PROCESS_VM_READ = 0x0010;
        private const uint PROCESS_VM_WRITE = 0x0020;
        private const uint PROCESS_VM_OPERATION = 0x0008;
        private const uint PROCESS_QUERY_INFORMATION = 0x0400;
        private const uint PROCESS_ALL_ACCESS = PROCESS_VM_READ | PROCESS_VM_WRITE | PROCESS_VM_OPERATION | PROCESS_QUERY_INFORMATION;
    }
}
