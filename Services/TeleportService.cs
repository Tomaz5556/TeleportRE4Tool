using System;
using System.Linq;
using System.Threading.Tasks;
using Tptre4.Models;

namespace Tptre4.Services
{
    public class TeleportService
    {
        private bool _cenarioNaoFuncionaTeleport;
        private string _ultimoStageLabelLido;
        private long _lastInjectedAddr;
        private byte[][] _origBackups;
        private byte[] _origTeleport;

        public bool HasActiveTeleport => _lastInjectedAddr != 0 && !_cenarioNaoFuncionaTeleport;
        public long LastInjectedAddr => _lastInjectedAddr;

        public static List<Option> SelectBuscaList(uint stageNum)
        {
            int stageGroup = (int)((stageNum >> 8) & 0xFF);
            return stageGroup switch
            {
                1 => ScenarioService.OptionsBuscaSt1,
                2 => ScenarioService.OptionsBuscaSt2,
                3 => ScenarioService.OptionsBuscaSt3,
                4 => ScenarioService.OptionsBuscaSt4,
                5 => ScenarioService.OptionsBuscaSt5,
                _ => ScenarioService.OptionsBuscaSt1
            };
        }

        public static Option FindBuscaOption(List<Option> listaBusca, string stageLabelAtual)
        {
            return listaBusca.FirstOrDefault(o => o.Label.Equals(stageLabelAtual, StringComparison.OrdinalIgnoreCase));
        }

        public bool IsBlockedByInvalidStage(string stageLabelAtual, out bool faseMudou)
        {
            faseMudou = (_ultimoStageLabelLido == null) || (_ultimoStageLabelLido != stageLabelAtual);
            _ultimoStageLabelLido = stageLabelAtual;
            return _cenarioNaoFuncionaTeleport && !faseMudou;
        }

        public async Task<(bool Success, long FoundAddr)> TryInjectAsync(
            IntPtr hProc,
            Option optTeleport,
            Option optBusca)
        {
            IntPtr foundAddr = await Task.Run(() => MemoryService.SearchPatternDirect(hProc, optBusca.Values));
            if (foundAddr == IntPtr.Zero)
            {
                _cenarioNaoFuncionaTeleport = true;
                return (false, 0);
            }

            // Backup dos valores originais do AEV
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

            // Injetar valores do AEV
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

            if (!allOk)
            {
                return (false, 0);
            }
            
            _cenarioNaoFuncionaTeleport = false;
            _lastInjectedAddr = foundAddr.ToInt64();

            // Injetar os valores do cenario selecionado
            bool ok = MemoryService.Write(hProc, foundAddr, optTeleport.Values, optTeleport.Values.Length, out _);
            return (ok, foundAddr.ToInt64());
        }

        public bool TryCancel(IntPtr hProc, IntPtr addr)
        {
            bool allOk = true;
            for (int i = 0; i < MemoryService.AevFields.Length; i++)
            {
                allOk &= MemoryService.Write(hProc, new IntPtr(addr.ToInt64() + MemoryService.AevFields[i].Offset), _origBackups[i], MemoryService.AevFields[i].Length, out _);
            }
            allOk &= MemoryService.Write(hProc, addr, _origTeleport, _origTeleport.Length, out _);

            if (allOk)
            {
                _cenarioNaoFuncionaTeleport = false;
                _ultimoStageLabelLido = null;
                _lastInjectedAddr = 0;
                _origBackups = null;
                _origTeleport = null;
                return true;
            }
            return false;
        }

        public void ResetState()
        {
            _cenarioNaoFuncionaTeleport = false;
            _ultimoStageLabelLido = null;
            _lastInjectedAddr = 0;
            _origBackups = null;
            _origTeleport = null;
        }
    }
}
