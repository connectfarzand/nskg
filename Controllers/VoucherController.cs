using Humanizer;
using Microsoft.AspNetCore.Authorization;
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
using System.ComponentModel.Design;

namespace Nskg.Controllers
{
    [Authorize] // Add authorization if needed
    [RequestFormLimits(ValueCountLimit = 10000)]
    public class VoucherController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly AccountingService _service;
        private readonly IAuditService _audit; // ✅ ADD AUDIT SERVICE

        public VoucherController(ApplicationDbContext context, AccountingService service, IAuditService audit)
        {
            _context = context;
            _service = service;
            _audit = audit; // ✅ ADD
        }
        private string GetUser()
        {
            return User?.Identity?.Name ?? "System";
        }

        // LIST
        public IActionResult Index(string type)
        {
            ViewBag.Type = type;
            ViewBag.PageTitle = GetVoucherTitle(type) + " List";
            return View();
        }

        [HttpPost]
        public IActionResult GetVoucherList(string type)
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

                int companyId = User.GetCompanyId();
                string companyCode = User.GetCompanyCode();

                var query = _context.VoHead
                    .AsNoTracking()
                    .Where(x => !x.IsDeleted);

                if (companyId > 0)
                {
                    query = query.Where(x => x.CompanyId == companyId || (!string.IsNullOrEmpty(companyCode) && companyCode != "0" && x.Cocode == companyCode));
                }

                if (!string.IsNullOrWhiteSpace(type))
                {
                    query = query.Where(x => x.Votype == type);
                }

                int totalRecords = query.Count();

                // Searching
                if (!string.IsNullOrWhiteSpace(searchValue))
                {
                    searchValue = searchValue.Trim().ToLower();
                    query = query.Where(x =>
                        (x.Vono != null && x.Vono.ToLower().Contains(searchValue)) ||
                        (x.Votype != null && x.Votype.ToLower().Contains(searchValue)) ||
                        (x.Totdramt != null && x.Totdramt.ToString().Contains(searchValue)) ||
                        (x.Totcramt != null && x.Totcramt.ToString().Contains(searchValue))
                    );
                }

                // Column-wise Searching
                var col0Search = Request.Form["columns[0][search][value]"].FirstOrDefault();
                var col1Search = Request.Form["columns[1][search][value]"].FirstOrDefault();
                var col2Search = Request.Form["columns[2][search][value]"].FirstOrDefault();
                var col3Search = Request.Form["columns[3][search][value]"].FirstOrDefault();

                if (!string.IsNullOrWhiteSpace(col0Search))
                {
                    var val0 = col0Search.Trim().ToLower();
                    query = query.Where(x => x.Vono != null && x.Vono.ToLower().Contains(val0));
                }

                if (!string.IsNullOrWhiteSpace(col1Search))
                {
                    var val1 = col1Search.Trim();
                    if (DateTime.TryParse(val1, out var parsedDate))
                    {
                        var targetDate = parsedDate.Date;
                        query = query.Where(x => x.Vodate.HasValue && x.Vodate.Value.Date == targetDate);
                    }
                    else
                    {
                        query = query.Where(x => x.Vodate.HasValue && x.Vodate.Value.ToString().Contains(val1));
                    }
                }

                if (!string.IsNullOrWhiteSpace(col2Search))
                {
                    var val2 = col2Search.Trim().ToLower();
                    query = query.Where(x => x.Votype != null && x.Votype.ToLower().Contains(val2));
                }

                if (!string.IsNullOrWhiteSpace(col3Search))
                {
                    var val3 = col3Search.Trim();
                    query = query.Where(x =>
                        (x.Totdramt != null && x.Totdramt.ToString().Contains(val3)) ||
                        (x.Totcramt != null && x.Totcramt.ToString().Contains(val3))
                    );
                }

                int filterRecords = query.Count();

                // Sorting
                switch (sortColumnIndex)
                {
                    case "0":
                        query = sortColumnDir == "asc" ? query.OrderBy(x => x.Vono).ThenByDescending(x => x.Vodate).ThenBy(x => x.Id) : query.OrderByDescending(x => x.Vono).ThenByDescending(x => x.Vodate).ThenByDescending(x => x.Id);
                        break;
                    case "1":
                        query = sortColumnDir == "asc" ? query.OrderBy(x => x.Vodate).ThenBy(x => x.Vono).ThenBy(x => x.Id) : query.OrderByDescending(x => x.Vodate).ThenByDescending(x => x.Vono).ThenByDescending(x => x.Id);
                        break;
                    case "2":
                        query = sortColumnDir == "asc" ? query.OrderBy(x => x.Votype).ThenByDescending(x => x.Vodate).ThenByDescending(x => x.Vono) : query.OrderByDescending(x => x.Votype).ThenByDescending(x => x.Vodate).ThenByDescending(x => x.Vono);
                        break;
                    case "3":
                        query = sortColumnDir == "asc" ? query.OrderBy(x => (x.Totdramt ?? x.Totcramt ?? 0)).ThenByDescending(x => x.Vodate).ThenByDescending(x => x.Vono) : query.OrderByDescending(x => (x.Totdramt ?? x.Totcramt ?? 0)).ThenByDescending(x => x.Vodate).ThenByDescending(x => x.Vono);
                        break;
                    default:
                        query = query.OrderByDescending(x => x.Vodate).ThenByDescending(x => x.Vono).ThenByDescending(x => x.Id);
                        break;
                }

                var rawData = query.Skip(skip).Take(pageSize)
                    .Select(v => new
                    {
                        v.Id,
                        v.Vono,
                        v.Vodate,
                        v.Votype,
                        v.Totdramt,
                        v.Totcramt
                    })
                    .ToList();

                var data = rawData.Select(v => new
                {
                    id = v.Id,
                    vono = v.Vono ?? "",
                    vodate = v.Vodate.HasValue ? v.Vodate.Value.ToString("dd-MMM-yyyy") : "",
                    votype = v.Votype ?? "",
                    amount = ((v.Totdramt.HasValue && v.Totdramt.Value > 0 ? v.Totdramt.Value : (v.Totcramt ?? 0))).ToString("N2")
                }).ToList();

                return Json(new
                {
                    draw = draw,
                    recordsTotal = totalRecords,
                    recordsFiltered = filterRecords,
                    data = data
                });
            }
            catch (Exception ex)
            {
                _audit.LogAsync("Error", "Voucher", "0", ex.Message).Wait();
                return Json(new { draw = 0, recordsTotal = 0, recordsFiltered = 0, data = new List<object>() });
            }
        }

        // CREATE GET
        public IActionResult Create(string type)
        {
            try
            {
                type = type?.ToUpper() ?? "JV";
                LoadDropdowns(type);

                var Vono = GenerateVoucherNo(type);

                ViewBag.VoucherType = type;

                // Receipt types (CR, BR)
                ViewBag.IsReceipt = type == "CR" || type == "BR";

                // Full columns for JV, CP, BP (show everything)
                ViewBag.IsFull = type == "JV" || type == "CP" || type == "BP";

                // specific flags
                ViewBag.IsCashReceipt = type == "CR";
                ViewBag.IsBankReceipt = type == "BR";
                ViewBag.IsCashPayment = type == "CP";
                ViewBag.IsBankPayment = type == "BP";

                ViewBag.Votype = GetVoucherTitle(type);

                // Fetch previous record for this voucher type to pre-fill default values
                int currentCompId = User.GetCompanyId();
                string currentCoCode = User.GetCompanyCode();

                var prevQuery = _context.VoHead
                    .AsNoTracking()
                    .Where(x => !x.IsDeleted && x.Votype == type);

                if (currentCompId > 0)
                {
                    prevQuery = prevQuery.Where(x => x.CompanyId == currentCompId || (!string.IsNullOrEmpty(currentCoCode) && currentCoCode != "0" && x.Cocode == currentCoCode));
                }

                var prevVoucher = prevQuery.OrderByDescending(x => x.Id).FirstOrDefault();
                if (prevVoucher == null)
                {
                    prevVoucher = _context.VoHead.AsNoTracking()
                        .Where(x => !x.IsDeleted && x.Votype == type)
                        .OrderByDescending(x => x.Id)
                        .FirstOrDefault();
                }

                ViewBag.PrevId = prevVoucher != null ? prevVoucher.Id : (int?)null;
                ViewBag.NextId = null;

                return View(new VoucherVM
                {
                    Head = new VoHead
                    {
                        Vodate = prevVoucher?.Vodate ?? DateTime.Now,
                        EntryDate = DateTime.Now,
                        Vono = Vono,
                        Votype = type,
                        gl3Id = prevVoucher?.gl3Id,
                        Partycode = prevVoucher?.Partycode,
                        PersonName = prevVoucher?.PersonName,
                        Narration = prevVoucher?.Narration
                    },
                    Details = new List<VoDet>()
                });
            }
            catch (Exception ex)
            {
                _audit.LogAsync("Error", "Voucher", "0", ex.Message).Wait();
                TempData["ErrorMessage"] = "❌ Failed to load create form!";
                return RedirectToAction("Index", new { type = type });
            }
        }

        // CREATE POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(VoucherVM vm)
        {
            var type = vm.Head.Votype;
            try
            {          

                var setting = _context.VoucherTypeSettings
                    .FirstOrDefault(x => x.Code == type);

                if (setting != null && setting.AutoBalance)
                {
                    var dr = vm.Details.Sum(x => x.Dramt ?? 0);
                    var cr = vm.Details.Sum(x => x.Cramt ?? 0);

                    if (dr != cr && type == "JV")
                    {
                        TempData["ErrorMessage"] = "❌ Debit and Credit amounts must be equal!";
                        LoadDropdowns(type);
                        return View(vm);
                    }
                }

                var account = _context.GLChart3.FirstOrDefault(x => x.Id == vm.Head.gl3Id);
                if (account == null && type != "JV")
                {
                    TempData["ErrorMessage"] = "❌ Invalid account selected!";
                    LoadDropdowns(type);
                    return View(vm);
                }

                int companyId = User.GetCompanyId();
                string companyCode = User.GetCompanyCode();
                string currentUser = GetUser();

                string submittedVono = vm.Head.Vono?.Trim();
                var existingVo = !string.IsNullOrWhiteSpace(submittedVono) ? _context.VoHead.FirstOrDefault(x => !x.IsDeleted
                    && x.Votype != null && x.Votype.Trim() == type.Trim()
                    && x.Vono != null && x.Vono.Trim() == submittedVono
                    && (companyId == 0 || x.CompanyId == companyId || (!string.IsNullOrEmpty(companyCode) && companyCode != "0" && x.Cocode == companyCode))) : null;

                if (existingVo != null)
                {
                    // Double submission check: if created within the last 120 seconds by this user, it's a double-click
                    if ((existingVo.CreatedBy == currentUser || existingVo.CreatedBy == User.Identity?.Name)
                        && existingVo.CreatedOn >= DateTime.Now.AddSeconds(-120))
                    {
                        TempData["SuccessMessage"] = $"✅ Voucher {existingVo.Vono} was already saved.";
                        return RedirectToAction(nameof(Index), new { type });
                    }

                    vm.Head.Vono = GenerateVoucherNo(type);
                }
                else if (!string.IsNullOrWhiteSpace(submittedVono))
                {
                    vm.Head.Vono = submittedVono;
                }
                else
                {
                    vm.Head.Vono = GenerateVoucherNo(type);
                }
                vm.Head.Totdramt = vm.Details.Sum(x => x.Dramt ?? 0);
                vm.Head.Totcramt = vm.Details.Sum(x => x.Cramt ?? 0);
                vm.Head.Diff = vm.Head.Totdramt - vm.Head.Totcramt;

                vm.Head.Hdramt = vm.Head.Diff < 0 ? vm.Head.Diff : 0;
                vm.Head.Hcramt = vm.Head.Diff > 0 ? -vm.Head.Diff : 0;
                vm.Head.Entries = vm.Details.Count;
                vm.Head.CompanyId = companyId;
                vm.Head.FinancialYearId = User.GetFinancialYearId();
                vm.Head.Cocode = companyCode;
                vm.Head.Userid = User.GetUserId();
                vm.Head.Ac1 = account?.AC1;
                vm.Head.Ac3 = account?.AC3;
                vm.Head.Haccode = account?.ACC;
                // 🔥 SET AUDIT FIELDS
                vm.Head.CreatedOn = DateTime.Now;
                vm.Head.CreatedBy = GetUser();
                vm.Head.IsDeleted = false;
                _context.VoHead.Add(vm.Head);
                _context.SaveChanges();

                vm.Details = vm.Details
                    .Where(x => (x.Dramt ?? 0) != 0 || (x.Cramt ?? 0) != 0 || (x.Ptax ?? 0) != 0)
                    .ToList();

                foreach (var d in vm.Details)
                {
                    var DetailAccount = _context.GLChart3.FirstOrDefault(x => x.Id == d.gl3Id);
                    if (DetailAccount != null)
                    {
                        d.VoHeadId = vm.Head.Id;
                        d.Vono = vm.Head.Vono;
                        d.Votype = vm.Head.Votype;
                        d.Vodate = vm.Head.Vodate;
                        d.Ac1 = DetailAccount.AC1;
                        d.Ac3 = DetailAccount.AC3;
                        d.Hacc = account?.ACC;
                        d.Acc = DetailAccount.ACC;
                        d.Actype = DetailAccount.AcType;
                        d.Cocode = User.GetCompanyCode();
                        d.Name = DetailAccount.Name;
                        d.Ctype = DetailAccount.CType;
                        d.EntryDate = vm.Head.EntryDate;
                        d.Userid = User.GetUserId();
                        d.CreatedOn = DateTime.Now;
                        d.CreatedBy = GetUser();
                        d.IsDeleted = false;

                        // Auto-resolve BiltyId if not explicitly bound
                        if ((d.BiltyId == null || d.BiltyId == 0) && d.Billtino.HasValue && d.Billtino.Value > 0)
                        {
                            var matchBilty = _context.IssHead.FirstOrDefault(b => !b.IsDeleted && b.BillTiNo == d.Billtino.Value && (d.gl3Id == null || b.CustomerId == d.gl3Id));
                            if (matchBilty != null) d.BiltyId = matchBilty.Id;
                        }

                        _context.VoDet.Add(d);
                    }
                }
               
                _context.SaveChanges();
                _service.PostVoucher(vm.Head, vm.Details);

                // 🔥 MARK SELECTED BILTIES AS USED (DescYN1 = 'Y' and VoucherId)
                MarkBiltisAsUsed(vm.SelectedBiltyIds, vm.Details, vm.Head.CompanyId, vm.Head.Cocode, vm.Head.Id);

                // 🔥 AUDIT LOG
                _audit.LogAsync(
                    "Create",
                    "Voucher",
                    vm.Head.Id.ToString(),
                    $"Created {GetVoucherTitle(type)}: {vm.Head.Vono} | Amount: {vm.Head.Totdramt}"
                ).Wait();

                TempData["SuccessMessage"] = $"✨ {GetVoucherTitle(type)} created successfully!";
                return RedirectToAction("Index", new { type = type });
            }
            catch (Exception ex)
            {
                // 🔥 ERROR LOG
                _audit.LogAsync(
                    "Error",
                    "Voucher",
                    "0",
                    ex.Message
                ).Wait();

                TempData["ErrorMessage"] = "❌ Failed to create voucher!";
                LoadDropdowns(type);
                return View(vm);
            }
        }

        // EDIT GET
        //public IActionResult Edit(int id)
        //{
        //    try
        //    {
        //        var data = _context.VoHead
        //            .Include(x => x.Details)
        //            .FirstOrDefault(x => x.Id == id);

        //        if (data == null)
        //        {
        //            TempData["ErrorMessage"] = "❌ Voucher not found!";
        //            return RedirectToAction("Index", new { type = "" });
        //        }



        //        var type = data.Votype?.ToUpper();

        //        ViewBag.VoucherType = type;
        //        ViewBag.Type = type;

        //        // Load all dropdowns same as Create
        //        LoadDropdowns(type);


        //        // Receipt types (CR, BR)
        //        ViewBag.IsReceipt = type == "CR" || type == "BR";

        //        // Full columns for JV, CP, BP (show everything)
        //        ViewBag.IsFull = type == "JV" || type == "CP" || type == "BP";

        //        // specific flags
        //        ViewBag.IsCashReceipt = type == "CR";
        //        ViewBag.IsBankReceipt = type == "BR";
        //        ViewBag.IsCashPayment = type == "CP";
        //        ViewBag.IsBankPayment = type == "BP";

        //        ViewBag.Votype = GetVoucherTitle(type);

        //        return View(new VoucherVM
        //        {
        //            Head = data,
        //            Details = data.Details.ToList()
        //        });
        //    }
        //    catch (Exception ex)
        //    {
        //        _audit.LogAsync("Error", "Voucher", id.ToString(), ex.Message).Wait();
        //        TempData["ErrorMessage"] = "❌ Failed to load voucher for editing!";
        //        return RedirectToAction("Index", new { type = "" });
        //    }
        //}
        // EDIT GET
        public IActionResult Edit(int id)
        {
            try
            {
                var data = _context.VoHead
                    .Include(x => x.Details)
                    .FirstOrDefault(x => x.Id == id);

                if (data == null)
                {
                    TempData["ErrorMessage"] = "❌ Voucher not found!";
                    return RedirectToAction("Index", new { type = "" });
                }

                if (data.Details != null)
                {
                    data.Details = data.Details.Where(x => !x.IsDeleted).ToList();
                }

                // Resolve Head.gl3Id if missing from Haccode or Ac1+Ac3
                if (data.gl3Id == null || data.gl3Id == 0)
                {
                    string hcode = !string.IsNullOrWhiteSpace(data.Haccode) ? data.Haccode.Trim() : ((data.Ac1 ?? "") + (data.Ac3 ?? "")).Trim();
                    if (!string.IsNullOrEmpty(hcode))
                    {
                        var g3 = _context.GLChart3.FirstOrDefault(g =>
                            (g.CompanyId == data.CompanyId || g.CoCode == data.Cocode || g.CompanyId == 0 || g.CompanyId == null) &&
                            ((g.AC1 + g.AC3) == hcode || g.ACC == hcode))
                            ?? _context.GLChart3.FirstOrDefault(g => ((g.AC1 + g.AC3) == hcode || g.ACC == hcode));
                        if (g3 != null)
                        {
                            data.gl3Id = g3.Id;
                        }
                    }
                }

                // Resolve Partycode if code instead of Id
                if (!string.IsNullOrWhiteSpace(data.Partycode) && !int.TryParse(data.Partycode, out _))
                {
                    var partyG3 = _context.GLChart3.FirstOrDefault(g =>
                        (g.CompanyId == data.CompanyId || g.CoCode == data.Cocode || g.CompanyId == 0 || g.CompanyId == null) &&
                        ((g.AC1 + g.AC3) == data.Partycode || g.ACC == data.Partycode))
                        ?? _context.GLChart3.FirstOrDefault(g => ((g.AC1 + g.AC3) == data.Partycode || g.ACC == data.Partycode));
                    if (partyG3 != null)
                    {
                        data.Partycode = partyG3.Id.ToString();
                    }
                }

                // Resolve Details.gl3Id and Transcode if missing/code
                if (data.Details != null)
                {
                    foreach (var d in data.Details)
                    {
                        if (d.gl3Id == null || d.gl3Id == 0)
                        {
                            string dcode = !string.IsNullOrWhiteSpace(d.Acc) ? d.Acc.Trim() : ((d.Ac1 ?? "") + (d.Ac3 ?? "")).Trim();
                            if (!string.IsNullOrEmpty(dcode))
                            {
                                var g3 = _context.GLChart3.FirstOrDefault(g =>
                                    (g.CompanyId == data.CompanyId || g.CoCode == data.Cocode || g.CompanyId == 0 || g.CompanyId == null) &&
                                    ((g.AC1 + g.AC3) == dcode || g.ACC == dcode))
                                    ?? _context.GLChart3.FirstOrDefault(g => ((g.AC1 + g.AC3) == dcode || g.ACC == dcode));
                                if (g3 != null)
                                {
                                    d.gl3Id = g3.Id;
                                }
                            }
                        }

                        if (!string.IsNullOrWhiteSpace(d.Transcode) && !int.TryParse(d.Transcode, out _))
                        {
                            var transG3 = _context.GLChart3.FirstOrDefault(g =>
                                (g.CompanyId == data.CompanyId || g.CoCode == data.Cocode || g.CompanyId == 0 || g.CompanyId == null) &&
                                ((g.AC1 + g.AC3) == d.Transcode || g.ACC == d.Transcode))
                                ?? _context.GLChart3.FirstOrDefault(g => ((g.AC1 + g.AC3) == d.Transcode || g.ACC == d.Transcode));
                            if (transG3 != null)
                            {
                                d.Transcode = transG3.Id.ToString();
                            }
                        }
                    }
                }

                var usedAccountIds = new HashSet<int>();
                if (data.gl3Id.HasValue && data.gl3Id > 0) usedAccountIds.Add(data.gl3Id.Value);
                if (int.TryParse(data.Partycode, out int pid) && pid > 0) usedAccountIds.Add(pid);
                if (data.Details != null)
                {
                    foreach (var d in data.Details)
                    {
                        if (d.gl3Id.HasValue && d.gl3Id > 0) usedAccountIds.Add(d.gl3Id.Value);
                        if (int.TryParse(d.Transcode, out int tid) && tid > 0) usedAccountIds.Add(tid);
                    }
                }

                // Load all dropdowns ensuring all used accounts in this voucher are included
                LoadDropdowns(data.Votype, data.CompanyId, usedAccountIds);

                var type = data.Votype?.ToUpper();
                SetupViewBagFlags(type);

                int compId = data.CompanyId > 0 ? data.CompanyId : User.GetCompanyId();
                string? coCode = !string.IsNullOrEmpty(data.Cocode) ? data.Cocode : User.GetCompanyCode();
                string? voType = data.Votype;

                // Prev entry (previous record with lower Id)
                var prevId = _context.VoHead
                    .AsNoTracking()
                    .Where(x => !x.IsDeleted &&
                                (string.IsNullOrEmpty(voType) || x.Votype == voType) &&
                                (compId <= 0 || x.CompanyId == compId || (!string.IsNullOrEmpty(coCode) && coCode != "0" && x.Cocode == coCode)) &&
                                x.Id < id)
                    .OrderByDescending(x => x.Id)
                    .Select(x => x.Id)
                    .FirstOrDefault();

                // Next entry (next record with higher Id)
                var nextId = _context.VoHead
                    .AsNoTracking()
                    .Where(x => !x.IsDeleted &&
                                (string.IsNullOrEmpty(voType) || x.Votype == voType) &&
                                (compId <= 0 || x.CompanyId == compId || (!string.IsNullOrEmpty(coCode) && coCode != "0" && x.Cocode == coCode)) &&
                                x.Id > id)
                    .OrderBy(x => x.Id)
                    .Select(x => x.Id)
                    .FirstOrDefault();

                if (prevId == 0 && compId > 0)
                {
                    prevId = _context.VoHead
                        .AsNoTracking()
                        .Where(x => !x.IsDeleted &&
                                    (string.IsNullOrEmpty(voType) || x.Votype == voType) &&
                                    x.Id < id)
                        .OrderByDescending(x => x.Id)
                        .Select(x => x.Id)
                        .FirstOrDefault();
                }

                if (nextId == 0 && compId > 0)
                {
                    nextId = _context.VoHead
                        .AsNoTracking()
                        .Where(x => !x.IsDeleted &&
                                    (string.IsNullOrEmpty(voType) || x.Votype == voType) &&
                                    x.Id > id)
                        .OrderBy(x => x.Id)
                        .Select(x => x.Id)
                        .FirstOrDefault();
                }

                ViewBag.PrevId = prevId > 0 ? prevId : (int?)null;
                ViewBag.NextId = nextId > 0 ? nextId : (int?)null;

                return View(new VoucherVM
                {
                    Head = data,
                    Details = data.Details.ToList()
                });
            }
            catch (Exception ex)
            {
                _audit.LogAsync("Error", "Voucher", id.ToString(), ex.Message).Wait();
                TempData["ErrorMessage"] = "❌ Failed to load voucher for editing!";
                return RedirectToAction("Index", new { type = "" });
            }
        }

        private void SetupViewBagFlags(string? votype)
        {
            var type = votype?.ToUpper();
            ViewBag.VoucherType = type;
            ViewBag.Type = type;
            ViewBag.IsReceipt = type == "CR" || type == "BR";
            ViewBag.IsFull = type == "JV" || type == "CP" || type == "BP";
            ViewBag.IsCashReceipt = type == "CR";
            ViewBag.IsBankReceipt = type == "BR";
            ViewBag.IsCashPayment = type == "CP";
            ViewBag.IsBankPayment = type == "BP";
            ViewBag.Votype = GetVoucherTitle(type);
        }

        // EDIT POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(VoucherVM vm)
        {
            if (vm?.Head == null)
            {
                TempData["ErrorMessage"] = "❌ Invalid voucher data submitted!";
                return RedirectToAction("Index", new { type = "" });
            }

            var existing = _context.VoHead
                  .Include(x => x.Details)
                  .FirstOrDefault(x => x.Id == vm.Head.Id);

            if (existing == null)
            {
                TempData["ErrorMessage"] = "❌ Voucher not found!";
                return RedirectToAction("Index", new { type = "" });
            }

            var oldVono = existing.Vono;
            var oldType = existing.Votype;

            try
            {
                var setting = _context.VoucherTypeSettings
                   .FirstOrDefault(x => x.Code == oldType);

                // Filter details that have an account selected and either debit, credit, or tax amount
                var submittedDetails = (vm.Details ?? new List<VoDet>())
                    .Where(x => x.gl3Id != null && x.gl3Id > 0 && ((x.Dramt ?? 0) != 0 || (x.Cramt ?? 0) != 0 || (x.Ptax ?? 0) != 0))
                    .ToList();

                if (setting != null && setting.AutoBalance)
                {
                    var dr = submittedDetails.Sum(x => x.Dramt ?? 0);
                    var cr = submittedDetails.Sum(x => x.Cramt ?? 0);

                    if (dr != cr && oldType == "JV")
                    {
                        TempData["ErrorMessage"] = "❌ Debit and Credit amounts must be equal!";
                        SetupViewBagFlags(oldType);
                        LoadDropdowns(oldType);
                        return View(vm);
                    }
                }

                var account = _context.GLChart3.FirstOrDefault(x => x.Id == vm.Head.gl3Id);
              
                if (account == null && oldType != "JV")
                {
                    TempData["ErrorMessage"] = "❌ Invalid account selected!";
                    SetupViewBagFlags(oldType);
                    LoadDropdowns(oldType);
                    return View(vm);
                }

                // =========================================
                // 🔥 STEP 1: UPDATE VOUCHER HEAD
                // =========================================
                existing.Narration = vm.Head.Narration;
                existing.Vodate = vm.Head.Vodate;
                existing.PersonName = vm.Head.PersonName;
                existing.Invno = vm.Head.Invno;
                existing.gl3Id = vm.Head.gl3Id;
                existing.Partycode = vm.Head.Partycode;
                existing.Totdramt = submittedDetails.Sum(x => x.Dramt ?? 0);
                existing.Totcramt = submittedDetails.Sum(x => x.Cramt ?? 0);

                decimal netDiff = (existing.Totdramt ?? 0) - (existing.Totcramt ?? 0);
                existing.Diff = netDiff;
                existing.Hdramt = netDiff < 0 ? Math.Abs(netDiff) : 0;
                existing.Hcramt = netDiff > 0 ? netDiff : 0;
                existing.Entries = submittedDetails.Count;

                int currentCompId = User.GetCompanyId();
                if (currentCompId > 0) existing.CompanyId = currentCompId;
                int currentFyId = User.GetFinancialYearId();
                if (currentFyId > 0) existing.FinancialYearId = currentFyId;
                string currentCoCode = User.GetCompanyCode();
                if (!string.IsNullOrEmpty(currentCoCode) && currentCoCode != "0") existing.Cocode = currentCoCode;

                existing.Userid = User.GetUserId();
                existing.Ac1 = account?.AC1;
                existing.Ac3 = account?.AC3;
                existing.Haccode = account?.ACC;
                existing.ModifiedOn = DateTime.Now;
                existing.ModifiedBy = GetUser();

                // =========================================
                // 🔥 STEP 2: SYNC DETAILS (NO EF TRACKING CONFLICT)
                // =========================================
                var submittedIds = submittedDetails.Where(x => x.Id > 0).Select(x => x.Id).ToHashSet();

                // Soft-delete rows that were deleted by user in the UI
                if (existing.Details != null)
                {
                    var removedDetails = new List<VoDet>();
                    foreach (var d in existing.Details.Where(x => !x.IsDeleted))
                    {
                        if (!submittedIds.Contains(d.Id))
                        {
                            d.IsDeleted = true;
                            d.ModifiedOn = DateTime.Now;
                            d.ModifiedBy = GetUser();
                            removedDetails.Add(d);
                        }
                    }

                    if (removedDetails.Any())
                    {
                        UnmarkBiltisForVoucher(removedDetails, existing.CompanyId, existing.Cocode);
                    }
                }

                var activeDetails = new List<VoDet>();

                foreach (var d in submittedDetails)
                {
                    var detailAccount = _context.GLChart3.FirstOrDefault(x => x.Id == d.gl3Id);
                    if (detailAccount == null)
                        continue;

                    VoDet target;

                    // If existing tracked detail entity, update in-place!
                    if (d.Id > 0 && existing.Details != null && existing.Details.Any(x => x.Id == d.Id))
                    {
                        target = existing.Details.First(x => x.Id == d.Id);
                        target.IsDeleted = false;
                        target.ModifiedOn = DateTime.Now;
                        target.ModifiedBy = GetUser();
                    }
                    else
                    {
                        // New detail row added in UI
                        target = new VoDet
                        {
                            VoHeadId = existing.Id,
                            CreatedOn = DateTime.Now,
                            CreatedBy = GetUser(),
                            IsDeleted = false
                        };
                        _context.VoDet.Add(target);
                    }

                    target.gl3Id = d.gl3Id;
                    target.BiltyId = d.BiltyId;
                    if ((target.BiltyId == null || target.BiltyId == 0) && d.Billtino.HasValue && d.Billtino.Value > 0)
                    {
                        var matchBilty = _context.IssHead.FirstOrDefault(b => !b.IsDeleted && b.BillTiNo == d.Billtino.Value && (d.gl3Id == null || b.CustomerId == d.gl3Id));
                        if (matchBilty != null) target.BiltyId = matchBilty.Id;
                    }
                    target.Transcode = d.Transcode;
                    target.Billtino = d.Billtino;
                    target.Bilno = d.Bilno;
                    target.Vehicleno = d.Vehicleno;
                    target.Dramt = d.Dramt ?? 0;
                    target.Cramt = d.Cramt ?? 0;
                    target.Chqno = d.Chqno;
                    target.ChqDate = d.ChqDate;
                    target.Ptax = d.Ptax;
                    target.Narration = d.Narration;

                    target.Vono = existing.Vono;
                    target.Votype = existing.Votype;
                    target.Vodate = existing.Vodate;
                    target.Ac1 = detailAccount.AC1;
                    target.Ac3 = detailAccount.AC3;
                    target.Hacc = account?.ACC;
                    target.Acc = detailAccount.ACC;
                    target.Actype = detailAccount.AcType;
                    target.Cocode = existing.Cocode ?? User.GetCompanyCode();
                    target.Name = detailAccount.Name;
                    target.Ctype = detailAccount.CType;
                    target.EntryDate = vm.Head.EntryDate ?? existing.EntryDate;
                    target.Userid = User.GetUserId();

                    activeDetails.Add(target);
                }

                _context.SaveChanges();

                // =========================================
                // 🔥 STEP 3: REPOST GL TRANSACTIONS
                // =========================================
                _service.PostVoucher(existing, activeDetails);

                // 🔥 MARK SELECTED BILTIES AS USED (DescYN1 = 'Y' and VoucherId)
                MarkBiltisAsUsed(vm.SelectedBiltyIds, activeDetails, existing.CompanyId, existing.Cocode, existing.Id);

                // =========================================
                // 🔥 AUDIT LOG
                // =========================================
                _audit.LogAsync(
                    "Update",
                    "Voucher",
                    existing.Id.ToString(),
                    $"Updated {GetVoucherTitle(oldType)}: {oldVono}"
                ).Wait();

                TempData["InfoMessage"] = $"✏️ {GetVoucherTitle(oldType)} updated successfully!";
                return RedirectToAction("Index", new { type = existing.Votype });
            }
            catch (Exception ex)
            {
                _audit.LogAsync(
                    "Error",
                    "Voucher",
                    vm.Head.Id.ToString(),
                    ex.Message + (ex.InnerException != null ? " | Inner: " + ex.InnerException.Message : "")
                ).Wait();

                TempData["ErrorMessage"] = $"❌ Failed to update voucher: {ex.Message}";
                SetupViewBagFlags(oldType);
                LoadDropdowns(oldType);
                return View(vm);
            }
        }

        // DELETE
        //[HttpPost]
        //[ValidateAntiForgeryToken]
        //public IActionResult Delete(int id)
        //{
        //    try
        //    {
        //        var v = _context.VoHead
        //            .Include(x => x.Details)
        //            .FirstOrDefault(x => x.Id == id);

        //        if (v == null)
        //        {
        //            return Json(new { success = false, message = "Voucher not found!" });
        //        }

        //        var gl = _context.GLTrans
        //            .Where(x => x.RefId == v.Id);

        //        _context.GLTrans.RemoveRange(gl);

        //        _context.VoDet.RemoveRange(v.Details);
        //        _context.VoHead.Remove(v);

        //        _context.SaveChanges();

        //        _audit.LogAsync("Delete", "Voucher", id.ToString(),
        //            $"Deleted {v.Votype}: {v.Vono}").Wait();

        //        return Json(new { success = true, message = "Voucher deleted successfully!" });
        //    }
        //    catch (Exception ex)
        //    {
        //        return Json(new { success = false, message = ex.Message });
        //    }
        //}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id)
        {
            try
            {
                var v = _context.VoHead
                    .Include(x => x.Details)
                    .FirstOrDefault(x => x.Id == id);

                if (v == null)
                {
                    return Json(new { success = false, message = "Voucher not found!" });
                }

                // 🔥 GL REMOVE (same as before)
                var gl = _context.GLTrans
                    .Where(x => x.RefId == v.Id);

                _context.GLTrans.RemoveRange(gl);

                // 🔥 SOFT DELETE DETAILS (INSTEAD OF RemoveRange)
                foreach (var d in v.Details)
                {
                    d.IsDeleted = true;
                    d.ModifiedOn = DateTime.Now;
                    d.ModifiedBy = GetUser();

                    _context.VoDet.Update(d);
                }

                // 🔥 SOFT DELETE HEAD
                v.IsDeleted = true;
                v.ModifiedOn = DateTime.Now;
                v.ModifiedBy = GetUser();

                _context.VoHead.Update(v);

                _context.SaveChanges();

                // 🔥 UNMARK BILTIES IF DELETED (DescYN1 = null, VoucherId = null)
                UnmarkBiltisForVoucher(v.Details, v.CompanyId, v.Cocode, v.Id);

                _audit.LogAsync("Delete", "Voucher", id.ToString(),
                    $"Soft Deleted {v.Votype}: {v.Vono}").Wait();

                return Json(new { success = true, message = "Voucher deleted successfully!" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // AUTO VOUCHER NO
        private string GenerateVoucherNo(string type, DateTime? date = null)
        {
            var fy = _context.FinancialYears.FirstOrDefault(x => x.Id == User.GetFinancialYearId() && !x.IsDeleted)
                     ?? _context.FinancialYears.FirstOrDefault(x => !x.IsClosed && !x.IsDeleted);

            DateTime targetDate = date ?? DateTime.Now;
            string monthPart = targetDate.ToString("MM");
            string yearPart = fy?.StartDate.ToString("yy") ?? targetDate.ToString("yy");
            string code = monthPart + yearPart;   // e.g. 1026 for Oct 2026

            int companyId = User.GetCompanyId();
            string companyCode = User.GetCompanyCode();

            var query = _context.VoHead
                .AsNoTracking()
                .Where(x => !x.IsDeleted
                    && x.Votype != null
                    && x.Votype.Trim() == type.Trim()
                    && x.Vono != null
                    && EF.Functions.Like(x.Vono, "%/" + code + "%"));

            if (companyId > 0)
            {
                query = query.Where(x => x.CompanyId == companyId || (!string.IsNullOrEmpty(companyCode) && companyCode != "0" && x.Cocode == companyCode));
            }

            var existingVonocodes = query.Select(x => x.Vono).ToList();

            int maxNumber = 0;
            foreach (var doc in existingVonocodes)
            {
                if (!string.IsNullOrWhiteSpace(doc))
                {
                    var trimmed = doc.Trim();
                    var slashIdx = trimmed.IndexOf('/');
                    if (slashIdx > 0)
                    {
                        var prefix = trimmed.Substring(0, slashIdx).Trim();
                        var suffix = trimmed.Substring(slashIdx + 1).Trim();
                        if (suffix == code && int.TryParse(prefix, out int n))
                        {
                            if (n > maxNumber) maxNumber = n;
                        }
                    }
                }
            }

            int nextNumber = maxNumber + 1;
            return $"{nextNumber:D4}/{code}";
        }

        private string GetVoucherTitle(string type)
        {
            return type switch
            {
                "JV" => "Journal Voucher",
                "CR" => "Cash Receipt Voucher",
                "BR" => "Bank Receipt Voucher",
                "CP" => "Cash Payment Voucher",
                "BP" => "Bank Payment Voucher",
                _ => "Voucher Entry"
            };
        }

        private void LoadDropdowns(string votype, int? companyId = null, IEnumerable<int>? includeAccountIds = null)
        {
            try
            {
                int compId = companyId.HasValue && companyId.Value > 0 ? companyId.Value : User.GetCompanyId();
                int userCompId = User.GetCompanyId();
                var extraIds = includeAccountIds?.ToList() ?? new List<int>();

                ViewBag.Types = _context.VoucherTypeSettings.ToList();

                var partylist = _context.AcPara
                    .Where(a => AccountCategories.Party.Contains(a.ActypeCode)
                                && (a.CompanyId == compId || a.CompanyId == userCompId)
                                && a.Parent == "P")
                    .Select(a => a.Accode)
                    .Distinct();

                var partyChildIds = _context.AcPara
                    .Where(a => AccountCategories.Party.Contains(a.ActypeCode)
                                && (a.CompanyId == compId || a.CompanyId == userCompId)
                                && a.Parent == "C" && a.GLChart3Id.HasValue)
                    .Select(a => a.GLChart3Id.Value)
                    .Distinct();

                var partyAccounts = _context.GLChart3
                    .Where(g =>
                        g.AcType != "S" &&
                        (((g.CompanyId == compId || g.CompanyId == userCompId || g.CompanyId == 0 || g.CompanyId == null) &&
                          (partylist.Contains(g.AC1) || partyChildIds.Contains(g.Id))) ||
                         extraIds.Contains(g.Id))
                    )
                    .Select(g => new SelectListItem
                    {
                        Value = g.Id.ToString(),
                        Text = g.Name + " (" + (g.AC1 + g.AC3) + ")"
                    })
                    .OrderBy(x => x.Text)
                    .ToList();

                // ✅ Add default item at index 0
                partyAccounts.Insert(0, new SelectListItem
                {
                    Value = "",
                    Text = "-- Select Party Account --"
                });

                ViewBag.PartyAccounts = partyAccounts;

                var transporterList = _context.AcPara
                    .Where(a => AccountCategories.Transporter.Contains(a.ActypeCode)
                                && (a.CompanyId == compId || a.CompanyId == userCompId)
                                && a.Parent == "P")
                    .Select(a => a.Accode)
                    .Distinct();

                ViewBag.transporterList = _context.GLChart3
                    .Where(g =>
                        g.AcType != "S" &&
                        (((g.CompanyId == compId || g.CompanyId == userCompId || g.CompanyId == 0 || g.CompanyId == null) && transporterList.Contains(g.AC1)) ||
                         extraIds.Contains(g.Id))
                    )
                    .Select(g => new SelectListItem
                    {
                        Value = g.Id.ToString(),
                        Text = g.Name + " (" + (g.AC1 + g.AC3) + ")"
                    })
                    .OrderBy(x => x.Text)
                    .ToList();

                if (votype == "JV")
                {
                    ViewBag.HeaderAccounts = _context.GLChart3
                        .Where(g =>
                            g.AcType != "S" &&
                            ((g.CompanyId == compId || g.CompanyId == userCompId || g.CompanyId == 0 || g.CompanyId == null) ||
                             extraIds.Contains(g.Id))
                        )
                        .Select(g => new SelectListItem
                        {
                            Value = g.Id.ToString(),
                            Text = g.Name + " (" + (g.AC1 + g.AC3) + ")"
                        })
                        .OrderBy(x => x.Text)
                        .ToList();
                }
                else
                {
                    IEnumerable<string> allowedTypes = votype switch
                    {
                        "BP" or "BR" => AccountCategories.Bank,
                        "CP" or "CR" => AccountCategories.Cash,
                        _ => Array.Empty<string>()
                    };

                    var ac1List = _context.AcPara
                        .Where(a =>
                            allowedTypes.Contains(a.ActypeCode)
                            && (a.CompanyId == compId || a.CompanyId == userCompId)
                            && a.Parent == "P"
                        )
                        .Select(a => a.Accode)
                        .Distinct()
                        .ToList();

                    ViewBag.HeaderAccounts = _context.GLChart3
                        .Where(g =>
                            g.AcType != "S" &&
                            (((g.CompanyId == compId || g.CompanyId == userCompId || g.CompanyId == 0 || g.CompanyId == null) && ac1List.Contains(g.AC1)) ||
                             extraIds.Contains(g.Id))
                        )
                        .Select(g => new SelectListItem
                        {
                            Value = g.Id.ToString(),
                            Text = g.Name + " (" + (g.AC1 + g.AC3) + ")"
                        })
                        .OrderBy(x => x.Text)
                        .ToList();
                }

                ViewBag.Accounts = _context.GLChart3
                    .Where(g =>
                        g.AcType != "S" &&
                        ((g.CompanyId == compId || g.CompanyId == userCompId || g.CompanyId == 0 || g.CompanyId == null) ||
                         extraIds.Contains(g.Id))
                    )
                    .Select(g => new SelectListItem
                    {
                        Value = g.Id.ToString(),
                        Text = g.Name + " (" + (g.AC1 + g.AC3) + ")"
                    })
                    .OrderBy(x => x.Text)
                    .ToList();
            }
            catch (Exception ex)
            {
                _audit.LogAsync("Error", "LoadDropdowns", "0", ex.Message).Wait();
                throw;
            }
        }

        private class BiltyRawDto
        {
            public int Id { get; set; }
            public string? DocNo { get; set; }
            public DateTime? DocDate { get; set; }
            public string? CusName { get; set; }
            public string? VehicleNo { get; set; }
            public decimal? BilNo { get; set; }
            public decimal? BillTiNo { get; set; }
            public decimal NetAmt { get; set; }
            public int? VoucherId { get; set; }
            public string? DescYN1 { get; set; }
            public int? CustomerId { get; set; }
        }

        private class BiltyVoDetMatch
        {
            public int? BiltyId { get; set; }
            public int Billtino { get; set; }
            public int? Bilno { get; set; }
            public int? gl3Id { get; set; }
            public int VoucherId { get; set; }
            public string Vono { get; set; } = "";
            public string Votype { get; set; } = "";
            public DateTime? Vodate { get; set; }
        }

        private class BiltyVoucherItem
        {
            public int Id { get; set; }
            public string Vono { get; set; } = "";
            public string Votype { get; set; } = "";
            public string Vodate { get; set; } = "";
            public DateTime? RawVodate { get; set; }
            public int? Bilno { get; set; }
        }

        private List<object> EnrichBiltisWithVoucherInfo(List<BiltyRawDto> rawData, int? partyId = null, List<int>? partyAccountIds = null)
        {
            if (rawData == null || !rawData.Any())
                return new List<object>();

            var biltyIds = rawData
                .Where(x => x.Id > 0)
                .Select(x => x.Id)
                .Distinct()
                .ToList();

            var biltyNos = rawData
                .Where(x => x.BillTiNo.HasValue && x.BillTiNo.Value > 0)
                .Select(x => (int)x.BillTiNo.Value)
                .Distinct()
                .ToList();

            var voucherIds = rawData
                .Where(x => x.VoucherId.HasValue && x.VoucherId.Value > 0)
                .Select(x => x.VoucherId!.Value)
                .Distinct()
                .ToList();

            // 1. Efficiently query VoDet using indexed party accounts or top-100 bilty keys
            var voDetQuery = from vd in _context.VoDet.AsNoTracking()
                             join vh in _context.VoHead.AsNoTracking() on vd.VoHeadId equals vh.Id
                             where !vd.IsDeleted && !vh.IsDeleted
                             select new { vd, vh };

            if (partyAccountIds != null && partyAccountIds.Any())
            {
                // Instant indexed seek on gl3Id
                voDetQuery = voDetQuery.Where(x => x.vd.gl3Id.HasValue && partyAccountIds.Contains(x.vd.gl3Id.Value));
            }
            else if (partyId.HasValue && partyId.Value > 0)
            {
                int pId = partyId.Value;
                voDetQuery = voDetQuery.Where(x => x.vd.gl3Id == pId);
            }
            else
            {
                voDetQuery = voDetQuery.Where(x => (x.vd.BiltyId.HasValue && biltyIds.Contains(x.vd.BiltyId.Value)) ||
                                                   (x.vd.Billtino.HasValue && biltyNos.Contains(x.vd.Billtino.Value)));
            }

            var voDetMatches = voDetQuery.Select(x => new BiltyVoDetMatch
            {
                BiltyId = x.vd.BiltyId,
                Billtino = x.vd.Billtino ?? 0,
                Bilno = x.vd.Bilno,
                gl3Id = x.vd.gl3Id,
                VoucherId = x.vh.Id,
                Vono = x.vh.Vono ?? x.vd.Vono ?? "",
                Votype = x.vh.Votype ?? x.vd.Votype ?? "",
                Vodate = x.vh.Vodate ?? x.vd.Vodate
            }).ToList();

            // 2. Pre-index voDetMatches into O(1) Dictionaries to avoid O(N*M) linear scans
            // STRICT PRIMARY KEY MATCH: If vd.BiltyId is set, it belongs strictly to that BiltyId
            var byBiltyId = voDetMatches
                .Where(vd => vd.BiltyId.HasValue && vd.BiltyId.Value > 0)
                .GroupBy(vd => vd.BiltyId!.Value)
                .ToDictionary(
                    g => g.Key,
                    g => g.GroupBy(vd => vd.VoucherId)
                          .Select(vg => vg.First())
                          .Select(vd => new BiltyVoucherItem
                          {
                              Id = vd.VoucherId,
                              Vono = vd.Vono,
                              Votype = vd.Votype,
                              Vodate = vd.Vodate != null ? vd.Vodate.Value.ToString("dd-MMM-yyyy") : "",
                              RawVodate = vd.Vodate,
                              Bilno = vd.Bilno
                          })
                          .ToList()
                );

            // LEGACY ONLY: Only include VoDet where BiltyId is NULL or 0!
            // If a VoDet already has a BiltyId, it belongs to that bilty and can NEVER be matched loosely to another bilty!
            var byBilltino = voDetMatches
                .Where(vd => (!vd.BiltyId.HasValue || vd.BiltyId.Value == 0) && vd.Billtino > 0)
                .GroupBy(vd => vd.Billtino)
                .ToDictionary(
                    g => g.Key,
                    g => g.GroupBy(vd => vd.VoucherId)
                          .Select(vg => vg.First())
                          .Select(vd => new BiltyVoucherItem
                          {
                              Id = vd.VoucherId,
                              Vono = vd.Vono,
                              Votype = vd.Votype,
                              Vodate = vd.Vodate != null ? vd.Vodate.Value.ToString("dd-MMM-yyyy") : "",
                              RawVodate = vd.Vodate,
                              Bilno = vd.Bilno
                          })
                          .ToList()
                );

            // 3. Map extra vouchers from IssHead.VoucherId
            var matchedVoHeadIds = new HashSet<int>(voDetMatches.Select(m => m.VoucherId));
            var extraVoucherIds = voucherIds.Where(id => !matchedVoHeadIds.Contains(id)).Distinct().ToList();
            var extraVoucherMap = extraVoucherIds.Any()
                ? _context.VoHead
                    .AsNoTracking()
                    .Where(v => !v.IsDeleted && extraVoucherIds.Contains(v.Id))
                    .ToDictionary(v => v.Id, v => v)
                : new Dictionary<int, VoHead>();

            var data = rawData.Select(x =>
            {
                var vouchersForThisBilty = new List<BiltyVoucherItem>();
                var seenVoucherIds = new HashSet<int>();

                // 1. Direct exact lookup by BiltyId (Primary Foreign Key)
                if (byBiltyId.TryGetValue(x.Id, out var itemsById))
                {
                    foreach (var v in itemsById)
                    {
                        if (seenVoucherIds.Add(v.Id))
                            vouchersForThisBilty.Add(v);
                    }
                }

                // 2. Legacy fallback lookup by Billtino:
                // CRITICAL: Only check legacy unlinked vouchers if this bilty was actually marked as used (DescYN1 == 'Y' or VoucherId > 0)
                // If a bilty has DescYN1 != 'Y' and VoucherId == null and no VoDet links to its Id, it is brand new / unpicked!
                if ((x.DescYN1 == "Y" || (x.VoucherId.HasValue && x.VoucherId.Value > 0)) && vouchersForThisBilty.Count == 0)
                {
                    int bNo = (int)(x.BillTiNo ?? 0);
                    if (bNo > 0 && byBilltino.TryGetValue(bNo, out var itemsByNo))
                    {
                        foreach (var v in itemsByNo)
                        {
                            // Voucher date cannot be earlier than bilty date
                            if (v.RawVodate.HasValue && x.DocDate.HasValue && v.RawVodate.Value.Date < x.DocDate.Value.Date)
                            {
                                continue;
                            }

                            // If BilNo is present on either, verify it matches
                            if (x.BilNo.HasValue && x.BilNo.Value > 0 && v.Bilno.HasValue && v.Bilno.Value > 0 && v.Bilno.Value != (int)x.BilNo.Value)
                            {
                                continue;
                            }

                            if (seenVoucherIds.Add(v.Id))
                                vouchersForThisBilty.Add(v);
                        }
                    }
                }

                // 3. Verify IssHead.VoucherId only if VoDet actually contains this bilty or party
                if (x.VoucherId.HasValue && x.VoucherId.Value > 0 && !seenVoucherIds.Contains(x.VoucherId.Value))
                {
                    if (extraVoucherMap.TryGetValue(x.VoucherId.Value, out var ev))
                    {
                        bool actuallyBelongs = _context.VoDet.AsNoTracking().Any(vd =>
                            !vd.IsDeleted &&
                            vd.VoHeadId == x.VoucherId.Value &&
                            (vd.BiltyId == x.Id || ((!vd.BiltyId.HasValue || vd.BiltyId.Value == 0) && vd.Billtino == (int)(x.BillTiNo ?? 0) && (x.CustomerId == null || vd.gl3Id == x.CustomerId))));

                        if (actuallyBelongs && seenVoucherIds.Add(x.VoucherId.Value))
                        {
                            vouchersForThisBilty.Add(new BiltyVoucherItem
                            {
                                Id = ev.Id,
                                Vono = ev.Vono ?? "",
                                Votype = ev.Votype ?? "",
                                Vodate = ev.Vodate != null ? ev.Vodate.Value.ToString("dd-MMM-yyyy") : "",
                                RawVodate = ev.Vodate
                            });
                        }
                    }
                }

                var voucherCount = vouchersForThisBilty.Count;
                var vonoList = vouchersForThisBilty
                    .Select(v => v.Vono)
                    .Where(v => !string.IsNullOrWhiteSpace(v))
                    .Distinct()
                    .ToList();
                string combinedVono = string.Join(", ", vonoList);
                int? primaryVoucherId = vouchersForThisBilty.FirstOrDefault()?.Id ?? x.VoucherId;

                // CRITICAL: A bilty is only used if it has vouchers or DescYN1 == 'Y'
                bool isUsed = voucherCount > 0 || (x.DescYN1 == "Y");

                return (object)new
                {
                    id = x.Id,
                    docNo = x.DocNo ?? "",
                    docDate = x.DocDate.HasValue ? x.DocDate.Value.ToString("dd-MMM-yyyy") : "",
                    docDateRaw = x.DocDate.HasValue ? x.DocDate.Value.ToString("yyyy-MM-dd") : "",
                    cusName = x.CusName ?? "",
                    vehicleNo = x.VehicleNo ?? "",
                    bilNo = x.BilNo.HasValue ? x.BilNo.Value.ToString("0") : "",
                    billTiNo = x.BillTiNo.HasValue ? x.BillTiNo.Value.ToString("0") : "",
                    netAmt = x.NetAmt,
                    voucherId = primaryVoucherId,
                    vono = combinedVono,
                    voucherCount = voucherCount,
                    vouchers = vouchersForThisBilty.Select(v => new { id = v.Id, vono = v.Vono, votype = v.Votype, vodate = v.Vodate }).ToList(),
                    isUsed = isUsed
                };
            }).ToList();

            return data;
        }

        // =====================================================================
        // 🔥 GET PENDING BILTIES FOR SELECTED PARTY (ISSHEAD where DescYN1 <> 'Y' or VoucherId == currentVoucherId)
        // =====================================================================
        [HttpGet]
        public IActionResult GetPartyBiltis(int partyId, int? currentVoucherId = null)
        {
            try
            {
                if (partyId <= 0)
                {
                    return Json(new { success = false, message = "Please select a valid party account." });
                }

                int companyId = User.GetCompanyId();
                string companyCode = User.GetCompanyCode();

                var party = _context.GLChart3.FirstOrDefault(x => x.Id == partyId);
                if (party == null)
                {
                    return Json(new { success = false, message = "Party account not found." });
                }

                string partyAcc = ((party.AC1 ?? "") + (party.AC3 ?? "")).Trim();
                string accCode = (party.ACC ?? "").Trim();

                var partyAccountIds = _context.GLChart3
                    .AsNoTracking()
                    .Where(x => x.Id == partyId ||
                                (!string.IsNullOrEmpty(partyAcc) && (x.AC1 + x.AC3) == partyAcc) ||
                                (!string.IsNullOrEmpty(accCode) && x.ACC == accCode))
                    .Select(x => x.Id)
                    .ToList();

                var query = _context.IssHead
                    .AsNoTracking()
                    .Where(x => !x.IsDeleted);

                // Match by CustomerId or CusCode
                query = query.Where(x => x.CustomerId == partyId ||
                                         (!string.IsNullOrEmpty(partyAcc) && x.CusCode == partyAcc) ||
                                         (!string.IsNullOrEmpty(accCode) && x.CusCode == accCode));

                var rawData = query
                    .OrderBy(x => x.DocDate)
                    .ThenBy(x => x.BilNo)
                    .ThenBy(x => x.BillTiNo)
                    .Select(x => new BiltyRawDto
                    {
                        Id = x.Id,
                        DocNo = x.DocNo,
                        DocDate = x.DocDate,
                        CusName = x.CusName ?? party.Name,
                        VehicleNo = x.VehicleNo ?? "",
                        BilNo = x.BilNo,
                        BillTiNo = x.BillTiNo,
                        NetAmt = x.NetAmt ?? 0,
                        VoucherId = x.VoucherId,
                        DescYN1 = x.DescYN1,
                        CustomerId = x.CustomerId
                    })
                    .ToList();

                var data = EnrichBiltisWithVoucherInfo(rawData, partyId, partyAccountIds);

                return Json(new
                {
                    success = true,
                    partyId = party.Id,
                    partyName = party.Name,
                    partyCode = party.ACC ?? ((party.AC1 ?? "") + (party.AC3 ?? "")),
                    data = data
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // =====================================================================
        // 🔥 SEARCH BILTIS BY EXACT MATCH (ACROSS ISSHEAD, EVEN IF SELECTED OR NOT)
        // =====================================================================
        [HttpGet]
        public IActionResult SearchPartyBiltis(
            int? partyId,
            string? docDate,
            string? cusName,
            string? vehicleNo,
            string? bilNo,
            string? billTiNo,
            string? netAmt,
            string? q)
        {
            try
            {
                int companyId = User.GetCompanyId();
                string companyCode = User.GetCompanyCode();

                var query = _context.IssHead.AsNoTracking().Where(x => !x.IsDeleted);

                if (companyId > 0)
                {
                    query = query.Where(x => x.CompanyId == companyId || (!string.IsNullOrEmpty(companyCode) && companyCode != "0" && x.CoCode == companyCode));
                }

                // If partyId is provided, filter by that party
                if (partyId.HasValue && partyId.Value > 0)
                {
                    var party = _context.GLChart3.FirstOrDefault(x => x.Id == partyId.Value);
                    if (party != null)
                    {
                        string partyAcc = ((party.AC1 ?? "") + (party.AC3 ?? "")).Trim();
                        string accCode = (party.ACC ?? "").Trim();
                        query = query.Where(x => x.CustomerId == partyId.Value ||
                                                 (!string.IsNullOrEmpty(partyAcc) && x.CusCode == partyAcc) ||
                                                 (!string.IsNullOrEmpty(accCode) && x.CusCode == accCode));
                    }
                }

                // EXACT MATCH: Bilty No
                if (!string.IsNullOrWhiteSpace(billTiNo))
                {
                    if (decimal.TryParse(billTiNo.Trim(), out var bVal))
                        query = query.Where(x => x.BillTiNo == bVal);
                    else
                        query = query.Where(x => x.BillTiNo != null && x.BillTiNo.ToString() == billTiNo.Trim());
                }

                // EXACT MATCH: Bil No / Doc No
                if (!string.IsNullOrWhiteSpace(bilNo))
                {
                    if (decimal.TryParse(bilNo.Trim(), out var bilVal))
                        query = query.Where(x => x.BilNo == bilVal);
                    else
                        query = query.Where(x => (x.BilNo != null && x.BilNo.ToString() == bilNo.Trim()) || (x.DocNo != null && x.DocNo == bilNo.Trim()));
                }

                // EXACT MATCH: Vehicle No (case-insensitive)
                if (!string.IsNullOrWhiteSpace(vehicleNo))
                {
                    var veh = vehicleNo.Trim().ToLower();
                    query = query.Where(x => x.VehicleNo != null && x.VehicleNo.Trim().ToLower() == veh);
                }

                // EXACT MATCH: CusName / Party Name (case-insensitive)
                if (!string.IsNullOrWhiteSpace(cusName))
                {
                    var cName = cusName.Trim().ToLower();
                    query = query.Where(x => x.CusName != null && x.CusName.Trim().ToLower() == cName);
                }

                // EXACT MATCH: Net Amt
                if (!string.IsNullOrWhiteSpace(netAmt) && decimal.TryParse(netAmt.Trim().Replace(",", ""), out var nVal))
                {
                    query = query.Where(x => x.NetAmt == nVal);
                }

                // EXACT MATCH: Doc Date
                if (!string.IsNullOrWhiteSpace(docDate) && DateTime.TryParse(docDate.Trim(), out var dVal))
                {
                    query = query.Where(x => x.DocDate.HasValue && x.DocDate.Value.Date == dVal.Date);
                }

                // Global search exact match
                if (!string.IsNullOrWhiteSpace(q))
                {
                    var qTrim = q.Trim();
                    if (decimal.TryParse(qTrim.Replace(",", ""), out var qDec))
                    {
                        query = query.Where(x => x.BillTiNo == qDec || x.BilNo == qDec || x.NetAmt == qDec);
                    }
                    else
                    {
                        var qLow = qTrim.ToLower();
                        query = query.Where(x => (x.VehicleNo != null && x.VehicleNo.Trim().ToLower() == qLow) ||
                                                 (x.CusName != null && x.CusName.Trim().ToLower() == qLow));
                    }
                }

                var rawData = query
                    .OrderBy(x => x.DocDate)
                    .Take(100)
                    .Select(x => new BiltyRawDto
                    {
                        Id = x.Id,
                        DocNo = x.DocNo,
                        DocDate = x.DocDate,
                        CusName = x.CusName,
                        VehicleNo = x.VehicleNo ?? "",
                        BilNo = x.BilNo,
                        BillTiNo = x.BillTiNo,
                        NetAmt = x.NetAmt ?? 0,
                        VoucherId = x.VoucherId,
                        DescYN1 = x.DescYN1,
                        CustomerId = x.CustomerId
                    })
                    .ToList();

                var data = EnrichBiltisWithVoucherInfo(rawData, partyId);

                return Json(new { success = true, data = data });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // =====================================================================
        // 🔥 HELPER: MARK BILTIS AS USED (DescYN1 = 'Y', VoucherId = voucherId)
        // =====================================================================
        private void MarkBiltisAsUsed(List<int>? selectedBiltyIds, List<VoDet>? details, int companyId, string? cocode, int? voucherId = null)
        {
            try
            {
                var idsToMark = new HashSet<int>();
                if (selectedBiltyIds != null && selectedBiltyIds.Any())
                {
                    foreach (var id in selectedBiltyIds)
                    {
                        if (id > 0) idsToMark.Add(id);
                    }
                }

                // Also identify by BiltyId, BillTiNo and BilNo from details
                if (details != null)
                {
                    foreach (var d in details)
                    {
                        if (d.BiltyId.HasValue && d.BiltyId.Value > 0)
                        {
                            idsToMark.Add(d.BiltyId.Value);
                        }
                        else if (d.Billtino.HasValue && d.Billtino.Value > 0)
                        {
                            decimal bNo = d.Billtino.Value;
                            decimal? bilNo = d.Bilno;
                            int? partyGl3Id = d.gl3Id;

                            var matches = _context.IssHead
                                .Where(b => !b.IsDeleted &&
                                            b.BillTiNo == bNo &&
                                            (bilNo == null || bilNo == 0 || b.BilNo == bilNo) &&
                                            (partyGl3Id == null || b.CustomerId == partyGl3Id) &&
                                            (companyId == 0 || b.CompanyId == companyId || b.CoCode == cocode))
                                .Select(b => b.Id)
                                .ToList();

                            foreach (var mid in matches) idsToMark.Add(mid);
                        }
                    }
                }

                if (idsToMark.Any())
                {
                    var biltis = _context.IssHead.Where(b => idsToMark.Contains(b.Id)).ToList();
                    foreach (var b in biltis)
                    {
                        b.DescYN1 = "Y";
                        if (voucherId.HasValue && voucherId.Value > 0)
                        {
                            b.VoucherId = voucherId.Value;
                        }
                        b.ModifiedOn = DateTime.Now;
                        b.ModifiedBy = GetUser();
                        _context.Entry(b).State = EntityState.Modified;
                    }
                    _context.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                _audit.LogAsync("Error", "MarkBiltisAsUsed", "0", ex.Message).Wait();
            }
        }

        // =====================================================================
        // 🔥 HELPER: UNMARK BILTIS IF VOUCHER DELETED / UNSELECTED (DescYN1 = null, VoucherId = null)
        // =====================================================================
        private void UnmarkBiltisForVoucher(IEnumerable<VoDet>? details, int companyId, string? cocode, int? voucherId = null)
        {
            try
            {
                var idsToRelease = new HashSet<int>();

                if (voucherId.HasValue && voucherId.Value > 0)
                {
                    var byVoucher = _context.IssHead
                        .Where(b => b.VoucherId == voucherId.Value)
                        .Select(b => b.Id)
                        .ToList();
                    foreach (var id in byVoucher) idsToRelease.Add(id);
                }

                if (details != null)
                {
                    foreach (var d in details)
                    {
                        if (d.BiltyId.HasValue && d.BiltyId.Value > 0)
                        {
                            idsToRelease.Add(d.BiltyId.Value);
                        }
                        else if (d.Billtino.HasValue && d.Billtino.Value > 0)
                        {
                            decimal bNo = d.Billtino.Value;
                            decimal? bilNo = d.Bilno;
                            int? partyGl3Id = d.gl3Id;

                            var matches = _context.IssHead
                                .Where(b => b.BillTiNo == bNo &&
                                            (bilNo == null || bilNo == 0 || b.BilNo == bilNo) &&
                                            (partyGl3Id == null || b.CustomerId == partyGl3Id) &&
                                            b.DescYN1 == "Y" &&
                                            (companyId == 0 || b.CompanyId == companyId || b.CoCode == cocode))
                                .Select(b => b.Id)
                                .ToList();

                            foreach (var mid in matches) idsToRelease.Add(mid);
                        }
                    }
                }

                if (idsToRelease.Any())
                {
                    var biltis = _context.IssHead.Where(b => idsToRelease.Contains(b.Id)).ToList();
                    foreach (var b in biltis)
                    {
                        int bNoInt = (int)(b.BillTiNo ?? 0);
                        var remainingVoucher = _context.VoDet
                            .AsNoTracking()
                            .Where(vd => !vd.IsDeleted &&
                                         (!voucherId.HasValue || vd.VoHeadId != voucherId.Value) &&
                                         vd.VoHead != null && !vd.VoHead.IsDeleted &&
                                         (vd.BiltyId == b.Id ||
                                          (vd.Billtino == bNoInt && (b.CustomerId == null || vd.gl3Id == b.CustomerId) && (b.BilNo == null || b.BilNo == 0 || vd.Bilno == b.BilNo))))
                            .Select(vd => new { vd.VoHeadId })
                            .FirstOrDefault();

                        if (remainingVoucher != null)
                        {
                            b.DescYN1 = "Y";
                            b.VoucherId = remainingVoucher.VoHeadId;
                        }
                        else
                        {
                            b.DescYN1 = null;
                            b.VoucherId = null;
                        }

                        b.ModifiedOn = DateTime.Now;
                        b.ModifiedBy = GetUser();
                        _context.Entry(b).State = EntityState.Modified;
                    }
                    _context.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                _audit.LogAsync("Error", "UnmarkBiltisForVoucher", "0", ex.Message).Wait();
            }
        }
    }
}
