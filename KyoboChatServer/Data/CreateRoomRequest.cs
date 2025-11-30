/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : CreateRoomRequest.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 채팅방 생성 요청(Request) DTO
 *  - 클라이언트가 새로운 채팅방을 생성할 때 전달하는 데이터 구조
 *  - 주요 구성:
 *      ① RoomName  : 채팅방 이름
 *      ② UserIds   : 채팅방에 포함될 사용자 ID 목록
 * 
 * Used by :
 *  - ChatController (POST /api/chat/room)
 *  - ChatService.CreateOrGetChatRoomAsync()
 *****************************************************************************************/

namespace KyoboChatServer.Data
{
    /// <summary>
    /// ✅ 채팅방 생성 요청 데이터 모델
    /// - REST API에서 클라이언트가 방 생성 시 전송하는 DTO
    /// </summary>
    public class CreateRoomRequest
    {
        /// <summary>
        /// 채팅방 이름
        /// </summary>
        public string RoomName { get; set; }

        /// <summary>
        /// 채팅방에 포함될 사용자 ID 목록
        /// </summary>
        public List<string> UserIds { get; set; }
    }
}