using FFmpeg.AutoGen;
using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using static Vortice.Direct3D11.D3D11;
using ID3D11Device = Vortice.Direct3D11.ID3D11Device;
using ID3D11DeviceContext = Vortice.Direct3D11.ID3D11DeviceContext;
using ID3D11Texture2D = Vortice.Direct3D11.ID3D11Texture2D;

namespace KyoboChatClient.Class
{
    /// <summary>
    /// ✅ Direct3D11 + FFmpeg 기반 H.264 인코더 (완전 I-Frame)
    /// </summary>
    public unsafe class DxgiH264Encoder : IDisposable
    {
        private readonly ID3D11Device _device;
        private readonly ID3D11DeviceContext _context;
        private readonly IDXGIOutputDuplication? _duplication;

        private readonly AVCodecContext* _codecContext;
        private readonly AVCodec* _codec;
        private readonly AVFrame* _frame;
        private readonly AVPacket* _packet;
        private readonly SwsContext* _swsCtx;

        private readonly int _width;
        private readonly int _height;
        private readonly int _fps = 30;
        private readonly int _bitrate = 3_000_000;

        public DxgiH264Encoder(int width = 1920, int height = 1080)
        {
            _width = width;
            _height = height;

            // ✅ Direct3D11 디바이스 생성
            D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.None,
                null, out _device, out _context);

            // ✅ Output Duplication
            try
            {
                using var dxgiDevice = _device.QueryInterface<IDXGIDevice>();
                using var adapter = dxgiDevice.GetAdapter();
                adapter.EnumOutputs(0, out IDXGIOutput? output);
                if (output != null)
                {
                    using var output1 = output.QueryInterface<IDXGIOutput1>();
                    _duplication = output1.DuplicateOutput(_device);
                    Console.WriteLine("✅ DXGI Output duplication initialized");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ 화면 복제 초기화 실패 → 소프트웨어 모드로 전환: {ex.Message}");
                _duplication = null;
            }

            // ✅ FFmpeg 인코더 초기화
            ffmpeg.av_log_set_level(ffmpeg.AV_LOG_ERROR);
            _codec = ffmpeg.avcodec_find_encoder(AVCodecID.AV_CODEC_ID_H264);
            if (_codec == null)
                throw new Exception("❌ H.264 인코더를 찾을 수 없습니다.");

            _codecContext = ffmpeg.avcodec_alloc_context3(_codec);
            _codecContext->width = width;
            _codecContext->height = height;
            _codecContext->time_base = new AVRational { num = 1, den = _fps };
            _codecContext->framerate = new AVRational { num = _fps, den = 1 };
            _codecContext->pix_fmt = AVPixelFormat.AV_PIX_FMT_YUV420P;
            _codecContext->bit_rate = _bitrate;
            _codecContext->gop_size = 1;        // I-frame only
            _codecContext->max_b_frames = 0;

            AVDictionary* opts = null;
            ffmpeg.av_dict_set(&opts, "preset", "ultrafast", 0);
            ffmpeg.av_dict_set(&opts, "tune", "zerolatency", 0);
            ffmpeg.av_dict_set(&opts, "profile", "baseline", 0);
            ffmpeg.av_opt_set(_codecContext->priv_data, "intra_refresh", "1", 0);

            if (ffmpeg.avcodec_open2(_codecContext, _codec, &opts) < 0)
                throw new Exception("❌ H.264 인코더 초기화 실패");

            // ✅ 프레임/패킷 초기화
            _frame = ffmpeg.av_frame_alloc();
            _frame->format = (int)_codecContext->pix_fmt;
            _frame->width = _codecContext->width;
            _frame->height = _codecContext->height;
            ffmpeg.av_frame_get_buffer(_frame, 32);

            _packet = ffmpeg.av_packet_alloc();

            // ✅ 색공간 변환 (BGRA → YUV420)
            _swsCtx = ffmpeg.sws_getContext(width, height, AVPixelFormat.AV_PIX_FMT_BGRA,
                                            width, height, AVPixelFormat.AV_PIX_FMT_YUV420P,
                                            ffmpeg.SWS_BILINEAR, null, null, null);

            Console.WriteLine("✅ DxgiH264Encoder 초기화 완료");
        }

        public byte[] EncodeNextFrame()
        {
            if (_duplication == null)
                return Array.Empty<byte>();

            IDXGIResource? resource = null;
            try
            {
                // ✅ ① 화면 캡처
                var result = _duplication.AcquireNextFrame(100, out _, out resource);
                if (result.Code == unchecked((int)0x887A0027)) // DXGI_ERROR_WAIT_TIMEOUT
                    return Array.Empty<byte>();
                if (result.Failure)
                    return Array.Empty<byte>();

                using var tex = resource.QueryInterface<ID3D11Texture2D>();
                var desc = tex.Description;

                // ✅ ② CPU 접근용 스테이징 버퍼
                using var staging = _device.CreateTexture2D(new Texture2DDescription
                {
                    Width = desc.Width,
                    Height = desc.Height,
                    Format = desc.Format, // 원본 포맷 그대로 사용
                    CPUAccessFlags = CpuAccessFlags.Read,
                    BindFlags = BindFlags.None,
                    Usage = ResourceUsage.Staging,
                    MipLevels = 1,
                    ArraySize = 1,
                    SampleDescription = new SampleDescription(1, 0)
                });

                _context.CopyResource(staging, tex);

                // ✅ ③ BGRA → byte[] 복사 (RowPitch 고려)
                var map = _context.Map(staging, 0, MapMode.Read, 0);
                int bytesPerPixel = 4;
                int rowPitch = (int)map.RowPitch;
                byte[] bgraData = new byte[_width * _height * bytesPerPixel];

                fixed (byte* dst = bgraData)
                {
                    byte* src = (byte*)map.DataPointer;
                    for (int y = 0; y < _height; y++)
                    {
                        Buffer.MemoryCopy(src + y * rowPitch, dst + y * _width * bytesPerPixel,
                                          _width * bytesPerPixel, _width * bytesPerPixel);
                    }
                }

                _context.Unmap(staging, 0);

                // ✅ ④ BGRA → YUV420 변환
                fixed (byte* src = bgraData)
                {
                    ffmpeg.av_frame_make_writable(_frame);
                    byte_ptrArray8 srcData = new byte_ptrArray8 { [0] = src };
                    int_array8 srcLineSize = new int_array8 { [0] = _width * bytesPerPixel };
                    ffmpeg.sws_scale(_swsCtx, srcData, srcLineSize, 0, _height,
                                     _frame->data, _frame->linesize);
                }

                // ✅ ⑤ 인코딩
                if (ffmpeg.avcodec_send_frame(_codecContext, _frame) < 0)
                    return Array.Empty<byte>();

                ffmpeg.av_packet_unref(_packet);
                if (ffmpeg.avcodec_receive_packet(_codecContext, _packet) == 0)
                {
                    byte[] encoded = new byte[_packet->size];
                    Marshal.Copy((IntPtr)_packet->data, encoded, 0, _packet->size);
                    ffmpeg.av_packet_unref(_packet);
                    return encoded;
                }

                return Array.Empty<byte>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Encode Error] {ex.Message}");
                return Array.Empty<byte>();
            }
            finally
            {
                try { _duplication.ReleaseFrame(); } catch { }
                resource?.Dispose();
            }
        }

        public void Dispose()
        {
            _duplication?.Dispose();
            _context?.Dispose();
            _device?.Dispose();

            if (_codecContext != null)
            {
                AVCodecContext* ctx = _codecContext;
                ffmpeg.avcodec_free_context(&ctx);
            }

            if (_frame != null)
            {
                AVFrame* frame = _frame;
                ffmpeg.av_frame_free(&frame);
            }

            if (_packet != null)
            {
                AVPacket* pkt = _packet;
                ffmpeg.av_packet_free(&pkt);
            }

            if (_swsCtx != null)
                ffmpeg.sws_freeContext(_swsCtx);

            Console.WriteLine("🧹 DxgiH264Encoder 리소스 해제 완료");
        }
    }
}
