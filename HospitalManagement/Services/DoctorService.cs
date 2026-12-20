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
        /// Active doctors grouped by specialization ("Other" for none, listed last).
        /// No loop here: the repository already returns the groups.
        /// </summary>
        public Task<IEnumerable<DoctorGroupDto>> GetActiveGroupedAsync()
            => _doctorRepository.GetByStatusGroupedAsync((int)DoctorStatus.Active, OtherGroup);

    }
}
