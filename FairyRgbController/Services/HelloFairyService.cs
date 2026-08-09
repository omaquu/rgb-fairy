using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Storage.Streams;
using FairyRgbController.Models;

namespace FairyRgbController.Services
{
    public class HelloFairyService : IFairyLedService
    {
        private BluetoothLEDevice? _device;
        private GattCharacteristic? _commandCharacteristic;
        private bool _isConnected;

        public event EventHandler<string>? StatusChanged;
        public event EventHandler<List<BleDeviceInfo>>? DevicesUpdated;

        // Public connection state for UI binding
        public bool IsConnected => _isConnected;
        
        public Task<bool> IsConnectedAsync() => Task.FromResult(_isConnected);

        public async Task<IReadOnlyList<BleDeviceInfo>> ScanAsync(int timeoutMs = 30000)
        {
            var list = new List<BleDeviceInfo>();

            try
            {
                // Combined selector: BLE (paired+unpaired) + Classic Bluetooth
                var bPaired = BluetoothLEDevice.GetDeviceSelectorFromPairingState(true);
                var bUnpaired = BluetoothLEDevice.GetDeviceSelectorFromPairingState(false);
                var classic = BluetoothDevice.GetDeviceSelector();
                var allSelector = $"({bPaired}) OR ({bUnpaired}) OR ({classic})";

                var fairyDevices = new List<BleDeviceInfo>();

                // Quick scan: 3 rounds of 3s each = ~12 seconds total
                for (int round = 0; round < 3; round++)
                {
                    NotifyStatus($"Skannaa {round + 1}/3 ({list.Count} löydetty)...");
                    var devices = await DeviceInformation.FindAllAsync(allSelector)
                        .AsTask().WaitAsync(TimeSpan.FromMilliseconds(3000));

                    int added = 0;
                    foreach (var di in devices)
                    {
                        if (string.IsNullOrWhiteSpace(di.Name)) continue;
                        if (!list.Any(d => d.Id == di.Id))
                        {
                            list.Add(new BleDeviceInfo
                            {
                                Id = di.Id,
                                Name = di.Name,
                                IsPaired = IsPaired(di),
                                IsConnectable = di.IsEnabled
                            });
                            added++;
                        }
                    }

                    // Filter to only FAIRY/HELLO devices
                    fairyDevices = list
                        .Where(d => d.Name.IndexOf("fairy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    d.Name.IndexOf("hello", StringComparison.OrdinalIgnoreCase) >= 0)
                        .ToList();

                    DevicesUpdated?.Invoke(this, fairyDevices);

                    if (fairyDevices.Count > 0) break; // Found fairy device(s)
                    if (round < 2) await Task.Delay(500);
                }

                NotifyStatus(fairyDevices.Count > 0
                    ? $"Löydetty: {fairyDevices.Count} Fairy-laite(tta)"
                    : "Ei Fairy-laitteita");
                DevicesUpdated?.Invoke(this, fairyDevices);
            }
            catch (Exception ex)
            {
                NotifyStatus($"Virhe: {ex.Message}");
            }

            return list;
        }

        private static bool IsPaired(DeviceInformation di)
        {
            try { return di.Pairing?.IsPaired ?? false; }
            catch { return false; }
        }

        public async Task ConnectAsync(BleDeviceInfo deviceInfo)
        {
            if (_isConnected) await DisconnectAsync();
            NotifyStatus($"Connecting to {deviceInfo.Name}...");

            _device = await BluetoothLEDevice.FromIdAsync(deviceInfo.Id);
            if (_device == null)
            {
                var cd = await BluetoothDevice.FromIdAsync(deviceInfo.Id);
                if (cd != null)
                    _device = await BluetoothLEDevice.FromBluetoothAddressAsync(cd.BluetoothAddress);
                if (_device == null)
                    throw new Exception($"Cannot connect to {deviceInfo.Name}");
            }

            _device.ConnectionStatusChanged += OnDisconnect;

            for (int r = 0; r < 3; r++)
            {
                var gatt = await _device.GetGattServicesAsync(BluetoothCacheMode.Uncached);
                if (gatt.Status == GattCommunicationStatus.Success)
                {
                    // Try Hello Fairy custom service (0000ff12) first
                    var svc = gatt.Services?.FirstOrDefault(s => s.Uuid == HelloFairyProtocol.ServiceUuid);
                    Guid cmdUuid = HelloFairyProtocol.CommandCharacteristicUuid;

                    // Fallback to Nordic UART service if Hello Fairy not found
                    if (svc == null)
                    {
                        svc = gatt.Services?.FirstOrDefault(s => s.Uuid == HelloFairyProtocol.AltServiceUuid);
                        cmdUuid = HelloFairyProtocol.AltCommandCharacteristicUuid;
                    }

                    if (svc != null)
                    {
                        var chr = await svc.GetCharacteristicsAsync(BluetoothCacheMode.Uncached);
                        _commandCharacteristic = chr.Characteristics?.FirstOrDefault(c => c.Uuid == cmdUuid);
                        if (_commandCharacteristic != null)
                        {
                            _isConnected = true;
                            NotifyStatus($"✓ Yhdistetty: {deviceInfo.Name}");
                            return;
                        }
                    }
                }
                await Task.Delay(500 * (r + 1));
            }
            throw new Exception($"Hello Fairy -palvelua ei löytynyt laitteelta {deviceInfo.Name}");
        }

        private void OnDisconnect(BluetoothLEDevice sender, object args)
        {
            if (sender.ConnectionStatus == BluetoothConnectionStatus.Disconnected)
            {
                _isConnected = false;
                NotifyStatus("Yhteys katkaistu");
            }
        }

        public async Task DisconnectAsync()
        {
            if (_device != null)
            {
                _device.ConnectionStatusChanged -= OnDisconnect;
                _device.Dispose();
                _device = null;
            }
            _commandCharacteristic = null;
            _isConnected = false;
            NotifyStatus("Yhteys katkaistu");
            await Task.CompletedTask;
        }

        private async Task Write(byte[] data)
        {
            if (!_isConnected || _commandCharacteristic == null) throw new InvalidOperationException();
            var w = new DataWriter();
            w.WriteBytes(data);
            await _commandCharacteristic.WriteValueAsync(w.DetachBuffer(), GattWriteOption.WriteWithResponse);
        }

        // Send raw DIY command for pixel effects
        public async Task SendRawCommand(byte[] data)
        {
            if (!_isConnected || _commandCharacteristic == null) throw new InvalidOperationException();
            var w = new DataWriter();
            w.WriteBytes(data);
            await _commandCharacteristic.WriteValueAsync(w.DetachBuffer(), GattWriteOption.WriteWithoutResponse);
        }

        public async Task SetPowerAsync(bool on)
        {
            await Write(HelloFairyProtocol.BuildPowerCommand(on));
            NotifyStatus(on ? "ON" : "OFF");
        }

        public async Task SetHsvAsync(int h, int s, int v)
            => await Write(HelloFairyProtocol.BuildColorCommand(h, s, v));

        public async Task SetPresetAsync(byte id, int b)
            => await Write(HelloFairyProtocol.BuildPresetCommand(id, b));

        public Task TurnOffAsync() => SetPowerAsync(false);

        private void NotifyStatus(string m) => StatusChanged?.Invoke(this, m);
    }
}
