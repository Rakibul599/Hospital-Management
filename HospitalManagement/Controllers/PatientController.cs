using HospitalManagement.Exceptions;
using HospitalManagement.Models;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Services;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.Controllers
{
    /// <summary>
    /// Patients tab: serves the page and the JSON endpoints used by patient.js.
    /// No try/catch here: errors bubble up to GlobalExceptionHandlerMiddleware.
    /// </summary>
    public class PatientController : Controller
    {
        private readonly IPatientService _patientService;

        public PatientController(IPatientService patientService)
        {
            _patientService = patientService;
        }

        // ---------- Page ----------

        // GET /Patient/Index (default route)
        public IActionResult Index()
        {
            ViewData["ActiveTab"] = "Patients";
            return View();
        }

        // ---------- API ----------

        [HttpGet("api/patients")]
        public async Task<IActionResult> GetAll()
        {
            var patients = await _patientService.GetAllAsync();
            return Json(ApiResponse<IEnumerable<PatientDto>>.Ok(patients));
        }

        [HttpGet("api/patients/{id:long}")]
        public async Task<IActionResult> GetById(long id)
        {
            var patient = await _patientService.GetByIdAsync(id);
            return Json(ApiResponse<PatientDto>.Ok(patient));
        }

        [HttpPost("api/patients")]
        public async Task<IActionResult> Create([FromBody] PatientCreateDto? dto)
        {
            if (dto is null)
            {
                throw new AppValidationException(new Dictionary<string, string[]>
                {
                    ["request"] = ["Invalid request body."]
                });
            }

            var created = await _patientService.CreateAsync(dto);
            return CreatedAtAction(nameof(GetById), new { id = created.Id },
                ApiResponse<PatientDto>.Ok(created, "Patient saved successfully."));
        }
    }
}
