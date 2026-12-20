using HospitalManagement.Exceptions;
using HospitalManagement.Models;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Services;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.Controllers
{
    /// <summary>
    /// Patient Registry tab: serves the page and the JSON endpoints used by patient-registry.js.
    /// No try/catch here: errors bubble up to GlobalExceptionHandlerMiddleware.
    /// </summary>
    public class PatientRegistryController : Controller
    {
        private readonly IPatientRegistryService _registryService;
        private readonly IPatientService _patientService;
        private readonly IDoctorService _doctorService;

        public PatientRegistryController(
            IPatientRegistryService registryService,
            IPatientService patientService,
            IDoctorService doctorService)
        {
            _registryService = registryService;
            _patientService = patientService;
            _doctorService = doctorService;
        }

        

        // GET /PatientRegistry
        public async Task<IActionResult> Index()
        {
            ViewData["ActiveTab"] = "Registry";

            var model = new PatientRegistryPageViewModel
            {
                Patients = await _patientService.GetDropdownAsync(),
                DoctorGroups = await _doctorService.GetActiveGroupedAsync()
            };

            return View(model);
        }

        // ---------- API ----------

        [HttpGet("api/patient-registry")]
        public async Task<IActionResult> GetAll()
        {
            var list = await _registryService.GetAllAsync();
            return Json(ApiResponse<IEnumerable<PatientRegistryDto>>.Ok(list));
        }

        [HttpGet("api/patient-registry/{id:long}")]
        public async Task<IActionResult> GetById(long id)
        {
            var registry = await _registryService.GetByIdAsync(id);
            return Json(ApiResponse<PatientRegistryDto>.Ok(registry));
        }

        [HttpPost("api/patient-registry")]
        public async Task<IActionResult> Create([FromBody] PatientRegistryCreateDto? dto)
        {
            if (dto is null)
            {
                throw new AppValidationException(new Dictionary<string, string[]>
                {
                    ["request"] = ["Invalid request body."]
                });
            }

            var created = await _registryService.CreateAsync(dto);
            return CreatedAtAction(nameof(GetById), new { id = created.Id },
                ApiResponse<PatientRegistryDto>.Ok(created, "Registry saved successfully."));
        }

        // GET api/patient-registry/5/release-bill?releaseDate=2026-12-17T17:03
        [HttpGet("api/patient-registry/{id:long}/release-bill")]
        public async Task<IActionResult> GetReleaseBill(long id, [FromQuery] string? releaseDate)
        {
            var bill = await _registryService.GetReleaseBillAsync(id, releaseDate);
            return Json(ApiResponse<ReleaseBillDto>.Ok(bill));
        }

        [HttpPost("api/patient-registry/{id:long}/release")]
        public async Task<IActionResult> Release(long id, [FromBody] PatientRegistryReleaseDto? dto)
        {
            if (dto is null)
            {
                throw new AppValidationException(new Dictionary<string, string[]>
                {
                    ["request"] = ["Invalid request body."]
                });
            }

            var released = await _registryService.ReleaseAsync(id, dto);
            return Json(ApiResponse<PatientRegistryDto>.Ok(released, "Patient released successfully."));
        }
    }
}
