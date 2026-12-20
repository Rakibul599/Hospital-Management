using HospitalManagement.Models.DTOs;

namespace HospitalManagement.Models
{
    /// <summary>
    /// Dropdown data for the Medical Tests page.
    /// </summary>
    public class MedicalTestPageViewModel
    {
        public IEnumerable<RegistryDropdownDto> AdmittedRegistries { get; set; } = [];
        public IEnumerable<TestCategoryGroupDto> TestGroups { get; set; } = [];
    }
}
