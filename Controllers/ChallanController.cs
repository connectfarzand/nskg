using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Nskg.Data;
using Nskg.Extensions;
using Nskg.Helper;
using Nskg.Models;
using Nskg.Models.ViewModels;
using Nskg.Repositories.Interfaces;
using Nskg.Services;

namespace Nskg.Controllers
{
    public class ChallanController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AccountingService _service;
        private readonly IAuditService _audit;

        public ChallanController(ApplicationDbContext context, AccountingService service, IAuditService audit)
        {
            _context = context;
            _service = service;
            _audit = audit; // ✅ ADD
        }
        public IActionResult Index()
        {
            return View();
        }

        [HttpPost]
        public IActionResult GetChallanList()
        {
            try
            {
                var draw = Request.Form["draw"].FirstOrDefault();
                var start = Request.Form["start"].FirstOrDefault();
                var length = Request.Form["length"].FirstOrDefault();
                var searchValue = Request.Form["search[value]"].FirstOrDefault();
                var sortColumnIndex = Request.Form["order[0][column]"].FirstOrDefault();
                var sortColumnDir = Request.Form["order[0][dir]"].FirstOrDefault();

                int pageSize = length != null ? Convert.ToInt32(length) : 10;
                int skip = start != null ? Convert.ToInt32(start) : 0;
                int drawVal = 0;
                int.TryParse(draw, out drawVal);

                int companyId = User.GetCompanyId();
                string companyCode = User.GetCompanyCode();

                var query = _context.ChallanHead
                    .AsNoTracking()
                    .Where(x => !x.IsDeleted);

                if (companyId > 0)
                {
                    query = query.Where(x => x.CompanyId == companyId || (!string.IsNullOrEmpty(companyCode) && companyCode != "0" && x.CoCode == companyCode));
                }

                int totalRecords = query.Count();

                // Searching
                if (!string.IsNullOrWhiteSpace(searchValue))
                {
                    searchValue = searchValue.Trim().ToLower();
                    query = query.Where(x =>
                        (x.DocNo != null && x.DocNo.ToLower().Contains(searchValue)) ||
                        (x.ChalNo != null && x.ChalNo.ToString().Contains(searchValue)) ||
                        (x.VehicleNo != null && x.VehicleNo.ToLower().Contains(searchValue)) ||
                        (x.Station != null && x.Station.ToLower().Contains(searchValue)) ||
                        (x.Transporter != null && x.Transporter.ToLower().Contains(searchValue))
                    );
                }

                // Column-wise Searching
                var col0Search = Request.Form["columns[0][search][value]"].FirstOrDefault();
                var col1Search = Request.Form["columns[1][search][value]"].FirstOrDefault();
                var col2Search = Request.Form["columns[2][search][value]"].FirstOrDefault();
                var col3Search = Request.Form["columns[3][search][value]"].FirstOrDefault();
                var col4Search = Request.Form["columns[4][search][value]"].FirstOrDefault();
                var col5Search = Request.Form["columns[5][search][value]"].FirstOrDefault();

                if (!string.IsNullOrWhiteSpace(col0Search))
                {
                    var val0 = col0Search.Trim().ToLower();
                    query = query.Where(x => x.DocNo != null && x.DocNo.ToLower().Contains(val0));
                }

                if (!string.IsNullOrWhiteSpace(col1Search))
                {
                    var val1 = col1Search.Trim();
                    if (int.TryParse(val1, out var chalNum))
                    {
                        query = query.Where(x => x.ChalNo == chalNum);
                    }
                    else
                    {
                        query = query.Where(x => x.ChalNo != null && x.ChalNo.ToString() == val1);
                    }
                }

                if (!string.IsNullOrWhiteSpace(col2Search))
                {
                    var val2 = col2Search.Trim().ToLower();
                    query = query.Where(x => x.VehicleNo != null && x.VehicleNo.ToLower().Contains(val2));
                }

                if (!string.IsNullOrWhiteSpace(col3Search))
                {
                    var val3 = col3Search.Trim();
                    if (DateTime.TryParse(val3, out var parsedDate))
                    {
                        var targetDate = parsedDate.Date;
                        query = query.Where(x => x.DocDate.HasValue && x.DocDate.Value.Date == targetDate);
                    }
                    else
                    {
                        query = query.Where(x => x.DocDate.HasValue && x.DocDate.Value.ToString().Contains(val3));
                    }
                }

                if (!string.IsNullOrWhiteSpace(col4Search))
                {
                    var val4 = col4Search.Trim().ToLower();
                    query = query.Where(x => x.Station != null && x.Station.ToLower().Contains(val4));
                }

                if (!string.IsNullOrWhiteSpace(col5Search))
                {
                    var val5 = col5Search.Trim().ToLower();
                    query = query.Where(x => x.Transporter != null && x.Transporter.ToLower().Contains(val5));
                }

                int filterRecords = query.Count();

                // Sorting
                switch (sortColumnIndex)
                {
                    case "0":
                        query = sortColumnDir == "asc" ? query.OrderBy(x => x.DocNo) : query.OrderByDescending(x => x.DocNo);
                        break;
                    case "1":
                        query = sortColumnDir == "asc" ? query.OrderBy(x => x.ChalNo).ThenByDescending(x => x.DocDate).ThenBy(x => x.Id) : query.OrderByDescending(x => x.ChalNo).ThenByDescending(x => x.DocDate).ThenByDescending(x => x.Id);
                        break;
                    case "2":
                        query = sortColumnDir == "asc" ? query.OrderBy(x => x.VehicleNo) : query.OrderByDescending(x => x.VehicleNo);
                        break;
                    case "3":
                        query = sortColumnDir == "asc" ? query.OrderBy(x => x.DocDate).ThenBy(x => x.Id) : query.OrderByDescending(x => x.DocDate).ThenByDescending(x => x.Id);
                        break;
                    case "4":
                        query = sortColumnDir == "asc" ? query.OrderBy(x => x.Station) : query.OrderByDescending(x => x.Station);
                        break;
                    case "5":
                        query = sortColumnDir == "asc" ? query.OrderBy(x => x.Transporter) : query.OrderByDescending(x => x.Transporter);
                        break;
                    default:
                        query = query.OrderByDescending(x => x.DocDate).ThenByDescending(x => x.Id);
                        break;
                }

                var rawData = query.Skip(skip).Take(pageSize)
                    .Select(b => new
                    {
                        b.Id,
                        b.DocNo,
                        b.ChalNo,
                        b.VehicleNo,
                        b.DocDate,
                        b.Station,
                        b.StationId,
                        b.Transporter,
                        b.TransId
                    })
                    .ToList();

                var data = rawData.Select(b => new
                {
                    id = b.Id,
                    docNo = b.DocNo ?? "",
                    chalNo = b.ChalNo.HasValue ? b.ChalNo.Value.ToString() : "",
                    vehicleNo = b.VehicleNo ?? "",
                    docDate = b.DocDate.HasValue ? b.DocDate.Value.ToString("dd-MMM-yyyy") : "",
                    station = !string.IsNullOrWhiteSpace(b.Station) ? b.Station : (_context.GLChart3.Where(g => g.Id == b.StationId).Select(g => g.Name).FirstOrDefault() ?? ""),
                    transporter = !string.IsNullOrWhiteSpace(b.Transporter) ? b.Transporter : (_context.GLChart3.Where(g => g.Id == b.TransId).Select(g => g.Name).FirstOrDefault() ?? "")
                }).ToList();

                return Json(new
                {
                    draw = drawVal,
                    recordsTotal = totalRecords,
                    recordsFiltered = filterRecords,
                    data = data
                });
            }
            catch (Exception ex)
            {
                _audit.LogAsync("Error", "Challan", "0", ex.Message).Wait();
                int drawVal = 0;
                int.TryParse(Request.Form["draw"].FirstOrDefault(), out drawVal);
                return Json(new { draw = drawVal, recordsTotal = 0, recordsFiltered = 0, data = new List<object>() });
            }
        }

        public IActionResult Create()
        {
            int companyId = User.GetCompanyId();
            string companyCode = User.GetCompanyCode();

            LoadDropdowns(companyId > 0 ? companyId : 1006);

            var query = _context.ChallanHead.Where(x => !x.IsDeleted);
            if (companyId > 0)
            {
                query = query.Where(x => x.CompanyId == companyId || (!string.IsNullOrEmpty(companyCode) && companyCode != "0" && x.CoCode == companyCode));
            }

            var lastEntry = query.OrderByDescending(x => x.DocDate).ThenByDescending(x => x.Id).FirstOrDefault();
            if (lastEntry == null)
            {
                lastEntry = _context.ChallanHead.Where(x => !x.IsDeleted).OrderByDescending(x => x.DocDate).ThenByDescending(x => x.Id).FirstOrDefault();
            }

            if (lastEntry != null)
            {
                ViewBag.PrevId = lastEntry.Id;
                var stationsList = ViewBag.Stations as List<SelectListItem> ?? new List<SelectListItem>();
                if (lastEntry.StationId > 0 && !stationsList.Any(s => s.Value == lastEntry.StationId.ToString()))
                {
                    var directStation = _context.GLChart3.FirstOrDefault(g => g.Id == lastEntry.StationId);
                    if (directStation != null)
                    {
                        stationsList.Add(new SelectListItem
                        {
                            Value = directStation.Id.ToString(),
                            Text = directStation.Name + " (" + (directStation.AC1 + directStation.AC3) + ")"
                        });
                        ViewBag.Stations = stationsList.OrderBy(s => string.IsNullOrEmpty(s.Value) ? "" : s.Text).ToList();
                    }
                }

                var transList = ViewBag.Transporters as List<SelectListItem> ?? new List<SelectListItem>();
                if (lastEntry.TransId > 0 && !transList.Any(t => t.Value == lastEntry.TransId.ToString()))
                {
                    var directTrans = _context.GLChart3.FirstOrDefault(g => g.Id == lastEntry.TransId);
                    if (directTrans != null)
                    {
                        transList.Add(new SelectListItem
                        {
                            Value = directTrans.Id.ToString(),
                            Text = directTrans.Name + " (" + (directTrans.AC1 + directTrans.AC3) + ")"
                        });
                        ViewBag.Transporters = transList.OrderBy(t => string.IsNullOrEmpty(t.Value) ? "" : t.Text).ToList();
                    }
                }
            }

            return View(new ChallanViewModel
            {
                Head = new ChallanHead
                {
                    DocDate = lastEntry?.DocDate ?? DateTime.Today,
                    DocNo = GenerateDocNo(companyId > 0 ? companyId : 1006, lastEntry?.DocDate),
                    StationId = lastEntry?.StationId ?? 0,
                    Station = lastEntry?.Station,
                    StationCode = lastEntry?.StationCode,
                    TransId = lastEntry?.TransId ?? 0,
                    Transporter = lastEntry?.Transporter,
                    TransCode = lastEntry?.TransCode,
                    VehicleNo = lastEntry?.VehicleNo,
                    Driver = lastEntry?.Driver,
                    PartyStationCode = lastEntry?.PartyStationCode,
                    PExpCode = lastEntry?.PExpCode,
                    PExpCode2 = lastEntry?.PExpCode2,
                    PExpCode3 = lastEntry?.PExpCode3
                },
                Details = new List<ChallanDetailVM>()
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(ChallanViewModel model)
        {
            try
            {

                //foreach (var key in Request.Form.Keys)
                //{
                //    System.Diagnostics.Debug.WriteLine($"Form Key: {key} = {Request.Form[key]}");
                //}
                //System.Diagnostics.Debug.WriteLine($"Details Count: {model.Details?.Count ?? 0}");

                foreach (var d in model.Details ?? new List<ChallanDetailVM>())
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"BillTiNo={d.BillTiNo}, CusName={d.CusName}, Qty={d.Qty}");
                }
                // Initialize as the view-model type (fixed)
                model.Details ??= new List<ChallanDetailVM>();

                // Remove empty rows
                model.Details = model.Details
                    .Where(x =>
                        x.BillTiNo != null ||
                        !string.IsNullOrWhiteSpace(x.CusName) ||
                        !string.IsNullOrWhiteSpace(x.SendTo) ||
                        (x.Qty ?? 0) > 0 ||
                        (x.BillTiAmt ?? 0) > 0 ||
                        (x.PaidAmt ?? 0) > 0)
                    .ToList();

                // Allow saving even when there are no detail rows.
                // Remove any ModelState entries that belong to the Details collection so
                // validation for missing/malformed detail items does not block saving the head.
                var detailKeys = ModelState.Keys
                    .Where(k => !string.IsNullOrEmpty(k) && (k.StartsWith("Details") || k.Contains("Details[")))
                    .ToList();

                foreach (var key in detailKeys)
                {
                    ModelState.Remove(key);
                }

                if (!ModelState.IsValid)
                {
                    LoadDropdowns();
                    return View(model);
                }

                using var transaction = _context.Database.BeginTransaction();

                // =========================
                // FILL HEAD AUTO VALUES
                // =========================
                int currentCompanyId = User.GetCompanyId();
                if (currentCompanyId <= 0) currentCompanyId = 1006;
                model.Head.CompanyId = currentCompanyId;
                model.Head.FyId = User.GetFinancialYearId();
                model.Head.CoCode = User.GetCompanyCode();

                if (string.IsNullOrWhiteSpace(model.Head.DocNo) ||
                    _context.ChallanHead.Any(x => !x.IsDeleted && x.CompanyId == model.Head.CompanyId && x.DocNo == model.Head.DocNo))
                {
                    model.Head.DocNo = GenerateDocNo(model.Head.CompanyId, model.Head.DocDate);
                }

                model.Head.TotPaid = model.Details.Sum(x => x.PaidAmt ?? 0);

                model.Head.TotBillTi =
                     (model.Head.BillTiAmt ?? 0)
                     + model.Details.Sum(x => x.BillTiAmt ?? 0);

                model.Head.NetAmt =
                    (model.Head.TotToPaid ?? 0)
                    - (
                        (model.Head.PExpAmt ?? 0) +
                        (model.Head.PExpAmt2 ?? 0) +
                        (model.Head.PExpAmt3 ?? 0) +
                        (model.Head.LocalAmt ?? 0) +
                        (model.Head.TotOtherEx ?? 0) +
                        (model.Head.DeliveryAmt ?? 0) +
                        (model.Head.TotLifter2 ?? 0)
                      );

                // =========================
                // LOOKUP MASTER DATA
                // =========================
                var station = _context.GLChart3
                    .FirstOrDefault(x => x.Id == model.Head.StationId);

                var transporter = _context.GLChart3
                    .FirstOrDefault(x => x.Id == model.Head.TransId);

                model.Head.Station = station?.Name;
                model.Head.StationCode = station?.ACC;

                model.Head.Transporter = transporter?.Name;
                model.Head.TransCode = transporter?.ACC;
                model.Head.DescYn = "N";

                model.Head.PartyStationCode = ResolveAccCode(model.Head.PartyStationCode);
                model.Head.PExpCode = ResolveAccCode(model.Head.PExpCode);
                model.Head.PExpCode2 = ResolveAccCode(model.Head.PExpCode2);
                model.Head.PExpCode3 = ResolveAccCode(model.Head.PExpCode3);
                model.Head.CreatedOn = DateTime.Now;
                model.Head.CreatedBy = User.Identity?.Name ?? string.Empty;

                // =========================
                // SAVE HEAD
                // =========================
                _context.ChallanHead.Add(model.Head);
                _context.SaveChanges();

                // =========================
                // SAVE DETAILS
                // Map ViewModel -> Entity before adding to DbContext
                // =========================
                if (model.Details != null)
                {
                    // Filter out completely blank rows
                    model.Details = model.Details
                        .Where(d => !string.IsNullOrWhiteSpace(d.BillTiNo) || !string.IsNullOrWhiteSpace(d.CusName) || (d.Qty.HasValue && d.Qty > 0) || (d.BiltyId.HasValue && d.BiltyId > 0))
                        .ToList();

                    foreach (var item in model.Details)
                    {                   
                        // =========================
                        // FIND AND LINK ORIGINAL BILTY (IssHead)
                        // Mark as used (DescYN = "Y", ChallanId = model.Head.Id)
                        // =========================
                        IssHead? originalBilty = null;

                        // 1. Direct ID lookup (Primary Key - Most Reliable)
                        if (item.BiltyId.HasValue && item.BiltyId.Value > 0)
                        {
                            originalBilty = _context.IssHead.FirstOrDefault(b => b.Id == item.BiltyId.Value);
                        }

                        // 2. Lookup by DCNo (DocNo of IssHead) with Company and BiltyNo/CusName validation
                        if (originalBilty == null && !string.IsNullOrWhiteSpace(item.DCNo))
                        {
                            var dc = item.DCNo.Trim();
                            var candidates = _context.IssHead
                                .Where(b => !b.IsDeleted && (model.Head.CompanyId <= 0 || b.CompanyId == model.Head.CompanyId) && b.DocNo == dc)
                                .ToList();

                            if (candidates.Count == 1)
                            {
                                originalBilty = candidates[0];
                            }
                            else if (candidates.Count > 1)
                            {
                                decimal? targetBiltyNo = null;
                                if (!string.IsNullOrWhiteSpace(item.BillTiNo) && decimal.TryParse(item.BillTiNo.Trim(), out var pB))
                                    targetBiltyNo = pB;
                                else if (!string.IsNullOrWhiteSpace(item.BilNo) && decimal.TryParse(item.BilNo.Trim(), out var pBil))
                                    targetBiltyNo = pBil;

                                if (targetBiltyNo.HasValue)
                                {
                                    originalBilty = candidates.FirstOrDefault(b => b.BillTiNo == targetBiltyNo.Value || b.BilNo == targetBiltyNo.Value);
                                }

                                if (originalBilty == null && !string.IsNullOrWhiteSpace(item.CusName))
                                {
                                    originalBilty = candidates.FirstOrDefault(b => string.Equals(b.CusName?.Trim(), item.CusName.Trim(), StringComparison.OrdinalIgnoreCase));
                                }

                                if (originalBilty == null)
                                {
                                    originalBilty = candidates.FirstOrDefault(b => b.ChallanId == null || b.DescYN != "Y") ?? candidates.Last();
                                }
                            }
                        }

                        // 3. Fallback: Lookup by BillTiNo (numeric match)
                        if (originalBilty == null && !string.IsNullOrWhiteSpace(item.BillTiNo))
                        {
                            if (decimal.TryParse(item.BillTiNo.Trim(), out var bVal))
                            {
                                originalBilty = _context.IssHead.FirstOrDefault(b => !b.IsDeleted 
                                    && (model.Head.CompanyId <= 0 || b.CompanyId == model.Head.CompanyId)
                                    && (b.BillTiNo == bVal || b.BilNo == bVal)
                                    && (b.ChallanId == null || b.DescYN != "Y"));
                            }
                        }

                        // 4. Fallback: Lookup by BilNo (numeric match)
                        if (originalBilty == null && !string.IsNullOrWhiteSpace(item.BilNo))
                        {
                            if (decimal.TryParse(item.BilNo.Trim(), out var bilVal))
                            {
                                originalBilty = _context.IssHead.FirstOrDefault(b => !b.IsDeleted 
                                    && (model.Head.CompanyId <= 0 || b.CompanyId == model.Head.CompanyId)
                                    && (b.BilNo == bilVal || b.BillTiNo == bilVal)
                                    && (b.ChallanId == null || b.DescYN != "Y"));
                            }
                        }

                        // If found, populate missing DCNo/BilNo from the original bilty record
                        var resolvedDcNo = !string.IsNullOrWhiteSpace(item.DCNo) ? item.DCNo.Trim() : originalBilty?.DocNo;
                        var resolvedBilNo = !string.IsNullOrWhiteSpace(item.BilNo) ? item.BilNo.Trim() : (originalBilty?.BilNo.HasValue == true ? originalBilty.BilNo.Value.ToString() : null);

                        var det = new ChallanDet
                        {
                            ChallanHeadId = model.Head.Id,
                            DocNo = model.Head.DocNo,
                            DocDate = model.Head.DocDate,
                            CompanyId = model.Head.CompanyId,
                            FyId = model.Head.FyId,
                            CoCode = model.Head.CoCode,

                            Transporter = model.Head.TransCode,
                            VehicleNo = model.Head.VehicleNo,
                            TrName = model.Head.Transporter,

                            // Map fields from the view-model
                            CusName = item.CusName,
                            SendTo = item.SendTo,
                            BillTiNo = item.BillTiNo,
                            BillTiAmt = item.BillTiAmt,
                            PaidAmt = item.PaidAmt,
                            // Qty in entity is int? while VM uses decimal? - convert safely
                            Qty = item.Qty.HasValue ? (int?)Convert.ToInt32(item.Qty.Value) : null,
                            DCNo = resolvedDcNo,
                            BilNo = resolvedBilNo,
                            BiltyId = (item.BiltyId.HasValue && item.BiltyId.Value > 0) ? item.BiltyId.Value : originalBilty?.Id
                        };

                        _context.ChallanDet.Add(det);

                        if (originalBilty != null)
                        {
                            originalBilty.DescYN = "Y";  // Mark as used
                            originalBilty.ChallanId = model.Head.Id;
                            originalBilty.VehicleNo = model.Head.VehicleNo;
                            _context.Entry(originalBilty).State = EntityState.Modified;
                        }
                    }
                }

                _context.SaveChanges();

                var challanDetails = _context.ChallanDet.Where(x => x.ChallanHeadId == model.Head.Id).ToList();
                _service.PostChallan(model.Head, challanDetails);

                transaction.Commit();

                _audit.LogAsync(
                    "Create",
                    "Challan",
                    model.Head.Id.ToString(),
                    $"Challan Created: {model.Head.DocNo}"
                ).Wait();

                TempData["SuccessMessage"] = "✅ Challan Update successfully.";

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _audit.LogAsync(
                    "Error",
                    "Challan Create",
                    "0",
                    ex.ToString()
                ).Wait();

                TempData["ErrorMessage"] = "❌ Failed to save challan.";

                LoadDropdowns();
                return View(model);
            }
        }

        [HttpGet]
        public IActionResult GetChallanId(
            string? docNo,
            string? chalNo,
            string? station,
            string? stationCode,
            string? transporter,
            string? driver,
            decimal? netAmt,
            decimal? billTiAmt,
            decimal? paidAmt,
            decimal? toPaidAmt,
            decimal? deliveryAmt,
            decimal? localAmt,
            long? commBookId)
        {
            try
            {
                // Priority 1: Match by exact DocNo
                if (!string.IsNullOrWhiteSpace(docNo))
                {
                    var c = _context.ChallanHead.AsNoTracking().FirstOrDefault(x => x.DocNo == docNo.Trim());
                    if (c != null) return Json(new { success = true, id = c.Id });
                }

                int? chalNoInt = null;
                if (!string.IsNullOrWhiteSpace(chalNo) && int.TryParse(chalNo.Trim(), out var parsedInt))
                {
                    chalNoInt = parsedInt;
                }

                if (chalNoInt.HasValue)
                {
                    // Candidate challans by ChalNo
                    var query = _context.ChallanHead.AsNoTracking().Where(x => x.ChalNo == chalNoInt.Value);

                    // If commBookId provided, check if any matched this commBook
                    if (commBookId.HasValue && commBookId.Value > 0)
                    {
                        var commChallanIds = _context.CommDetail.AsNoTracking()
                            .Where(cd => cd.CommHeadId == commBookId.Value && cd.ChallanId.HasValue)
                            .Select(cd => cd.ChallanId!.Value)
                            .ToList();
                        var commMatch = query.FirstOrDefault(x => commChallanIds.Contains(x.Id));
                        if (commMatch != null) return Json(new { success = true, id = commMatch.Id });
                    }

                    var candidates = query.ToList();

                    if (candidates.Count == 1)
                    {
                        return Json(new { success = true, id = candidates[0].Id });
                    }

                    if (candidates.Count > 1)
                    {
                        // Match with all attributes: Station, Transporter, and Amounts
                        var bestMatch = candidates.FirstOrDefault(c =>
                            (string.IsNullOrWhiteSpace(station) || string.Equals(c.Station?.Trim(), station.Trim(), StringComparison.OrdinalIgnoreCase) || string.Equals(c.StationCode?.Trim(), stationCode?.Trim(), StringComparison.OrdinalIgnoreCase)) &&
                            (string.IsNullOrWhiteSpace(transporter) || string.Equals(c.Transporter?.Trim(), transporter.Trim(), StringComparison.OrdinalIgnoreCase)) &&
                            (!netAmt.HasValue || c.NetAmt == netAmt) &&
                            (!billTiAmt.HasValue || c.TotBillTi == billTiAmt)
                        );

                        if (bestMatch != null) return Json(new { success = true, id = bestMatch.Id });

                        // Match by Station and Transporter
                        bestMatch = candidates.FirstOrDefault(c =>
                            (string.IsNullOrWhiteSpace(station) || string.Equals(c.Station?.Trim(), station.Trim(), StringComparison.OrdinalIgnoreCase) || string.Equals(c.StationCode?.Trim(), stationCode?.Trim(), StringComparison.OrdinalIgnoreCase)) &&
                            (string.IsNullOrWhiteSpace(transporter) || string.Equals(c.Transporter?.Trim(), transporter.Trim(), StringComparison.OrdinalIgnoreCase))
                        );

                        if (bestMatch != null) return Json(new { success = true, id = bestMatch.Id });

                        // Match by Station or Transporter and NetAmt
                        bestMatch = candidates.FirstOrDefault(c =>
                            (string.IsNullOrWhiteSpace(station) || string.Equals(c.Station?.Trim(), station.Trim(), StringComparison.OrdinalIgnoreCase)) ||
                            (string.IsNullOrWhiteSpace(transporter) || string.Equals(c.Transporter?.Trim(), transporter.Trim(), StringComparison.OrdinalIgnoreCase)) ||
                            (netAmt.HasValue && c.NetAmt == netAmt)
                        );

                        if (bestMatch != null) return Json(new { success = true, id = bestMatch.Id });

                        return Json(new { success = true, id = candidates[0].Id });
                    }
                }

                return Json(new { success = false, message = "Challan not found" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        public IActionResult Edit(int id)
        {
            var head = _context.ChallanHead
                .FirstOrDefault(x => x.Id == id);

            if (head == null)
                return NotFound();

            int compId = head.CompanyId > 0 ? head.CompanyId : User.GetCompanyId();
            if (compId <= 0) compId = 1006;
            LoadDropdowns(compId, id);

            // FIX: Ensure Station is properly matched and selected in dropdown
            var stationsList = ViewBag.Stations as List<SelectListItem> ?? new List<SelectListItem>();
            bool stationFound = head.StationId > 0 && stationsList.Any(s => s.Value == head.StationId.ToString() && !string.IsNullOrEmpty(s.Value));

            if (!stationFound)
            {
                GLChart3? matched = null;
                if (head.StationId > 0)
                {
                    matched = _context.GLChart3.FirstOrDefault(g => g.Id == head.StationId);
                }

                if (matched == null)
                {
                    matched = _context.GLChart3
                        .Where(g => g.AcType != "S" && (
                            (!string.IsNullOrEmpty(head.Station) && g.Name == head.Station) ||
                            (!string.IsNullOrEmpty(head.StationCode) && (g.AC1 + g.AC3) == head.StationCode) ||
                            (!string.IsNullOrEmpty(head.Station) && (g.Name.Contains(head.Station) || head.Station.Contains(g.Name)))
                        ))
                        .OrderBy(g => g.CompanyId == compId ? 0 : 1)
                        .FirstOrDefault();
                }

                if (matched != null)
                {
                    head.StationId = matched.Id;
                    head.Station = matched.Name;
                    head.StationCode = matched.AC1 + matched.AC3;

                    if (!stationsList.Any(s => s.Value == matched.Id.ToString()))
                    {
                        stationsList.Add(new SelectListItem
                        {
                            Value = matched.Id.ToString(),
                            Text = matched.Name + " (" + (matched.AC1 + matched.AC3) + ")"
                        });
                    }
                }
                ViewBag.Stations = stationsList.OrderBy(s => string.IsNullOrEmpty(s.Value) ? "" : s.Text).ToList();
            }

            // FIX: Ensure Transporter is properly matched and selected in dropdown
            var transList = ViewBag.Transporters as List<SelectListItem> ?? new List<SelectListItem>();
            bool transFound = head.TransId > 0 && transList.Any(t => t.Value == head.TransId.ToString() && !string.IsNullOrEmpty(t.Value));

            if (!transFound)
            {
                GLChart3? matchedTrans = null;
                if (head.TransId > 0)
                {
                    matchedTrans = _context.GLChart3.FirstOrDefault(g => g.Id == head.TransId);
                }

                if (matchedTrans == null)
                {
                    matchedTrans = _context.GLChart3
                        .Where(g => g.AcType != "S" && (
                            (!string.IsNullOrEmpty(head.Transporter) && g.Name == head.Transporter) ||
                            (!string.IsNullOrEmpty(head.TransCode) && (g.AC1 + g.AC3) == head.TransCode) ||
                            (!string.IsNullOrEmpty(head.Transporter) && (g.Name.Contains(head.Transporter) || head.Transporter.Contains(g.Name)))
                        ))
                        .OrderBy(g => g.CompanyId == compId ? 0 : 1)
                        .FirstOrDefault();
                }

                if (matchedTrans != null)
                {
                    head.TransId = matchedTrans.Id;
                    head.Transporter = matchedTrans.Name;
                    head.TransCode = matchedTrans.AC1 + matchedTrans.AC3;

                    if (!transList.Any(t => t.Value == matchedTrans.Id.ToString()))
                    {
                        transList.Add(new SelectListItem
                        {
                            Value = matchedTrans.Id.ToString(),
                            Text = matchedTrans.Name + " (" + (matchedTrans.AC1 + matchedTrans.AC3) + ")"
                        });
                    }
                }
                ViewBag.Transporters = transList.OrderBy(t => string.IsNullOrEmpty(t.Value) ? "" : t.Text).ToList();
            }

            // FIX: Ensure PartyExp accounts and PartyStation account are properly matched and in dropdowns
            var partyExpsList = ViewBag.PartyExps as List<SelectListItem> ?? new List<SelectListItem>();

            string? EnsurePartyExp(string? rawCode)
            {
                if (string.IsNullOrWhiteSpace(rawCode)) return null;
                var trimmed = rawCode.Trim();

                // If stored as GLChart3 Id (numeric and matches Id)
                if (int.TryParse(trimmed, out var idVal) && idVal > 999)
                {
                    var gl = _context.GLChart3.FirstOrDefault(g => g.Id == idVal);
                    if (gl != null)
                    {
                        trimmed = !string.IsNullOrEmpty(gl.ACC) ? gl.ACC.Trim() : (gl.AC1.Trim() + gl.AC3.Trim());
                    }
                }

                if (!partyExpsList.Any(p => p.Value == trimmed))
                {
                    var gl = _context.GLChart3.FirstOrDefault(g => (g.AC1 + g.AC3) == trimmed || g.ACC == trimmed);
                    if (gl != null)
                    {
                        var codeVal = !string.IsNullOrEmpty(gl.ACC) ? gl.ACC.Trim() : (gl.AC1.Trim() + gl.AC3.Trim());
                        partyExpsList.Add(new SelectListItem
                        {
                            Value = codeVal,
                            Text = gl.Name + " (" + (gl.AC1 + gl.AC3) + ")"
                        });
                    }
                }
                return trimmed;
            }

            head.PExpCode = EnsurePartyExp(head.PExpCode);
            head.PExpCode2 = EnsurePartyExp(head.PExpCode2);
            head.PExpCode3 = EnsurePartyExp(head.PExpCode3);
            ViewBag.PartyExps = partyExpsList.OrderBy(s => string.IsNullOrEmpty(s.Value) ? "" : s.Text).ToList();

            var partyStationList = ViewBag.PartyStations as List<SelectListItem> ?? new List<SelectListItem>();
            if (!string.IsNullOrWhiteSpace(head.PartyStationCode))
            {
                var trimmedSt = head.PartyStationCode.Trim();
                if (int.TryParse(trimmedSt, out var stIdVal) && stIdVal > 999)
                {
                    var gl = _context.GLChart3.FirstOrDefault(g => g.Id == stIdVal);
                    if (gl != null)
                    {
                        trimmedSt = !string.IsNullOrEmpty(gl.ACC) ? gl.ACC.Trim() : (gl.AC1.Trim() + gl.AC3.Trim());
                        head.PartyStationCode = trimmedSt;
                    }
                }

                if (!partyStationList.Any(p => p.Value == trimmedSt))
                {
                    var gl = _context.GLChart3.FirstOrDefault(g => (g.AC1 + g.AC3) == trimmedSt || g.ACC == trimmedSt);
                    if (gl != null)
                    {
                        var codeVal = !string.IsNullOrEmpty(gl.ACC) ? gl.ACC.Trim() : (gl.AC1.Trim() + gl.AC3.Trim());
                        partyStationList.Add(new SelectListItem
                        {
                            Value = codeVal,
                            Text = gl.Name + " (" + (gl.AC1 + gl.AC3) + ")"
                        });
                    }
                }
                ViewBag.PartyStations = partyStationList.OrderBy(s => string.IsNullOrEmpty(s.Value) ? "" : s.Text).ToList();
            }

            var details = _context.ChallanDet
                 .Where(x => x.ChallanHeadId == id)
                 .Select(x => new ChallanDetailVM
                 {
                     CusName = x.CusName,
                     SendTo = x.SendTo,
                     DCNo = x.DCNo,
                     BilNo = x.BilNo,
                     BillTiNo = x.BillTiNo,
                     BillTiAmt = x.BillTiAmt,
                     PaidAmt = x.PaidAmt,
                     Qty = x.Qty,
                     BiltyId = x.BiltyId
                 })
                 .ToList();

            var dcNos = details.Where(d => !string.IsNullOrEmpty(d.DCNo)).Select(d => d.DCNo).Distinct().ToList();
            var biltyNumbers = details.Where(d => !string.IsNullOrEmpty(d.BillTiNo) && decimal.TryParse(d.BillTiNo, out _))
                .Select(d => decimal.Parse(d.BillTiNo))
                .Distinct()
                .ToList();

            var biltyMap = _context.IssHead
                .Where(b => !b.IsDeleted && (b.ChallanId == id || (b.DocNo != null && dcNos.Contains(b.DocNo)) || (b.BillTiNo.HasValue && biltyNumbers.Contains(b.BillTiNo.Value)) || (b.BilNo.HasValue && biltyNumbers.Contains(b.BilNo.Value))))
                .Select(b => new { b.Id, b.DocNo, b.BillTiNo, b.BilNo })
                .ToList();

            foreach (var det in details)
            {
                if (det.BiltyId.HasValue && det.BiltyId.Value > 0)
                {
                    if (string.IsNullOrEmpty(det.DCNo))
                    {
                        var match = biltyMap.FirstOrDefault(b => b.Id == det.BiltyId.Value);
                        if (match != null && !string.IsNullOrEmpty(match.DocNo)) det.DCNo = match.DocNo;
                    }
                    continue;
                }

                decimal.TryParse(det.BillTiNo, out var parsedBiltyNo);
                decimal.TryParse(det.BilNo, out var parsedBilNo);

                var matchFallback = biltyMap.FirstOrDefault(b => 
                    (!string.IsNullOrEmpty(det.DCNo) && b.DocNo == det.DCNo)
                    || (parsedBiltyNo > 0 && b.BillTiNo.HasValue && b.BillTiNo.Value == parsedBiltyNo)
                    || (parsedBiltyNo > 0 && b.BilNo.HasValue && b.BilNo.Value == parsedBiltyNo)
                    || (parsedBilNo > 0 && b.BilNo.HasValue && b.BilNo.Value == parsedBilNo)
                    || (det.BillTiNo != null && b.BillTiNo.HasValue && b.BillTiNo.Value.ToString() == det.BillTiNo));

                if (matchFallback != null)
                {
                    det.BiltyId = matchFallback.Id;
                    if (string.IsNullOrEmpty(det.DCNo)) det.DCNo = matchFallback.DocNo;
                    if (string.IsNullOrEmpty(det.BilNo) && matchFallback.BilNo.HasValue) det.BilNo = matchFallback.BilNo.Value.ToString();
                }
            }

            // Prev entry (previous record with lower Id)
            var prevId = _context.ChallanHead
                .Where(x => !x.IsDeleted && (compId <= 0 || x.CompanyId == compId || (head.CoCode != null && x.CoCode == head.CoCode)) &&
                    x.Id < id)
                .OrderByDescending(x => x.Id)
                .Select(x => x.Id)
                .FirstOrDefault();

            // Next entry (next record with higher Id)
            var nextId = _context.ChallanHead
                .Where(x => !x.IsDeleted && (compId <= 0 || x.CompanyId == compId || (head.CoCode != null && x.CoCode == head.CoCode)) &&
                    x.Id > id)
                .OrderBy(x => x.Id)
                .Select(x => x.Id)
                .FirstOrDefault();

            if (prevId == 0 && compId > 0)
            {
                prevId = _context.ChallanHead
                    .Where(x => !x.IsDeleted && x.Id < id)
                    .OrderByDescending(x => x.Id)
                    .Select(x => x.Id)
                    .FirstOrDefault();
            }

            if (nextId == 0 && compId > 0)
            {
                nextId = _context.ChallanHead
                    .Where(x => !x.IsDeleted && x.Id > id)
                    .OrderBy(x => x.Id)
                    .Select(x => x.Id)
                    .FirstOrDefault();
            }

            ViewBag.PrevId = prevId > 0 ? prevId : (int?)null;
            ViewBag.NextId = nextId > 0 ? nextId : (int?)null;

            var model = new ChallanViewModel
            {
                Head = head,
                Details = details ?? new List<ChallanDetailVM>()
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(ChallanViewModel model)
        {
            try
            {
                model.Details ??= new List<ChallanDetailVM>();

                // Remove empty rows
                model.Details = model.Details
                    .Where(x => !string.IsNullOrWhiteSpace(x.BillTiNo) ||
                               !string.IsNullOrWhiteSpace(x.CusName) ||
                               (x.Qty ?? 0) > 0 ||
                               (x.BillTiAmt ?? 0) > 0)
                    .ToList();

                if (!ModelState.IsValid)
                {
                    LoadDropdowns(model?.Head?.CompanyId > 0 ? model.Head.CompanyId : null, model?.Head?.Id);
                    return View(model);
                }

                using var transaction = _context.Database.BeginTransaction();

                var head = _context.ChallanHead
                    .Include(x => x.Details)
                    .FirstOrDefault(x => x.Id == model.Head.Id);

                if (head == null)
                    return NotFound();

                // =========================
                // UPDATE HEAD
                // =========================
                head.ChalNo = model.Head.ChalNo;
                head.DocDate = model.Head.DocDate;
                head.StationId = model.Head.StationId;
                if (head.StationId > 0)
                {
                    var st = _context.GLChart3.FirstOrDefault(g => g.Id == head.StationId);
                    if (st != null)
                    {
                        head.Station = st.Name;
                        head.StationCode = st.AC1 + st.AC3;
                    }
                }

                head.TransId = model.Head.TransId;
                if (head.TransId > 0)
                {
                    var tr = _context.GLChart3.FirstOrDefault(g => g.Id == head.TransId);
                    if (tr != null)
                    {
                        head.Transporter = tr.Name;
                        head.TransCode = tr.AC1 + tr.AC3;
                    }
                }
                head.VehicleNo = model.Head.VehicleNo;
                head.Driver = model.Head.Driver;
                head.Narration = model.Head.Narration;
                head.PartyStationCode = ResolveAccCode(model.Head.PartyStationCode);
                head.PExpCode = ResolveAccCode(model.Head.PExpCode);
                head.PExpCode2 = ResolveAccCode(model.Head.PExpCode2);
                head.PExpCode3 = ResolveAccCode(model.Head.PExpCode3);
                head.PExpAmt = model.Head.PExpAmt;
                head.PExpAmt2 = model.Head.PExpAmt2;
                head.PExpAmt3 = model.Head.PExpAmt3;
                head.PExpBilti = model.Head.PExpBilti;
                head.PExpBilti2 = model.Head.PExpBilti2;
                head.PExpBilti3 = model.Head.PExpBilti3;
                head.PartyEx2 = model.Head.PartyEx2;
                head.LocalAmt2 = model.Head.LocalAmt2;
                head.OtherEx2 = model.Head.OtherEx2;
                head.LocalAmt = model.Head.LocalAmt;
                head.TotOtherEx = model.Head.TotOtherEx;
                head.TotToPaid = model.Head.TotToPaid;
                head.DeliveryAmt = model.Head.DeliveryAmt;
                head.BillTiAmt = model.Head.BillTiAmt;
                head.TotLifter2 = model.Head.TotLifter2;
                head.TotPaid = model.Details.Sum(x => x.PaidAmt ?? 0);

                // =========================
                // RECALCULATE TOTALS
                // =========================
                head.TotBillTi = (head.BillTiAmt ?? 0) + model.Details.Sum(x => x.BillTiAmt ?? 0);

                head.NetAmt = (head.TotToPaid ?? 0) - (
                    (head.PExpAmt ?? 0) +
                    (head.PExpAmt2 ?? 0) +
                    (head.PExpAmt3 ?? 0) +
                    (head.LocalAmt ?? 0) +
                    (head.TotOtherEx ?? 0) +
                    (head.DeliveryAmt ?? 0) +
                    (head.TotLifter2 ?? 0)
                );

                // =========================
                // FILTER DETAILS & IDENTIFIERS
                // =========================
                if (model.Details != null)
                {
                    model.Details = model.Details
                        .Where(d => !string.IsNullOrWhiteSpace(d.BillTiNo) || !string.IsNullOrWhiteSpace(d.CusName) || (d.Qty.HasValue && d.Qty > 0) || (d.BiltyId.HasValue && d.BiltyId > 0))
                        .ToList();
                }
                else
                {
                    model.Details = new List<ChallanDetailVM>();
                }

                var currentDcNos = model.Details
                    .Where(x => !string.IsNullOrWhiteSpace(x.DCNo))
                    .Select(x => x.DCNo.Trim().ToLower())
                    .ToList();

                var currentBiltyIds = model.Details
                    .Where(x => x.BiltyId.HasValue && x.BiltyId.Value > 0)
                    .Select(x => x.BiltyId.Value)
                    .ToList();

                var currentBiltyNumbers = model.Details
                    .Where(x => !string.IsNullOrWhiteSpace(x.BillTiNo) && decimal.TryParse(x.BillTiNo.Trim(), out _))
                    .Select(x => decimal.Parse(x.BillTiNo.Trim()))
                    .ToList();

                // =========================
                // UNLINK REMOVED BILTIES
                // =========================
                var prevDetailBiltyIds = head.Details
                    .Where(d => d.BiltyId.HasValue && d.BiltyId.Value > 0)
                    .Select(d => d.BiltyId!.Value)
                    .ToList();

                var linkedBilties = _context.IssHead
                    .Where(i => i.ChallanId == head.Id || prevDetailBiltyIds.Contains(i.Id))
                    .ToList();

                foreach (var bilty in linkedBilties)
                {
                    bool isStillPresent = currentBiltyIds.Contains(bilty.Id)
                        || (!string.IsNullOrEmpty(bilty.DocNo) && currentDcNos.Contains(bilty.DocNo.ToLower()))
                        || (bilty.BillTiNo.HasValue && currentBiltyNumbers.Contains(bilty.BillTiNo.Value))
                        || (bilty.BilNo.HasValue && currentBiltyNumbers.Contains(bilty.BilNo.Value));

                    if (!isStillPresent)
                    {
                        bilty.DescYN = "N";
                        bilty.VehicleNo = null;
                        bilty.ChallanId = null;
                        _context.Entry(bilty).State = EntityState.Modified;
                    }
                }

                // =========================
                // REMOVE OLD DETAILS
                // =========================
                _context.ChallanDet.RemoveRange(head.Details);
                _context.SaveChanges();

                // =========================
                // ADD NEW DETAILS & LINK
                // =========================
                foreach (var detail in model.Details)
                {
                    // Find original bilty to link
                    IssHead? bilty = null;

                    if (detail.BiltyId.HasValue && detail.BiltyId.Value > 0)
                    {
                        bilty = _context.IssHead.FirstOrDefault(b => b.Id == detail.BiltyId.Value);
                    }

                    if (bilty == null && !string.IsNullOrWhiteSpace(detail.DCNo))
                    {
                        var dc = detail.DCNo.Trim();
                        var candidates = _context.IssHead
                            .Where(b => !b.IsDeleted && (head.CompanyId <= 0 || b.CompanyId == head.CompanyId) && b.DocNo == dc)
                            .ToList();

                        if (candidates.Count == 1)
                        {
                            bilty = candidates[0];
                        }
                        else if (candidates.Count > 1)
                        {
                            decimal? targetBiltyNo = null;
                            if (!string.IsNullOrWhiteSpace(detail.BillTiNo) && decimal.TryParse(detail.BillTiNo.Trim(), out var pB))
                                targetBiltyNo = pB;
                            else if (!string.IsNullOrWhiteSpace(detail.BilNo) && decimal.TryParse(detail.BilNo.Trim(), out var pBil))
                                targetBiltyNo = pBil;

                            if (targetBiltyNo.HasValue)
                            {
                                bilty = candidates.FirstOrDefault(b => b.BillTiNo == targetBiltyNo.Value || b.BilNo == targetBiltyNo.Value);
                            }

                            if (bilty == null && !string.IsNullOrWhiteSpace(detail.CusName))
                            {
                                bilty = candidates.FirstOrDefault(b => string.Equals(b.CusName?.Trim(), detail.CusName.Trim(), StringComparison.OrdinalIgnoreCase));
                            }

                            if (bilty == null)
                            {
                                bilty = candidates.FirstOrDefault(b => b.ChallanId == null || b.DescYN != "Y") ?? candidates.Last();
                            }
                        }
                    }

                    if (bilty == null && !string.IsNullOrWhiteSpace(detail.BillTiNo))
                    {
                        if (decimal.TryParse(detail.BillTiNo.Trim(), out var bVal))
                        {
                            bilty = _context.IssHead.FirstOrDefault(b => !b.IsDeleted 
                                && (head.CompanyId <= 0 || b.CompanyId == head.CompanyId)
                                && (b.BillTiNo == bVal || b.BilNo == bVal)
                                && (b.ChallanId == null || b.DescYN != "Y"));
                        }
                    }

                    if (bilty == null && !string.IsNullOrWhiteSpace(detail.BilNo))
                    {
                        if (decimal.TryParse(detail.BilNo.Trim(), out var bilVal))
                        {
                            bilty = _context.IssHead.FirstOrDefault(b => !b.IsDeleted 
                                && (head.CompanyId <= 0 || b.CompanyId == head.CompanyId)
                                && (b.BilNo == bilVal || b.BillTiNo == bilVal)
                                && (b.ChallanId == null || b.DescYN != "Y"));
                        }
                    }

                    var resolvedDcNo = !string.IsNullOrWhiteSpace(detail.DCNo) ? detail.DCNo.Trim() : bilty?.DocNo;
                    var resolvedBilNo = !string.IsNullOrWhiteSpace(detail.BilNo) ? detail.BilNo.Trim() : (bilty?.BilNo.HasValue == true ? bilty.BilNo.Value.ToString() : null);

                    var challanDet = new ChallanDet
                    {
                        ChallanHeadId = head.Id,
                        FyId = head.FyId,
                        CompanyId = head.CompanyId,
                        DocNo = head.DocNo,
                        DocDate = head.DocDate,
                        CoCode = head.CoCode,
                        BillTiNo = detail.BillTiNo,
                        CusName = detail.CusName,
                        SendTo = detail.SendTo,
                        Qty = detail.Qty.HasValue ? Convert.ToInt32(detail.Qty.Value) : (int?)null,
                        BillTiAmt = detail.BillTiAmt,
                        PaidAmt = detail.PaidAmt,
                        VehicleNo = head.VehicleNo,
                        Transporter = head.Transporter,
                        TrName = head.Driver,
                        DCNo = resolvedDcNo,
                        BilNo = resolvedBilNo,
                        BiltyId = (detail.BiltyId.HasValue && detail.BiltyId.Value > 0) ? detail.BiltyId.Value : bilty?.Id
                    };

                    _context.ChallanDet.Add(challanDet);

                    if (bilty != null)
                    {
                        bilty.DescYN = "Y";
                        bilty.ChallanId = head.Id;
                        bilty.VehicleNo = head.VehicleNo;
                        _context.Entry(bilty).State = EntityState.Modified;
                    }
                }

                _context.SaveChanges();

                var updatedDetails = _context.ChallanDet.Where(x => x.ChallanHeadId == head.Id).ToList();
                _service.PostChallan(head, updatedDetails);

                transaction.Commit();

                _audit.LogAsync("Edit", "Challan", head.Id.ToString(),
                    $"Challan Updated: {head.DocNo}").Wait();

                TempData["SuccessMessage"] = "✅ Challan updated successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _audit.LogAsync("Error", "Challan Edit", model.Head.Id.ToString(), ex.Message).Wait();
                TempData["ErrorMessage"] = $"❌ Error: {ex.Message}";
                LoadDropdowns();
                return View(model);
            }
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id)
        {
            try
            {
                var v = _context.ChallanHead
                    .Include(x => x.Details)
                    .FirstOrDefault(x => x.Id == id);

                if (v == null)
                {
                    return Json(new { success = false, message = "Challan not found!" });
                }

                // Remove related GL transactions
                var gl = _context.GLTrans
                    .Where(x => x.RefId == v.Id && x.RefType == "CL");

                _context.GLTrans.RemoveRange(gl);

                // Soft-delete: mark head.IsDeleted and mark each detail DescYn = "Y"
                v.IsDeleted = true;
                v.ModifiedOn = DateTime.Now;
                v.ModifiedBy = User?.Identity?.Name;

                //foreach (var det in v.Details)
                //{
                //    det.DescYn = "Y"; // mark detail as deleted
                //}

                // Also, for any IssHead rows that were linked, clear ChallanId and reset DescYN = "N"
                var detBiltyIds = v.Details.Where(d => d.BiltyId.HasValue && d.BiltyId.Value > 0).Select(d => d.BiltyId!.Value).ToList();
                var iss = _context.IssHead.Where(i => i.ChallanId == v.Id || detBiltyIds.Contains(i.Id)).ToList();
                foreach (var item in iss)
                {
                    // When challan deleted unmark original bilty as unused
                    item.DescYN = "N";
                    item.ChallanId = null;
                    item.VehicleNo = null;
                    _context.Entry(item).State = EntityState.Modified;
                }

                _context.Entry(v).State = EntityState.Modified;
                _context.SaveChanges();

                _audit.LogAsync("Delete", "challan", id.ToString(),
                    $"Deleted: {v.DocNo}").Wait();

                return Json(new { success = true, message = "Challan deleted successfully!" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        private void LoadDropdowns(int? companyId = null, int? currentChallanId = null)
        {
            try
            {
                int compId = companyId ?? User.GetCompanyId();
                if (compId <= 0) compId = 1006;

                var transporterlist = _context.AcPara
                    .Where(a => AccountCategories.Transporter.Contains(a.ActypeCode)
                                && (a.CompanyId == compId || a.CompanyId == 0)
                                && a.Parent == "P")
                    .Select(a => a.Accode)
                    .Distinct();

                var transporterAccounts = _context.GLChart3
                    .Where(g =>
                        (g.CompanyId == compId || g.CompanyId == 0) &&
                        g.AcType != "S" &&
                        (transporterlist.Contains(g.AC1) || g.AC1 == "052")
                    )
                    .Select(g => new SelectListItem
                    {
                        Value = g.Id.ToString(),
                        Text = g.Name + " (" + (g.AC1 + g.AC3) + ")"
                    })
                    .OrderBy(x => x.Text)
                    .ToList();

                // ✅ Add default item at index 0
                transporterAccounts.Insert(0, new SelectListItem
                {
                    Value = "",
                    Text = "-- Select Transporter Account --"
                });

                ViewBag.Transporters = transporterAccounts;

                var stationList = _context.AcPara
                    .Where(a => AccountCategories.Station.Contains(a.ActypeCode)
                                && (a.CompanyId == compId || a.CompanyId == 0)
                                && a.Parent == "P")
                    .Select(a => a.Accode)
                    .Distinct();

                var stationAccounts = _context.GLChart3
                    .Where(g =>
                        (g.CompanyId == compId || g.CompanyId == 0) &&
                        g.AcType != "S" &&
                        (stationList.Contains(g.AC1) || g.AC1 == "067" || g.AC1 == "068")
                    )
                    .Select(g => new SelectListItem
                    {
                        Value = g.Id.ToString(),
                        Text = g.Name + " (" + (g.AC1 + g.AC3) + ")"
                    })
                    .OrderBy(x => x.Text)
                    .ToList();

                stationAccounts.Insert(0, new SelectListItem
                {
                    Value = "",
                    Text = "-- Select Station Account --"
                });

                ViewBag.Stations = stationAccounts;

                //party station 
                var PartyStationList = _context.AcPara
                    .Where(a => AccountCategories.Party_Station.Contains(a.ActypeCode)
                                && (a.CompanyId == compId || a.CompanyId == 0)
                                && a.Parent == "P")
                    .Select(a => a.Accode)
                    .Distinct();

                var PartyStationAccounts = _context.GLChart3
                    .Where(g =>
                        (g.CompanyId == compId || g.CompanyId == 0) &&
                        g.AcType != "S" &&
                        (PartyStationList.Contains(g.AC1) || g.AC1 == "067" || g.AC1 == "068")
                    )
                    .Select(g => new SelectListItem
                    {
                        Value = !string.IsNullOrEmpty(g.ACC) ? g.ACC.Trim() : (g.AC1.Trim() + g.AC3.Trim()),
                        Text = g.Name + " (" + (g.AC1 + g.AC3) + ")"
                    })
                    .OrderBy(x => x.Text)
                    .ToList();

                PartyStationAccounts.Insert(0, new SelectListItem
                {
                    Value = "",
                    Text = "-- Select Party Station Account --"
                });

                ViewBag.PartyStations = PartyStationAccounts;

                //party Exp
                var PartyExpList = _context.AcPara
                    .Where(a => AccountCategories.Too_PayParty.Contains(a.ActypeCode)
                                && (a.CompanyId == compId || a.CompanyId == 0)
                                && a.Parent == "P")
                    .Select(a => a.Accode)
                    .Distinct();

                var PartyExpAccounts = _context.GLChart3
                    .Where(g =>
                        (g.CompanyId == compId || g.CompanyId == 0) &&
                        g.AcType != "S" &&
                        PartyExpList.Contains(g.AC1)
                    )
                    .Select(g => new SelectListItem
                    {
                        Value = !string.IsNullOrEmpty(g.ACC) ? g.ACC.Trim() : (g.AC1.Trim() + g.AC3.Trim()),
                        Text = g.Name + " (" + (g.AC1 + g.AC3) + ")"
                    })
                    .OrderBy(x => x.Text)
                    .ToList();

                PartyExpAccounts.Insert(0, new SelectListItem
                {
                    Value = "",
                    Text = "-- Select Party Exp Account --"
                });

                ViewBag.PartyExps = PartyExpAccounts;


                // Load bilty - filter by user CompanyId, 3+ days old bilties first at top, then order by DocDate descending
                var userCompanyId = compId;
                var threeDaysAgo = DateTime.Today.AddDays(-3);

                var curBiltyIds = new List<int>();
                if (currentChallanId.HasValue && currentChallanId.Value > 0)
                {
                    curBiltyIds = _context.ChallanDet
                        .Where(cd => cd.ChallanHeadId == currentChallanId.Value && cd.BiltyId.HasValue)
                        .Select(cd => cd.BiltyId!.Value)
                        .ToList();
                }

                ViewBag.BiltyList = _context.IssHead
                    .Where(x => !x.IsDeleted && (userCompanyId == 0 || x.CompanyId == userCompanyId || x.CompanyId == 0)
                                && (
                                    (x.DescYN == "N" || string.IsNullOrEmpty(x.DescYN)) && (x.ChallanId == null || x.ChallanId == 0)
                                    || (currentChallanId != null && (x.ChallanId == currentChallanId || curBiltyIds.Contains(x.Id)))
                                ))
                    .Select(x => new
                    {
                        x.Id,
                        x.CompanyId,
                        x.StationId,
                        x.SCode,
                        x.Fooder,
                        x.DocNo,
                        x.DocDate,
                        x.BillTiNo,
                        x.BilNo,
                        x.CusName,
                        x.SendTo,
                        x.Qty,
                        x.PType,
                        x.NetAmt,
                        x.Labour,
                        x.Cartage2,
                        x.Cartage3,
                        x.PartyEx,
                        x.Lifter2,
                        x.OtherEx,
                        x.DescYN,
                        x.ChallanId,
                        ChallanDocNo = x.Challan != null ? x.Challan.DocNo : null
                    })
                    .AsEnumerable()
                    .OrderBy(x => {
                        bool isSelected = (x.ChallanId != null && x.ChallanId > 0) || x.DescYN == "Y";
                        bool is3Plus = !isSelected && x.DocDate.HasValue && x.DocDate.Value.Date <= threeDaysAgo;
                        return is3Plus ? 0 : (isSelected ? 2 : 1);
                    })
                    .ThenBy(x => {
                        bool isSelected = (x.ChallanId != null && x.ChallanId > 0) || x.DescYN == "Y";
                        bool is3Plus = !isSelected && x.DocDate.HasValue && x.DocDate.Value.Date <= threeDaysAgo;
                        return is3Plus && x.DocDate.HasValue ? x.DocDate.Value : DateTime.MaxValue;
                    })
                    .ThenByDescending(x => x.DocDate)
                    .ToList();
            }
            catch (Exception ex)
            {
                _audit.LogAsync("Error", "LoadDropdowns", "0", ex.Message).Wait();
                throw;
            }
        }

        [HttpGet]
        public IActionResult SearchBilties(
            string? docNo,
            string? docDate,
            string? biltyNo,
            string? party,
            string? sendTo,
            string? qty,
            string? netAmt,
            string? biltyType,
            int? currentChallanId)
        {
            try
            {
                int userCompanyId = User.GetCompanyId();
                if (userCompanyId <= 0) userCompanyId = 1006;

                var query = _context.IssHead.AsNoTracking()
                    .Where(x => !x.IsDeleted && (userCompanyId == 0 || x.CompanyId == userCompanyId || x.CompanyId == 0));

                bool hasFilter = false;

                if (!string.IsNullOrWhiteSpace(docNo))
                {
                    var val = docNo.Trim().ToLower();
                    query = query.Where(x => x.DocNo != null && (x.DocNo.ToLower() == val || x.DocNo.ToLower().StartsWith(val)));
                    hasFilter = true;
                }

                if (!string.IsNullOrWhiteSpace(biltyNo))
                {
                    var val = biltyNo.Trim();
                    if (decimal.TryParse(val, out var bVal))
                    {
                        query = query.Where(x => x.BillTiNo == bVal);
                    }
                    else
                    {
                        query = query.Where(x => x.BillTiNo != null && x.BillTiNo.ToString() == val);
                    }
                    hasFilter = true;
                }

                if (!string.IsNullOrWhiteSpace(party))
                {
                    var val = party.Trim().ToLower();
                    query = query.Where(x => x.CusName != null && (x.CusName.ToLower() == val || x.CusName.ToLower().StartsWith(val)));
                    hasFilter = true;
                }

                if (!string.IsNullOrWhiteSpace(sendTo))
                {
                    var val = sendTo.Trim().ToLower();
                    query = query.Where(x => x.SendTo != null && (x.SendTo.ToLower() == val || x.SendTo.ToLower().StartsWith(val)));
                    hasFilter = true;
                }

                if (!string.IsNullOrWhiteSpace(qty) && decimal.TryParse(qty, out var qVal))
                {
                    query = query.Where(x => x.Qty == qVal);
                    hasFilter = true;
                }

                if (!string.IsNullOrWhiteSpace(netAmt) && decimal.TryParse(netAmt, out var nVal))
                {
                    query = query.Where(x => x.NetAmt == nVal);
                    hasFilter = true;
                }

                if (!string.IsNullOrWhiteSpace(docDate))
                {
                    var val = docDate.Trim();
                    if (DateTime.TryParse(val, out var dVal))
                    {
                        var dt = dVal.Date;
                        query = query.Where(x => x.DocDate.HasValue && x.DocDate.Value.Date == dt);
                        hasFilter = true;
                    }
                }

                // If no specific column search is entered, only return active/pending unassigned bilties (DescYN != 'Y' and ChallanId is null)
                if (!hasFilter)
                {
                    query = query.Where(x => (x.DescYN == "N" || string.IsNullOrEmpty(x.DescYN)) && (x.ChallanId == null || x.ChallanId == 0));
                    if (!string.IsNullOrEmpty(biltyType) && biltyType != "All")
                    {
                        if (biltyType == "ToPay") query = query.Where(x => x.PType == "ToPay");
                        else if (biltyType == "Paid") query = query.Where(x => x.PType == "Paid" || string.IsNullOrEmpty(x.PType));
                    }
                }
                // When hasFilter == true, user is actively searching: return all matching bilties (including already-selected ones)

                var threeDaysAgo = DateTime.Today.AddDays(-3);
                var rawResults = query
                    .Take(200)
                    .Select(x => new
                    {
                        x.Id,
                        x.StationId,
                        x.Fooder,
                        x.DocNo,
                        x.DocDate,
                        docDate = x.DocDate.HasValue ? x.DocDate.Value.ToString("dd/MM/yyyy") : "",
                        docDateRaw = x.DocDate.HasValue ? x.DocDate.Value.ToString("yyyy-MM-dd") : "",
                        billTiNo = x.BillTiNo.HasValue ? x.BillTiNo.Value.ToString() : "",
                        bilNo = x.BilNo.HasValue ? x.BilNo.Value.ToString() : "",
                        cusName = x.CusName ?? "",
                        sendTo = x.SendTo ?? "",
                        qty = x.Qty ?? 0,
                        pType = x.PType ?? "",
                        netAmt = x.NetAmt ?? 0,
                        labour = x.Labour ?? 0,
                        cartage2 = x.Cartage2 ?? 0,
                        cartage3 = x.Cartage3 ?? 0,
                        partyEx = x.PartyEx ?? 0,
                        lifter2 = x.Lifter2 ?? 0,
                        otherEx = x.OtherEx ?? 0,
                        descYN = x.DescYN ?? "",
                        x.ChallanId,
                        challanDocNo = x.Challan != null ? x.Challan.DocNo : "",
                        isInChallan = (x.ChallanId != null && x.ChallanId > 0) || x.DescYN == "Y"
                    })
                    .AsEnumerable()
                    .OrderBy(x => {
                        bool isSelected = x.isInChallan;
                        bool is3Plus = !isSelected && x.DocDate.HasValue && x.DocDate.Value.Date <= threeDaysAgo;
                        return is3Plus ? 0 : (isSelected ? 2 : 1);
                    })
                    .ThenBy(x => {
                        bool isSelected = x.isInChallan;
                        bool is3Plus = !isSelected && x.DocDate.HasValue && x.DocDate.Value.Date <= threeDaysAgo;
                        return is3Plus && x.DocDate.HasValue ? x.DocDate.Value : DateTime.MaxValue;
                    })
                    .ThenByDescending(x => x.DocDate)
                    .Take(100)
                    .Select(x => new
                    {
                        x.Id,
                        x.StationId,
                        x.Fooder,
                        x.DocNo,
                        x.docDate,
                        x.docDateRaw,
                        daysOld = x.DocDate.HasValue ? (int)(DateTime.Today - x.DocDate.Value.Date).TotalDays : 0,
                        x.billTiNo,
                        x.bilNo,
                        x.cusName,
                        x.sendTo,
                        x.qty,
                        x.pType,
                        x.netAmt,
                        x.labour,
                        x.cartage2,
                        x.cartage3,
                        x.partyEx,
                        x.lifter2,
                        x.otherEx,
                        x.descYN,
                        x.ChallanId,
                        x.challanDocNo,
                        x.isInChallan,
                        isOld = !x.isInChallan && x.DocDate.HasValue && x.DocDate.Value.Date <= threeDaysAgo
                    })
                    .ToList();

                return Json(new { success = true, data = rawResults });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }
        [HttpPost]
        public IActionResult UpdateBiltyDescYn(int biltyId, string descYn, string? vehicleNo = null, int? challanId = null)
        {
            try
            {
                if (biltyId <= 0)
                {
                    return Json(new { success = false, message = "Invalid BiltyId" });
                }

                // Strictly update via BiltyId
                var bilty = _context.IssHead.FirstOrDefault(x => x.Id == biltyId);
                if (bilty != null)
                {
                    var isY = descYn?.Trim().ToUpper() == "Y";
                    bilty.DescYN = isY ? "Y" : "N";
                    if (isY)
                    {
                        if (!string.IsNullOrWhiteSpace(vehicleNo))
                        {
                            bilty.VehicleNo = vehicleNo.Trim();
                        }
                        if (challanId.HasValue && challanId.Value > 0)
                        {
                            bilty.ChallanId = challanId.Value;
                        }
                    }
                    else
                    {
                        bilty.ChallanId = null;
                        bilty.VehicleNo = null;
                    }

                    bilty.ModifiedOn = DateTime.Now;
                    bilty.ModifiedBy = User?.Identity?.Name;
                    _context.SaveChanges();
                    return Json(new { success = true, biltyId = bilty.Id, descYn = bilty.DescYN, vehicleNo = bilty.VehicleNo, challanId = bilty.ChallanId });
                }
                return Json(new { success = false, message = "Bilty not found" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        private string? ResolveAccCode(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            var trimmed = input.Trim();
            if (int.TryParse(trimmed, out var idVal) && idVal > 999)
            {
                var gl = _context.GLChart3.FirstOrDefault(g => g.Id == idVal);
                if (gl != null) return !string.IsNullOrEmpty(gl.ACC) ? gl.ACC.Trim() : (gl.AC1.Trim() + gl.AC3.Trim());
            }
            return trimmed;
        }

        private string GenerateDocNo(int companyId = 0, DateTime? referenceDate = null)
        {
            if (companyId <= 0) companyId = User.GetCompanyId();
            if (companyId <= 0) companyId = 1006;

            var fy = _context.FinancialYears
                .FirstOrDefault(x =>
                    x.Id == User.GetFinancialYearId());

            if (fy == null)
            {
                fy = _context.FinancialYears.FirstOrDefault(x => !x.IsClosed && !x.IsDeleted)
                     ?? _context.FinancialYears.FirstOrDefault(x => !x.IsDeleted)
                     ?? _context.FinancialYears.FirstOrDefault();
            }

            DateTime refDate = referenceDate ?? DateTime.Today;
            string monthPart = refDate.ToString("MM");
            string yearPart = refDate.ToString("yy");

            string code = monthPart + yearPart;   // e.g. 1026

            var query = _context.ChallanHead
                .Where(x => !x.IsDeleted && x.DocNo != null && x.DocNo.EndsWith("/" + code));

            if (companyId > 0)
            {
                query = query.Where(x => x.CompanyId == companyId);
            }

            var docList = query.Select(x => x.DocNo).ToList();

            int maxNumber = 0;
            foreach (var doc in docList)
            {
                if (string.IsNullOrWhiteSpace(doc)) continue;
                var parts = doc.Split('/');
                if (parts.Length > 0 && int.TryParse(parts[0].Trim(), out int num))
                {
                    if (num > maxNumber) maxNumber = num;
                }
            }

            int nextNumber = maxNumber + 1;
            return $"{nextNumber:D4}/{code}";
        }
    }
}