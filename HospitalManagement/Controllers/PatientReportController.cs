using HospitalManagement.Models;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Services;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.Controllers
{
    /// <summary>
    /// Patient Report tab: serves the report page and the JSON endpoint used by patient-report.js.
    /// No try/catch here: errors bubble up to GlobalExceptionHandlerMiddleware.
    /// </summary>
    public class PatientReportController : Controller
    {
        private readonly IPatientReportService _reportService;

        public PatientReportController(IPatientReportService reportService)
        {
            _reportService = reportService;
        }

        // ---------- Page ----------

        // GET /PatientReport
        public IActionResult Index()
        {
            ViewData["ActiveTab"] = "Report";
            return View();
        }

        // GET /PatientReport/Details/5  (opened in a new tab from the report)
        [HttpGet("PatientReport/Details/{id:long}")]
        public IActionResult Details(long id)
        {
            ViewData["ActiveTab"] = "Report";
            ViewData["HideTabs"] = true;
            ViewData["RegistryId"] = id;
            return View();
        }

        // ---------- JSON endpoints (default route: /PatientReport/{action}/{id?}) ----------

        // GET /PatientReport/GetReport?fromDate=2026-12-01&toDate=2026-12-31&status=10&payment=20
        //     &page=1&pageSize=10&search=&sortBy=age&sortDir=desc   (server-side DataTable)
        [HttpGet]
        public async Task<IActionResult> GetReport([FromQuery] PatientReportFilterDto filter, [FromQuery] PageRequest request)
        {
            var report = await _reportService.GetReportAsync(filter, request);
            return Json(ApiResponse<PatientReportDto>.Ok(report));
        }

        //GET /PatientReport/GetDetail/5  (full report of one registry)
        [HttpGet]
        public async Task<IActionResult> GetDetail(long id)
        {
            var detail = await _reportService.GetDetailAsync(id);
            return Json(ApiResponse<PatientDetailDto>.Ok(detail));
        }
    }
}
