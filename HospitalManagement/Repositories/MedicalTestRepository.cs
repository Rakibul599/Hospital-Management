using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Entities;
using HospitalManagement.Services;
using NHibernate;
using NHibernate.Transform;
using ISession = NHibernate.ISession;

namespace HospitalManagement.Repositories
{
    public interface IMedicalTestRepository
    {
        Task<IEnumerable<MedicalTestDto>> GetAllAsync();
        Task<long> InsertAsync(MedicalTest test);
    }

    /// <summary>
    /// MedicalTests data access: raw SQL through NHibernate IQuery; rows become
    /// MedicalTest objects with SetResultTransformer(AliasToBean), then display DTOs.
    /// </summary>
    public class MedicalTestRepository : IMedicalTestRepository
    {
        // Only the columns the Medical Test Records table shows + patient and test names via JOIN
        private const string SelectWithJoins = @"
            SELECT  m.Id, m.RegistryId, m.TestId, m.TestDate, m.TestAmount, m.ResultRemarks,
                    p.FullName AS PatientName,
                    c.TestName AS TestName
            FROM    dbo.MedicalTests m
                    INNER JOIN dbo.PatientRegistry r ON r.Id = m.RegistryId
                    INNER JOIN dbo.Patient         p ON p.Id = r.PatientId
                    INNER JOIN dbo.TestCatalog     c ON c.Id = m.TestId";

        private readonly ISession _session;

        public MedicalTestRepository(ISession session)
        {
            _session = session;
        }

        public async Task<IEnumerable<MedicalTestDto>> GetAllAsync()
        {
            IQuery query = _session.CreateSQLQuery(SelectWithJoins + " ORDER BY m.Id;")
                .SetResultTransformer(Transformers.AliasToBean<MedicalTest>());

            var rows = await query.ListAsync<MedicalTest>();
            return rows.Select(ToDto).ToList();
        }

        public async Task<long> InsertAsync(MedicalTest test)
        {
            // The price is always taken from the catalog, inside the same statement
            // (test.TestAmount is not used). OUTPUT returns the new Id.
            const string sql = @"
                INSERT INTO dbo.MedicalTests
                    (RegistryId, TestId, TestDate, TestAmount, ResultRemarks, CreationTime)
                OUTPUT INSERTED.Id
                SELECT  :RegistryId, c.Id, :TestDate, c.TestAmount, :ResultRemarks, GETDATE()
                FROM    dbo.TestCatalog c
                WHERE   c.Id = :TestId;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("RegistryId", test.RegistryId, NHibernateUtil.Int64)
                .SetParameter("TestId", test.TestId, NHibernateUtil.Int32)
                .SetParameter("TestDate", test.TestDate.Date, NHibernateUtil.Date)
                .SetParameter("ResultRemarks", test.ResultRemarks, NHibernateUtil.String);

            // No row inserted only if the test was removed from the catalog after validation
            return await query.UniqueResultAsync<long?>()
                ?? throw new InvalidOperationException($"Test {test.TestId} was not found in the catalog.");
        }

        // Row → MedicalTestDto (display values: T0001, H0001, "20 Dec 2026")
        private static MedicalTestDto ToDto(MedicalTest m) => new()
        {
            Id = m.Id,
            TestCode = $"T{m.Id:D4}",
            RegistryId = m.RegistryId,
            RegistryCode = $"H{m.RegistryId:D4}",
            PatientName = m.PatientName ?? string.Empty,
            TestId = m.TestId,
            TestName = m.TestName ?? string.Empty,
            TestDate = DateDisplay.Format(m.TestDate.Date),
            TestAmount = m.TestAmount,
            ResultRemarks = m.ResultRemarks
        };
    }
}
