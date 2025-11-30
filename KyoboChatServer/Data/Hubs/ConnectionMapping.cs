/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : ConnectionMapping.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - SignalR 클라이언트 연결(Connections)을 관리하는 헬퍼 클래스
 *  - 주요 기능:
 *      ① ConnectionId ↔ UserId, IpAddress 매핑 관리
 *      ② 사용자 접속 및 해제 시 등록/삭제 처리
 *      ③ 현재 연결된 모든 사용자 조회 및 카운트 제공
 * 
 * Characteristics :
 *  - ConcurrentDictionary를 사용하여 멀티스레드 환경에서도 안전하게 동작
 *  - 서버 메모리 내 관리 (DB 비저장)
 * 
 * Dependencies :
 *  - ChatConnectionInfo : 사용자 연결 정보 (UserId, IpAddress 등)
 * 
 * Used by :
 *  - ChatHub (SignalR 허브)
 *  - AdminController (활성 사용자 조회)
 *****************************************************************************************/

using KyoboChatServer.Models;
using System.Collections.Concurrent;

namespace KyoboChatServer.Hubs
{
    /// <summary>
    /// ✅ SignalR 연결 매핑 관리 클래스
    /// - ConnectionId 기준으로 사용자 ID 및 IP를 추적
    /// </summary>
    public class ConnectionMapping
    {
        // 🔒 스레드 안전한 Dictionary (ConnectionId → ChatConnectionInfo)
        private readonly ConcurrentDictionary<string, ChatConnectionInfo> _connections = new();

        /**********************************************
         * 🔗 연결 등록
         * - 새 ConnectionId를 등록하거나 기존 항목 갱신
         **********************************************/
        public void Add(string connectionId, string userId, string ipAddress)
        {
            _connections[connectionId] = new ChatConnectionInfo
            {
                UserId = userId,
                IpAddress = ipAddress
            };
        }

        /**********************************************
         * ❌ 연결 제거
         * - 연결이 종료될 때 ConnectionId 기준으로 삭제
         **********************************************/
        public void Remove(string connectionId)
        {
            _connections.TryRemove(connectionId, out _);
        }

        /**********************************************
          * 📋 전체 연결 목록 조회
          * - 현재 연결된 모든 사용자 반환
          **********************************************/
        public IReadOnlyDictionary<string, ChatConnectionInfo> GetAll() => _connections;

        /**********************************************
         * 🔍 ConnectionId 기준 UserId 조회
         * - 특정 연결의 사용자 식별
         **********************************************/
        public string? GetUserId(string connectionId)
        {
            if (_connections.TryGetValue(connectionId, out var info))
                return info.UserId;

            return null;
        }

        /**********************************************
         * 🔍 특정 사용자(userId)의 모든 연결 ID 조회
         **********************************************/
        public List<string> GetConnectionsByUser(string userId)
        {
            return _connections
                .Where(kv => kv.Value.UserId == userId)
                .Select(kv => kv.Key)
                .ToList();
        }

        /**********************************************
         * ❌ 특정 사용자의 모든 연결 제거
         **********************************************/
        public void RemoveConnectionsByUser(string userId)
        {
            foreach (var kv in _connections.Where(kv => kv.Value.UserId == userId).ToList())
            {
                _connections.TryRemove(kv.Key, out _);
            }
        }

        /**********************************************
         * 🧹 전체 연결 초기화 (서버 재시작 시)
         **********************************************/
        public void Clear()
        {
            _connections.Clear();
        }

        /**********************************************
         * 📊 현재 연결된 사용자 수 반환
         **********************************************/
        public int Count => _connections.Count;
    }
}