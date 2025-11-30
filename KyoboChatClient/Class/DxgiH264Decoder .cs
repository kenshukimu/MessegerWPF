using FFmpeg.AutoGen;
using System.Runtime.InteropServices;

namespace KyoboChatClient.Class
{
    /// <summary>
    /// ✅ H.264 디코더 (FFmpeg 기반)
    /// - 입력: H.264 바이트 스트림
    /// - 출력: BGRA byte[]
    /// - MediaFoundation 버전과 동일한 인터페이스
    /// </summary>
    public unsafe class DxgiH264Decoder : IDisposable
    {
        private AVCodecContext* _codecContext;
        private AVCodecParserContext* _parser;
        private AVFrame* _frame;
        private AVPacket* _packet;
        private SwsContext* _swsCtx;

        private byte_ptrArray4 _dstData;
        private int_array4 _dstLinesize;
        private byte[]? _lastFrame;

        private readonly int _width;
        private readonly int _height;

        public DxgiH264Decoder(int width = 1920, int height = 1080)
        {
            _width = width;
            _height = height;

            ffmpeg.av_log_set_level(ffmpeg.AV_LOG_ERROR);

            AVCodec* codec = ffmpeg.avcodec_find_decoder(AVCodecID.AV_CODEC_ID_H264);
            if (codec == null)
                throw new ApplicationException("❌ H.264 디코더를 찾을 수 없습니다.");

            _parser = ffmpeg.av_parser_init((int)AVCodecID.AV_CODEC_ID_H264);
            if (_parser == null)
                throw new ApplicationException("❌ 파서 초기화 실패");

            _codecContext = ffmpeg.avcodec_alloc_context3(codec);
            if (ffmpeg.avcodec_open2(_codecContext, codec, null) < 0)
                throw new ApplicationException("❌ 디코더 초기화 실패");

            _packet = ffmpeg.av_packet_alloc();
            _frame = ffmpeg.av_frame_alloc();

            // ✅ YUV420P → BGRA 변환용 컨텍스트 생성
            _swsCtx = ffmpeg.sws_getContext(
                width, height, AVPixelFormat.AV_PIX_FMT_YUV420P,
                width, height, AVPixelFormat.AV_PIX_FMT_BGRA,
                ffmpeg.SWS_BILINEAR, null, null, null);

            if (_swsCtx == null)
                throw new ApplicationException("❌ sws_getContext 실패");

            // ✅ 출력 버퍼 사전 할당 (재사용)
            int bufferSize = ffmpeg.av_image_alloc(
                ref _dstData, ref _dstLinesize,
                width, height,
                AVPixelFormat.AV_PIX_FMT_BGRA, 1);

            if (bufferSize < 0)
                throw new ApplicationException("❌ av_image_alloc 실패");

            Console.WriteLine("✅ FFmpeg 기반 DxgiH264Decoder 초기화 완료");
        }

        /// <summary>
        /// ✅ H.264 바이트 → BGRA 프레임 디코딩
        /// </summary>
        public byte[] DecodeFrame(byte[] h264Data)
        {
            if (h264Data == null || h264Data.Length == 0)
                return Array.Empty<byte>();

            fixed (byte* pData = h264Data)
            {
                byte* data = pData;
                int dataSize = h264Data.Length;

                while (dataSize > 0)
                {
                    int bytesUsed = ffmpeg.av_parser_parse2(
                        _parser, _codecContext,
                        &_packet->data, &_packet->size,
                        data, dataSize,
                        ffmpeg.AV_NOPTS_VALUE, ffmpeg.AV_NOPTS_VALUE, 0);

                    if (bytesUsed < 0)
                        break;

                    data += bytesUsed;
                    dataSize -= bytesUsed;

                    if (_packet->size > 0)
                    {
                        if (ffmpeg.avcodec_send_packet(_codecContext, _packet) == 0)
                        {
                            while (ffmpeg.avcodec_receive_frame(_codecContext, _frame) == 0)
                            {
                                // 완전한 프레임만 변환
                                var bgra = ConvertFrameToBGRA(_frame);

                                // 🔹 동일 프레임 중복 출력 방지
                                if (_lastFrame != null &&
                                    _lastFrame.Length == bgra.Length &&
                                    bgra.AsSpan().SequenceEqual(_lastFrame))
                                {
                                    return Array.Empty<byte>(); // 중복이면 스킵
                                }

                                _lastFrame = bgra;
                                return bgra;
                            }
                        }
                    }
                }
            }

            return Array.Empty<byte>();
        }

        /// <summary>
        /// ✅ YUV420P → BGRA 변환
        /// </summary>
        private byte[] ConvertFrameToBGRA(AVFrame* frame)
        {
            ffmpeg.sws_scale(
                _swsCtx,
                frame->data,
                frame->linesize,
                0,
                _height,
                _dstData,
                _dstLinesize);

            int dataSize = _dstLinesize[0] * _height;
            byte[] managedArray = new byte[dataSize];
            Marshal.Copy((IntPtr)_dstData[0], managedArray, 0, dataSize);
            return managedArray;
        }

        public void Dispose()
        {
            if (_parser != null)
            {
                ffmpeg.av_parser_close(_parser);
                _parser = null;
            }

            if (_codecContext != null)
            {
                AVCodecContext* ctx = _codecContext;
                ffmpeg.avcodec_free_context(&ctx);
                _codecContext = null;
            }

            if (_frame != null)
            {
                AVFrame* frame = _frame;
                ffmpeg.av_frame_free(&frame);
                _frame = null;
            }

            if (_packet != null)
            {
                AVPacket* pkt = _packet;
                ffmpeg.av_packet_free(&pkt);
                _packet = null;
            }

            if (_swsCtx != null)
            {
                ffmpeg.sws_freeContext(_swsCtx);
                _swsCtx = null;
            }

            if (_dstData[0] != null)
            {
                ffmpeg.av_free(_dstData[0]);
                _dstData[0] = null;
            }

            _lastFrame = null;
            Console.WriteLine("🧹 DxgiH264Decoder 리소스 해제 완료");
        }
    }
}
