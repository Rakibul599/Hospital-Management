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

       

        // GET /Patient/GetAll?page=1  -> 10 patients per page
        [HttpGet]
        public async Task<IActionResult> GetAll(int page = 1)
        {
            var result = await _patientService.GetPagedAsync(page);
            return Json(ApiResponse<PagedResult<PatientDto>>.Ok(result));
        }


        [HttpPost]
        public async Task<IActionResult> Create([FromBody] PatientCreateDto? dto)
        {

            await _patientService.CreateAsync(dto);

            return new JsonResult(new ApiResponse<object> { Success = true, Message = "Patient saved successfully." })
            {
                StatusCode = StatusCodes.Status201Created
            };
        }
    }
}
