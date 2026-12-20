using HospitalManagement.Models;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Services;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.Controllers
{
    /// <summary>
    /// Medical Tests tab: serves the page and the JSON endpoints used by medical-test.js.
    /// No try/catch here: errors bubble up to GlobalExceptionHandlerMiddleware.
    /// </summary>
    public class MedicalTestController : Controller
    {
        private readonly IMedicalTestService _medicalTestService;
        private readonly IPatientRegistryService _registryService;
        private readonly ITestCatalogService _testCatalogService;

        public MedicalTestController(
            IMedicalTestService medicalTestService,
            IPatientRegistryService registryService,
            ITestCatalogService testCatalogService)
        {
            _medicalTestService = medicalTestService;
            _registryService = registryService;
            _testCatalogService = testCatalogService;
        }

        // ---------- Page ----------

        // GET /MedicalTest
        public async Task<IActionResult> Index()
        {
            ViewData["ActiveTab"] = "MedicalTests";

            var model = new MedicalTestPageViewModel
            {
                AdmittedRegistries = await _registryService.GetAdmittedDropdownAsync(),
                TestGroups = await _testCatalogService.GetActiveGroupedAsync()
            };

            return View(model);
        }

        // ---------- JSON endpoints (default route: /MedicalTest/{action}) ----------

        // GET /MedicalTest/GetAll
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var tests = await _medicalTestService.GetAllAsync();
            return Json(ApiResponse<IEnumerable<MedicalTestDto>>.Ok(tests));
        }

        // POST /MedicalTest/Create
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] MedicalTestCreateDto? dto)
        {
            if (dto is null)
                return BadRequest(new ApiResponse<object> { Success = false, Message = "Invalid request body." });

            var created = await _medicalTestService.CreateAsync(dto);
            return new JsonResult(ApiResponse<MedicalTestDto>.Ok(created, "Test saved successfully."))
            {
                StatusCode = StatusCodes.Status201Created
            };
        }
    }
}
