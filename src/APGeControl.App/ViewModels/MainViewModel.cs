using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using APGeControl.Core.Models;
using APGeControl.Core.Power;
using APGeControl.Core.Services;

namespace APGeControl.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly IPredatorService _service;
    private readonly IPowerPlanService _power;
    private readonly DispatcherTimer _pollTimer;
    private CancellationTokenSource? _opCts;

    [ObservableProperty] private WmiAvailability availability = WmiAvailability.NotChecked;
    [ObservableProperty] private string statusText = "Initialising…";
    [ObservableProperty] private string machineLabel = "—";
    [ObservableProperty] private ThermalMode currentMode = ThermalMode.Unknown;
    [ObservableProperty] private string currentModeText = "—";
    [ObservableProperty] private double? cpuTempC;
    [ObservableProperty] private double? gpuTempC;
    [ObservableProperty] private double? systemTempC;
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private byte customSpeedPercent = 50;

    // Power plan
    [ObservableProperty] private BoostMode currentBoostMode = BoostMode.Unknown;
    [ObservableProperty] private uint currentMaxFrequencyMHz;
    [ObservableProperty] private uint pendingMaxFrequencyMHz = 3800;  // slider value, default to a safe-ish 13700F cap

    // CPU overclocking — populated only on explicit Detect click
    [ObservableProperty] private CpuOcInfo ocInfo = CpuOcInfo.NotProbed;

    public ObservableCollection<FanReading> Fans { get; } = new();

    public bool CustomControlsVisible => CurrentMode == ThermalMode.Custom;

    public string MaxFrequencyDisplay => CurrentMaxFrequencyMHz == 0
        ? "no cap"
        : $"{CurrentMaxFrequencyMHz} MHz";

    public MainViewModel(IPredatorService service, IPowerPlanService power)
    {
        _service = service;
        _power = power;
        _pollTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(2),
        };
        _pollTimer.Tick += async (_, _) => await PollAsync();
    }

    partial void OnCurrentModeChanged(ThermalMode value) =>
        OnPropertyChanged(nameof(CustomControlsVisible));

    partial void OnCurrentMaxFrequencyMHzChanged(uint value) =>
        OnPropertyChanged(nameof(MaxFrequencyDisplay));

    public async Task InitializeAsync()
    {
        IsBusy = true;
        try
        {
            var report = await _service.DiagnoseAsync();
            Availability = report.Availability;
            MachineLabel = $"{report.Manufacturer} {report.Model}".Trim();
            if (string.IsNullOrWhiteSpace(MachineLabel)) MachineLabel = "(unknown machine)";

            StatusText = Availability switch
            {
                WmiAvailability.Available => "WMI provider reachable",
                WmiAvailability.PartialMethodSet => "WMI surface partial — some methods may fail",
                WmiAvailability.ProviderMissing => "No Acer WMI provider on this machine",
                WmiAvailability.AccessDenied => "Access denied — run as administrator",
                _ => "Unknown WMI state",
            };

            CurrentMode = await _service.GetModeAsync();
            CurrentModeText = CurrentMode.ToString();

            await RefreshPowerPlanAsync();

            if (Availability is WmiAvailability.Available or WmiAvailability.PartialMethodSet)
            {
                _pollTimer.Start();
            }
        }
        catch (Exception ex)
        {
            StatusText = $"Initialisation failed: {ex.Message}";
            Availability = WmiAvailability.ProviderMissing;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RefreshPowerPlanAsync()
    {
        try
        {
            var state = await _power.ReadAsync();
            CurrentBoostMode = state.BoostMode;
            CurrentMaxFrequencyMHz = state.MaxFrequencyMHz;
            if (state.MaxFrequencyMHz > 0) PendingMaxFrequencyMHz = state.MaxFrequencyMHz;
        }
        catch (Exception ex)
        {
            StatusText = $"Power-plan read failed: {ex.Message}";
        }
    }

    private async Task PollAsync()
    {
        try
        {
            var mode = await _service.GetModeAsync();
            if (mode != CurrentMode)
            {
                CurrentMode = mode;
                CurrentModeText = mode.ToString();
            }

            var reading = await _service.ReadAsync();
            CpuTempC = reading.CpuTempC;
            GpuTempC = reading.GpuTempC;
            SystemTempC = reading.SystemTempC;
            ReplaceFans(reading.Fans);
        }
        catch (Exception ex)
        {
            StatusText = $"Poll error: {ex.Message}";
        }
    }

    private void ReplaceFans(IReadOnlyList<FanReading> incoming)
    {
        for (var i = 0; i < incoming.Count; i++)
        {
            if (i < Fans.Count) Fans[i] = incoming[i];
            else Fans.Add(incoming[i]);
        }
        while (Fans.Count > incoming.Count) Fans.RemoveAt(Fans.Count - 1);
    }

    [RelayCommand]
    private async Task SetModeAsync(ThermalMode mode)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            _opCts?.Cancel();
            _opCts = new CancellationTokenSource();

            var ok = await _service.SetModeAsync(mode, CustomSpeedPercent, _opCts.Token);
            if (!ok)
            {
                StatusText = $"Set {mode} rejected by provider";
                return;
            }

            await Task.Delay(150, _opCts.Token);
            var actual = await _service.GetModeAsync(_opCts.Token);
            CurrentMode = actual;
            CurrentModeText = actual.ToString();
            StatusText = actual == mode
                ? (mode == ThermalMode.Custom
                    ? $"Custom @ {CustomSpeedPercent}% applied"
                    : $"Mode set to {mode}")
                : $"Set {mode} but state reads {actual}";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            StatusText = $"SetMode error: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ApplyCustomSpeedAsync() => await SetModeAsync(ThermalMode.Custom);

    [RelayCommand]
    private async Task SetBoostModeAsync(BoostMode mode)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var ok = await _power.SetBoostModeAsync(mode);
            await RefreshPowerPlanAsync();
            StatusText = ok ? $"Boost mode → {mode}" : "Boost mode set failed";
        }
        catch (Exception ex)
        {
            StatusText = $"Boost mode error: {ex.Message}";
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task ApplyMaxFrequencyAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var ok = await _power.SetMaxFrequencyAsync(PendingMaxFrequencyMHz);
            await RefreshPowerPlanAsync();
            StatusText = ok
                ? (PendingMaxFrequencyMHz == 0
                    ? "Max frequency: no cap"
                    : $"Max frequency capped at {PendingMaxFrequencyMHz} MHz")
                : "Max frequency set failed";
        }
        catch (Exception ex)
        {
            StatusText = $"Max-freq error: {ex.Message}";
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task ClearMaxFrequencyAsync()
    {
        PendingMaxFrequencyMHz = 0;
        await ApplyMaxFrequencyAsync();
    }

    [RelayCommand]
    private async Task DetectOcAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            OcInfo = await _service.DetectOcAsync();
            StatusText = OcInfo.Note;
        }
        catch (Exception ex)
        {
            StatusText = $"OC detect error: {ex.Message}";
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task ApplyPowerPresetAsync(PowerPreset preset)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var ok = await _power.ApplyPresetAsync(preset);
            await RefreshPowerPlanAsync();
            StatusText = ok
                ? $"Power preset: {preset}"
                : $"Power preset {preset} failed";
        }
        catch (Exception ex)
        {
            StatusText = $"Preset error: {ex.Message}";
        }
        finally { IsBusy = false; }
    }

    public void Dispose()
    {
        _pollTimer.Stop();
        _opCts?.Cancel();
        _opCts?.Dispose();
    }
}
