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

        // ---------- JSON endpoints (default route: /PatientRegistry/{action}/{id?}) ----------

        // GET /PatientRegistry/GetAll?page=1&pageSize=10&search=&sortBy=admitDate&sortDir=desc
        // One page of the list (server-side DataTable)
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] PageRequest request)
        {
            var result = await _registryService.GetPagedAsync(request);
            return Json(ApiResponse<PagedResult<PatientRegistryDto>>.Ok(result));
        }

        // POST /PatientRegistry/Create
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] PatientRegistryCreateDto? dto)
        {


            await _registryService.CreateAsync(dto);
            return new JsonResult(new ApiResponse<object> { Success = true, Message = "Registry saved successfully." })
            {
                StatusCode = StatusCodes.Status201Created
            };
        }

        // GET /PatientRegistry/GetReleaseBill/5?releaseDate=2026-12-17T17:03
        [HttpGet]
        public async Task<IActionResult> GetReleaseBill(long id, [FromQuery] string? releaseDate)
        {
            var bill = await _registryService.GetReleaseBillAsync(id, releaseDate);
            return Json(ApiResponse<ReleaseBillDto>.Ok(bill));
        }

        // POST /PatientRegistry/Release/5
        [HttpPost]
        public async Task<IActionResult> Release(long id, [FromBody] PatientRegistryReleaseDto? dto)
        {


            var released = await _registryService.ReleaseAsync(id, dto);
            var message = released ? "Patient released successfully." : "Partial payment recorded successfully.";
            return Json(new ApiResponse<object> { Success = true, Message = message });
        }


    }
}
