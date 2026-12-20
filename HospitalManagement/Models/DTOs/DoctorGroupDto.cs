namespace HospitalManagement.Models.DTOs
{
    /// <summary>
    /// Doctors of one specialization (one &lt;optgroup&gt; in the doctor dropdown).
    /// </summary>
    public class DoctorGroupDto
    {
        public string? Specialization { get; set; }
        public IEnumerable<DoctorDto> Doctors { get; set; } = [];
    }
}
