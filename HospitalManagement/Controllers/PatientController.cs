using System.Text.Json;
using HospitalManagement.Exceptions;
using HospitalManagement.Models;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Services;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.Controllers
{
    /// <summary>
    /// Patients tab: serves the page and the JSON endpoints used by patient.js.
    /// Validation errors are caught in Create; any other error bubbles up to GlobalExceptionHandlerMiddleware.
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

       

        // GET /Patient/GetAll?page=1&pageSize=25&search=rakib
        // pageSize: 10, 25, 50 or 100 (chosen on the page); search is optional
        [HttpGet]
        public async Task<IActionResult> GetAll(int page = 1, int pageSize = 10, string? search = null)
        {
            var result = await _patientService.GetPagedAsync(page, pageSize, search);
            return Json(ApiResponse<PagedResult<PatientDto>>.Ok(result));
        }


        [HttpPost]
        public async Task<IActionResult> Create([FromBody] PatientCreateDto? dto)
        {
            try
            {
                await _patientService.CreateAsync(dto);
            }
            catch (AppValidationException ex)
            {
                // Caught here (not in the middleware) so the Visual Studio debugger
                // does not stop on every validation error. Keys are camelCase to
                // match the form field ids in patient.js (e.g. "fullName").
                return BadRequest(new ApiResponse<object>
                {
                    Success = false,
                    Message = ex.Message,
                    Errors = ex.Errors.ToDictionary(
                        e => JsonNamingPolicy.CamelCase.ConvertName(e.Key),
                        e => e.Value)
                });
            }

            return new JsonResult(new ApiResponse<object> { Success = true, Message = "Patient saved successfully." })
            {
                StatusCode = StatusCodes.Status201Created
            };
        }
    }
}
