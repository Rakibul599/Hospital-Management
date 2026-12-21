using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Entities;
using NHibernate;
using NHibernate.Transform;
using ISession = NHibernate.ISession;

namespace HospitalManagement.Repositories
{
    public interface IDoctorRepository
    {
        /// <summary>
        /// Doctors with the given status, grouped by specialization (otherGroup when empty).
        /// Groups in the order their first doctor was added (by Id), otherGroup last,
        /// doctors by Id inside a group.
        /// </summary>
        Task<IEnumerable<DoctorGroupDto>> GetByStatusGroupedAsync(int status, string otherGroup);
        /// <summary>True if a doctor with this id exists (validation only).</summary>
        Task<bool> ExistsAsync(int id);
        /// <summary>True if the doctor exists and has this status (validation only).</summary>
        Task<bool> HasStatusAsync(int id, int status);
    }

    /// <summary>
    /// Doctors data access: raw SQL through NHibernate IQuery; rows become objects
    /// with SetResultTransformer(AliasToBean), so column aliases match property names.
    /// </summary>
    public class DoctorRepository : IDoctorRepository
    {
        private readonly ISession _session;

        public DoctorRepository(ISession session)
        {
            _session = session;
        }

        public async Task<IEnumerable<DoctorGroupDto>> GetByStatusGroupedAsync(int status, string otherGroup)
        {
            // Only the columns the dropdown needs. SQL decides the order; LINQ only groups.
            const string sql = @"
                WITH D AS (
                    SELECT  Id, FullName, Specialization,
                            ISNULL(NULLIF(TRIM(Specialization), N''), :OtherGroup) AS GroupKey
                    FROM    dbo.Doctors
                    WHERE   Status = :Status
                )
                SELECT  Id, FullName, Specialization,
                        FIRST_VALUE(GroupKey) OVER (PARTITION BY GroupKey ORDER BY Id) AS GroupName
                FROM    D
                ORDER BY CASE WHEN GroupKey = :OtherGroup THEN 1 ELSE 0 END,
                         MIN(Id) OVER (PARTITION BY GroupKey),
                         Id;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Status", status, NHibernateUtil.Int32)
                .SetParameter("OtherGroup", otherGroup, NHibernateUtil.String)
                .SetResultTransformer(Transformers.AliasToBean<DoctorGroupRow>());

            var rows = await query.ListAsync<DoctorGroupRow>();

            // GroupBy keeps the SQL order: groups in order of their first row, doctors in row order.
            return rows.GroupBy(r => r.GroupName, StringComparer.OrdinalIgnoreCase)
                       .Select(g => new DoctorGroupDto
                       {
                           Specialization = g.Key,
                           Doctors = g.Select(r => new DoctorDto
                           {
                               Id = r.Id,
                               FullName = r.FullName,
                               Specialization = r.Specialization
                           }).ToList()
                       })
                       .ToList();
        }

        public async Task<bool> ExistsAsync(int id)
        {
            const string sql = @"
                SELECT CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.Doctors WHERE Id = :Id
                ) THEN 1 ELSE 0 END AS Found;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Id", id, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<ExistsRow>());

            var row = await query.UniqueResultAsync<ExistsRow>();
            return row.Found == 1;
        }

        public async Task<bool> HasStatusAsync(int id, int status)
        {
            const string sql = @"
                SELECT CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.Doctors WHERE Id = :Id AND Status = :Status
                ) THEN 1 ELSE 0 END AS Found;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Id", id, NHibernateUtil.Int32)
                .SetParameter("Status", status, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<ExistsRow>());

            var row = await query.UniqueResultAsync<ExistsRow>();
            return row.Found == 1;
        }

        // One row of the grouped dropdown query (aliases = property names)
        private sealed class DoctorGroupRow
        {
            public int Id { get; set; }
            public string? FullName { get; set; }
            public string? Specialization { get; set; }
            public string GroupName { get; set; } = string.Empty;
        }

        // EXISTS check: 1 = found, 0 = not found
        private sealed class ExistsRow
        {
            public int Found { get; set; }
        }
    }
}
