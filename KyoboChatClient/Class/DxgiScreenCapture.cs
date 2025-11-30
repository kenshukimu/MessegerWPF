using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using Vortice.Direct3D;            // ✅ DriverType
using Vortice.Direct3D11;          // ✅ D3D11CreateDevice, ID3D11Device 등
using Vortice.DXGI;                // ✅ DXGI 관련 (IDXGIAdapter, OutputDuplication 등)
using static Vortice.Direct3D11.D3D11;   // ✅ D3D11CreateDevice 함수 사용을 위한 static import


namespace KyoboChatClient.Class
{
    public class DxgiScreenCapture : IDisposable
    {
        private readonly ID3D11Device _device;
        private readonly ID3D11DeviceContext _context;
        private readonly IDXGIOutputDuplication _duplication;

        public DxgiScreenCapture()
        {
            // ✅ 1. Direct3D11 디바이스 생성
            D3D11CreateDevice(
                    (IDXGIAdapter?)null,                // 👈 명시적으로 캐스팅
                    DriverType.Hardware,
                    DeviceCreationFlags.None,
                    null,
                    out _device,
                    out ID3D11DeviceContext _context);  // 👈 out 변수 타입도 명확히 지정


            _context = _device.ImmediateContext;

            // ✅ 2. 어댑터 / 출력 / Duplication 연결
            using var dxgiDevice = _device.QueryInterface<IDXGIDevice>();
            using var adapter = dxgiDevice.GetAdapter();
            adapter.EnumOutputs(0, out IDXGIOutput? output);  // ✅ 3.x 표준 방식
            using var output1 = output!.QueryInterface<IDXGIOutput1>();
            _duplication = output1.DuplicateOutput(_device);
        }

        public byte[] CaptureJpeg()
        {
            try
            {
                var result = _duplication.AcquireNextFrame(1000, out var frameInfo, out var resource);

                if (result.Failure)
                {
                    if (result.Code == Vortice.DXGI.ResultCode.WaitTimeout.Code)
                        return Array.Empty<byte>();

                    Console.WriteLine($"DXGI AcquireNextFrame failed: {result}");
                    return Array.Empty<byte>();
                }

                using var tex = resource.QueryInterface<ID3D11Texture2D>();
                var desc = tex.Description;

                var staging = _device.CreateTexture2D(new Texture2DDescription
                {
                    CPUAccessFlags = CpuAccessFlags.Read,
                    BindFlags = BindFlags.None,
                    Usage = ResourceUsage.Staging,
                    Format = Format.B8G8R8A8_UNorm,
                    Width = desc.Width,
                    Height = desc.Height,
                    MipLevels = 1,
                    ArraySize = 1,
                    SampleDescription = new SampleDescription(1, 0)
                });

                _context.CopyResource(staging, tex);
                var map = _context.Map(staging, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);

                using var bmp = new Bitmap((int)desc.Width, (int)desc.Height, PixelFormat.Format32bppArgb);
                var bmpData = bmp.LockBits(
                    new Rectangle(0, 0, (int)desc.Width, (int)desc.Height),
                    ImageLockMode.WriteOnly,
                    bmp.PixelFormat);

                unsafe
                {
                    for (int y = 0; y < desc.Height; y++)
                    {
                        var src = (byte*)map.DataPointer + y * map.RowPitch;
                        var dst = (byte*)bmpData.Scan0 + y * bmpData.Stride;
                        Buffer.MemoryCopy(src, dst, bmpData.Stride, bmpData.Stride);
                    }
                }

                bmp.UnlockBits(bmpData);
                _context.Unmap(staging, 0);
                _duplication.ReleaseFrame();

                using var ms = new MemoryStream();
                bmp.Save(ms, ImageFormat.Jpeg);
                return ms.ToArray();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[DXGI] Capture Error: {ex.Message}");
                return Array.Empty<byte>();
            }
        }


        public void Dispose()
        {
            _duplication?.Dispose();
            _context?.Dispose();
            _device?.Dispose();
        }
    }
}
