using HospitalManagement.Exceptions;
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
                AdmittedRegistries = await _registryService.GetAdmittedAsync(),
                TestGroups = await _testCatalogService.GetActiveGroupedAsync()
            };

            return View(model);
        }

        // ---------- API ----------

        [HttpGet("api/medical-tests")]
        public async Task<IActionResult> GetAll()
        {
            var tests = await _medicalTestService.GetAllAsync();
            return Json(ApiResponse<IEnumerable<MedicalTestDto>>.Ok(tests));
        }

        [HttpGet("api/medical-tests/{id:long}")]
        public async Task<IActionResult> GetById(long id)
        {
            var test = await _medicalTestService.GetByIdAsync(id);
            return Json(ApiResponse<MedicalTestDto>.Ok(test));
        }

        [HttpPost("api/medical-tests")]
        public async Task<IActionResult> Create([FromBody] MedicalTestCreateDto? dto)
        {
            if (dto is null)
            {
                throw new AppValidationException(new Dictionary<string, string[]>
                {
                    ["request"] = ["Invalid request body."]
                });
            }

            var created = await _medicalTestService.CreateAsync(dto);
            return CreatedAtAction(nameof(GetById), new { id = created.Id },
                ApiResponse<MedicalTestDto>.Ok(created, "Test saved successfully."));
        }
    }
}
