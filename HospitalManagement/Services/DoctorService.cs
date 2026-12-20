using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Enums;
using HospitalManagement.Repositories;

namespace HospitalManagement.Services
{
    public interface IDoctorService
    {
        Task<IEnumerable<DoctorGroupDto>> GetActiveGroupedAsync();
    }

    public class DoctorService : IDoctorService
    {
        private const string OtherGroup = "Other";

        private readonly IDoctorRepository _doctorRepository;

        public DoctorService(IDoctorRepository doctorRepository)
        {
            _doctorRepository = doctorRepository;
        }

        /// <summary>
        /// Active doctors grouped by specialization. The SQL query gives each doctor
        /// its group name and returns them already in group order (groups in the order
        /// their first doctor was added, "Other" last), so here a new group starts
        /// whenever the group name changes.
        /// </summary>
        public async Task<IEnumerable<DoctorGroupDto>> GetActiveGroupedAsync()
        {
            var doctors = await _doctorRepository.GetByStatusGroupedAsync((int)DoctorStatus.Active, OtherGroup);

            var groups = new List<DoctorGroupDto>();
            List<DoctorDto>? current = null;

            foreach (var d in doctors)
            {
                var groupName = d.GroupName ?? OtherGroup;

                if (current is null || !string.Equals(groups[^1].Specialization, groupName, StringComparison.OrdinalIgnoreCase))
                {
                    current = new List<DoctorDto>();
                    groups.Add(new DoctorGroupDto { Specialization = groupName, Doctors = current });
                }

                current.Add(new DoctorDto
                {
                    Id = d.Id,
                    FullName = d.FullName,
                    Specialization = d.Specialization
                });
            }

            return groups;
        }
    }
}
