/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : OracleDynamicParameters.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - Dapper와 Oracle.ManagedDataAccess를 함께 사용할 때 
 *    OracleParameter 객체를 동적으로 구성하기 위한 헬퍼 클래스
 *  - 주요 기능:
 *      ① OracleParameter 리스트 관리 (입력, 출력, 입출력 지원)
 *      ② Dapper의 SqlMapper.IDynamicParameters 인터페이스 구현
 *      ③ Stored Procedure 및 PL/SQL 블록 호출 시 유연한 파라미터 바인딩 제공
 * 
 * Characteristics :
 *  - Dapper 기본 DynamicParameters는 OracleDbType을 직접 지정할 수 없으므로,
 *    OracleDynamicParameters는 OracleDbType, Direction 등을 세밀하게 제어 가능
 * 
 * Dependencies :
 *  - Dapper
 *  - Dapper.Oracle
 *  - Oracle.ManagedDataAccess.Client
 * 
 * Used by :
 *  - Repository 계층 (예: UserRepository, ChatRepository)
 *  - Stored Procedure 호출, Cursor 리턴 처리 등
 *****************************************************************************************/

using Dapper;
using Dapper.Oracle;
using Oracle.ManagedDataAccess.Client;
using System.Data;

namespace KyoboChatServer.Util
{
    /// <summary>
    /// ✅ Oracle Dynamic Parameters Helper
    /// - Dapper와 함께 OracleParameter를 동적으로 구성하기 위한 유틸리티 클래스
    /// </summary>
    public class OracleDynamicParameters : SqlMapper.IDynamicParameters
    {
        // 🔒 내부 OracleParameter 리스트
        private readonly List<OracleParameter> _parameters = new();

        /**********************************************
         * 📥 파라미터 추가
         * - 이름, 값, 타입, 방향을 지정하여 OracleParameter 생성
         **********************************************/
        public void Add(string name, object value = null, OracleMappingType? dbType = null,
            ParameterDirection direction = ParameterDirection.Input)
        {
            var p = new OracleParameter
            {
                ParameterName = name,
                Value = value ?? DBNull.Value,
                Direction = direction
            };

            if (dbType.HasValue)
                p.OracleDbType = (OracleDbType)dbType.Value;

            _parameters.Add(p);
        }

        /**********************************************
         * ⚙️ Dapper 내부에서 호출되는 메서드
         * - 실제 OracleCommand에 파라미터 리스트를 추가
         **********************************************/
        public void AddParameters(IDbCommand command, SqlMapper.Identity identity)
        {
            var oracleCommand = (OracleCommand)command;
            oracleCommand.Parameters.AddRange(_parameters.ToArray());
        }
    }
}