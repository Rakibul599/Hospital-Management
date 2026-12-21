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

        // GET /MedicalTest/GetAll?page=1&pageSize=10&search=&sortBy=testDate&sortDir=desc
        // One page of the list (server-side DataTable)
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] PageRequest request)
        {
            var result = await _medicalTestService.GetPagedAsync(request);
            return Json(ApiResponse<PagedResult<MedicalTestDto>>.Ok(result));
        }

        // POST /MedicalTest/Create
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] MedicalTestCreateDto? dto)
        {
            if (dto is null)
                return BadRequest(new ApiResponse<object> { Success = false, Message = "Invalid request body." });

            await _medicalTestService.CreateAsync(dto);
            return new JsonResult(new ApiResponse<object> { Success = true, Message = "Test saved successfully." })
            {
                StatusCode = StatusCodes.Status201Created
            };
        }
    }
}
