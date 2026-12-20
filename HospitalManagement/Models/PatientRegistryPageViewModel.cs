using HospitalManagement.Models.DTOs;

namespace HospitalManagement.Models
{
    /// <summary>
    /// Dropdown data for the Patient Registry page.
    /// </summary>
    public class PatientRegistryPageViewModel
    {
        public IEnumerable<PatientDropdownDto> Patients { get; set; } = [];
        public IEnumerable<DoctorGroupDto> DoctorGroups { get; set; } = [];
    }
}
