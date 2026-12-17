import React, { useCallback, useEffect, useMemo, useState } from 'react'
import { api, exportCurrentTable } from '../api'
import { Pagination } from '../components/EnterprisePrimitives'
import { Flash } from './DirectoryPages'
import {
  VinaAuditDiffDrawer,
  VinaEmptyState,
  VinaFloatingBulkBar,
  VinaKpiStrip,
  VinaListToolbar,
  VinaSavedViewsBar,
  VinaSkeletonTable,
  useVinaPageExport
} from '../vinacore-ui'

const QUICK_CONVERTER_PRESETS = [
  {
    label: 'Bình Dương → TP.HCM',
    oldProvince63: 'Bình Dương',
    oldDistrict: 'TP. Thủ Dầu Một',
    oldWard: 'Phường Phú Cường',
    street: '538 Đại lộ Bình Dương'
  },
  {
    label: 'Hải Dương → Hải Phòng',
    oldProvince63: 'Hải Dương',
    oldDistrict: 'TP. Hải Dương',
    oldWard: 'Phường Trần Hưng Đạo',
    street: '102 Quang Trung'
  },
  {
    label: 'Quảng Nam → Đà Nẵng',
    oldProvince63: 'Quảng Nam',
    oldDistrict: 'TP. Hội An',
    oldWard: 'Phường Minh An',
    street: '28 Trần Phú'
  },
  {
    label: 'Bắc Giang → Bắc Ninh',
    oldProvince63: 'Bắc Giang',
    oldDistrict: 'TP. Bắc Giang',
    oldWard: 'Phường Hoàng Văn Thụ',
    street: '45 Nguyễn Văn Cừ'
  },
  {
    label: 'BR-VT → TP.HCM',
    oldProvince63: 'Bà Rịa - Vũng Tàu',
    oldDistrict: 'TP. Vũng Tàu',
    oldWard: 'Phường Thắng Tam',
    street: '188 Thùy Vân'
  },
  {
    label: 'Sóc Trăng → Cần Thơ',
    oldProvince63: 'Sóc Trăng',
    oldDistrict: 'TP. Sóc Trăng',
    oldWard: 'Phường 2',
    street: '64 Hai Bà Trưng'
  },
  {
    label: 'Thái Bình → Hưng Yên',
    oldProvince63: 'Thái Bình',
    oldDistrict: 'TP. Thái Bình',
    oldWard: 'Phường Lê Hồng Phong',
    street: '19 Lý Bôn'
  },
  {
    label: 'Nam Định → Ninh Bình',
    oldProvince63: 'Nam Định',
    oldDistrict: 'TP. Nam Định',
    oldWard: 'Phường Trần Đăng Ninh',
    street: '88 Hùng Vương'
  }
]

const INITIAL_MIGRATION_QUEUE = [
  {
    recordId: 'DL-BD-01',
    entityName: 'Đại lý Hyundai Bình Dương 3S',
    entityType: 'Đại lý 3S',
    oldProvince63: 'Bình Dương',
    oldDistrict: 'TP. Thủ Dầu Một',
    oldWard: 'Phường Phú Cường',
    street: '538 Đại lộ Bình Dương',
    status: 'pending',
    migrated: null
  },
  {
    recordId: 'KH-HD-104',
    entityName: 'Công ty TNHH Cơ khí Hải Dương',
    entityType: 'Khách hàng B2B',
    oldProvince63: 'Hải Dương',
    oldDistrict: 'TP. Hải Dương',
    oldWard: 'Phường Trần Hưng Đạo',
    street: '102 Quang Trung',
    status: 'pending',
    migrated: null
  },
  {
    recordId: 'HD-QN-2025-88',
    entityName: 'Hóa đơn TT78 · Resort Phố Cổ Hội An',
    entityType: 'Hóa đơn TT78',
    oldProvince63: 'Quảng Nam',
    oldDistrict: 'TP. Hội An',
    oldWard: 'Phường Minh An',
    street: '28 Trần Phú',
    status: 'pending',
    migrated: null
  },
  {
    recordId: 'KH-BG-312',
    entityName: 'Nhà máy Linh kiện KCN Quang Châu',
    entityType: 'Khách hàng B2B',
    oldProvince63: 'Bắc Giang',
    oldDistrict: 'TP. Bắc Giang',
    oldWard: 'Phường Hoàng Văn Thụ',
    street: '45 Nguyễn Văn Cừ',
    status: 'pending',
    migrated: null
  },
  {
    recordId: 'DL-VT-09',
    entityName: 'Showroom Dịch vụ Vũng Tàu 2S',
    entityType: 'Đại lý 3S',
    oldProvince63: 'Bà Rịa - Vũng Tàu',
    oldDistrict: 'TP. Vũng Tàu',
    oldWard: 'Phường Thắng Tam',
    street: '188 Thùy Vân',
    status: 'pending',
    migrated: null
  },
  {
    recordId: 'HD-HG-409',
    entityName: 'Hóa đơn Cước Kho Nông sản Vị Thanh',
    entityType: 'Hóa đơn TT78',
    oldProvince63: 'Hậu Giang',
    oldDistrict: 'TP. Vị Thanh',
    oldWard: 'Phường 1',
    street: '12 Nguyễn Công Trứ',
    status: 'pending',
    migrated: null
  },
  {
    recordId: 'KH-TB-518',
    entityName: 'Kho Phân phối Dệt may Thái Bình',
    entityType: 'Kho vận',
    oldProvince63: 'Thái Bình',
    oldDistrict: 'TP. Thái Bình',
    oldWard: 'Phường Lê Hồng Phong',
    street: '19 Lý Bôn',
    status: 'pending',
    migrated: null
  },
  {
    recordId: 'KH-ND-622',
    entityName: 'Chi nhánh Logistics Nam Định',
    entityType: 'Kho vận',
    oldProvince63: 'Nam Định',
    oldDistrict: 'TP. Nam Định',
    oldWard: 'Phường Trần Đăng Ninh',
    street: '88 Hùng Vương',
    status: 'pending',
    migrated: null
  }
]

const AUDIT_FIELD_LABELS = {
  schemaStandard: 'Chuẩn địa giới hành chính',
  legacyProvincesInBatch: 'Tỉnh/TP cũ (63 tỉnh)',
  canonicalProvinces34InBatch: 'Tỉnh/TP chuẩn 2025 (34 tỉnh)',
  legacyDistrictTierCount: 'Số bản ghi còn cấp Quận/Huyện',
  sampleAddress: 'Địa chỉ đại diện trong lô',
  unnormalizedRecords: 'Bản ghi chưa chuẩn hóa',
  convertedRecords: 'Bản ghi đã chuẩn hóa 2 cấp',
  effectiveDate: 'Ngày hiệu lực pháp lý',
  recordId: 'Mã bản ghi',
  entityName: 'Đối tượng (Khách hàng / Đại lý / Hóa đơn)',
  entityType: 'Phân loại bản ghi',
  adminSchema: 'Mô hình phân cấp',
  province: 'Tỉnh / Thành phố',
  district: 'Quận / Huyện (Cấp trung gian)',
  ward: 'Phường / Xã / Đặc khu (Cấp 2)',
  street: 'Số nhà / Đường phố',
  fullAddress: 'Địa chỉ đầy đủ',
  logisticsZone: 'Vùng cước Logistics',
  taxAuthorityCode: 'Mã CQT Hóa đơn TT78',
  confidencePct: 'Độ tin cậy đối khớp (%)'
}

function buildAuditEntriesForJob(job) {
  if (!job) return []
  const entries = [
    {
      id: `${job.id}_summary`,
      actionLabel: `Tổng hợp lô ${job.jobCode}`,
      actor: job.actor || 'Chuyên viên Điều phối',
      actorRole: job.actorRole || 'Điều phối Logistics',
      timestamp: job.createdAtUtc,
      note: job.note,
      before: job.before || {},
      after: job.after || {}
    }
  ]
  if (Array.isArray(job.items)) {
    job.items.forEach((it, idx) => {
      entries.push({
        id: `${job.id}_item_${idx}`,
        actionLabel: `${it.recordId} · ${it.entityType}`,
        actor: job.actor || 'Chuyên viên Điều phối',
        actorRole: job.actorRole || 'Điều phối Logistics',
        timestamp: job.createdAtUtc,
        note: it.mergedNote,
        before: it.beforeSnapshot || {
          province: it.oldProvince63,
          district: it.droppedDistrict,
          ward: it.oldWard,
          fullAddress: it.beforeAddress3Tier
        },
        after: it.afterSnapshot || {
          province: `${it.newProvince34} (${it.newProvinceCode34})`,
          district: null,
          ward: it.newWard2Tier,
          fullAddress: it.afterAddress2Tier,
          logisticsZone: it.logisticsZone,
          taxAuthorityCode: it.taxAuthorityCode
        }
      })
    })
  }
  return entries
}

export function Vn34ProvinceStudioPage() {
  const [provinces, setProvinces] = useState([])
  const [mappings, setMappings] = useState([])
  const [jobs, setJobs] = useState([])
  const [loading, setLoading] = useState(true)
  const [flash, setFlash] = useState(null)

  // Filters & views
  const [activeTab, setActiveTab] = useState('provinces34') // 'provinces34' | 'mappings63' | 'batchQueue'
  const [search, setSearch] = useState('')
  const [regionFilter, setRegionFilter] = useState('')
  const [mergedFilter, setMergedFilter] = useState('all') // 'all' | 'merged' | 'retained' | 'city'
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)

  // Live 63 -> 34 (2-tier) converter state
  const [convForm, setConvForm] = useState({
    oldProvince63: 'Bình Dương',
    oldDistrict: 'TP. Thủ Dầu Một',
    oldWard: 'Phường Phú Cường',
    street: '538 Đại lộ Bình Dương'
  })
  const [convBusy, setConvBusy] = useState(false)
  const [convResult, setConvResult] = useState(null)

  // Batch migration queue & selection (for VinaFloatingBulkBar)
  const [queueRows, setQueueRows] = useState(INITIAL_MIGRATION_QUEUE)
  const [selectedIds, setSelectedIds] = useState(['DL-BD-01', 'KH-HD-104', 'HD-QN-2025-88'])
  const [batchSourceApp, setBatchSourceApp] = useState('MiniGeo · Đồng bộ 40 App')
  const [batchBusy, setBatchBusy] = useState(false)

  // Audit Diff Drawer state
  const [auditOpen, setAuditOpen] = useState(false)
  const [auditJob, setAuditJob] = useState(null)

  const loadData = useCallback(async () => {
    setLoading(true)
    try {
      const [pRes, mRes, jRes] = await Promise.all([
        api.vn2025Provinces34(),
        api.vn2025Mappings(),
        api.vn2025MigrationJobs(20).catch(() => ({ data: { items: [] } }))
      ])
      setProvinces(pRes.data?.items || [])
      setMappings(mRes.data?.items || [])
      setJobs(jRes.data?.items || [])
    } catch (e) {
      setFlash({ ok: false, text: e.message || 'Không thể tải danh mục 34 tỉnh/TP 2025.' })
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => {
    loadData()
  }, [loadData])

  // Auto-run initial sample conversion so operator immediately sees 3-tier -> 2-tier output
  const runConvert = useCallback(async (payload) => {
    const target = payload || convForm
    if (!target.oldProvince63?.trim()) {
      setFlash({ ok: false, text: 'Vui lòng nhập tên hoặc mã Tỉnh/TP cũ (63 tỉnh).' })
      return
    }
    setConvBusy(true)
    try {
      const res = await api.vn2025ConvertAddress(target)
      setConvResult(res.data)
      if (!res.data?.matched) {
        setFlash({ warn: true, text: res.data?.mergedNote || 'Không tìm thấy tỉnh/TP phù hợp.' })
      }
    } catch (e) {
      setFlash({ ok: false, text: e.message || 'Lỗi chuyển đổi địa chỉ.' })
    } finally {
      setConvBusy(false)
    }
  }, [convForm])

  useEffect(() => {
    runConvert(QUICK_CONVERTER_PRESETS[0])
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  // Filtered datasets
  const filteredProvinces = useMemo(() => {
    const q = search.trim().toLowerCase()
    return provinces.filter((p) => {
      if (regionFilter && p.region !== regionFilter) return false
      if (mergedFilter === 'merged' && !p.isMerged) return false
      if (mergedFilter === 'retained' && p.isMerged) return false
      if (mergedFilter === 'city' && !String(p.kind || '').includes('Trung ương')) return false
      if (!q) return true
      const hay = `${p.code34} ${p.name34} ${p.kind} ${p.region} ${(p.mergedFrom63 || []).join(' ')} ${p.adminCenter} ${p.logisticsZone} ${p.taxAuthorityCode}`.toLowerCase()
      return hay.includes(q)
    })
  }, [provinces, regionFilter, mergedFilter, search])

  const filteredMappings = useMemo(() => {
    const q = search.trim().toLowerCase()
    return mappings.filter((m) => {
      if (mergedFilter === 'merged' && m.mappingType !== 'Merged') return false
      if (mergedFilter === 'retained' && m.mappingType !== 'Retained') return false
      if (!q) return true
      const hay = `${m.oldProvinceCode63} ${m.oldProvinceName63} ${m.oldDistrictSample} ${m.oldWardSample} ${m.newProvinceCode34} ${m.newProvinceName34} ${m.newWard2TierSample} ${m.mergedNote}`.toLowerCase()
      return hay.includes(q)
    })
  }, [mappings, mergedFilter, search])

  const filteredQueue = useMemo(() => {
    const q = search.trim().toLowerCase()
    if (!q) return queueRows
    return queueRows.filter((r) =>
      `${r.recordId} ${r.entityName} ${r.entityType} ${r.oldProvince63} ${r.oldDistrict} ${r.oldWard} ${r.street} ${r.migrated?.afterAddress2Tier || ''}`.toLowerCase().includes(q)
    )
  }, [queueRows, search])

  useEffect(() => {
    setPage(1)
  }, [activeTab, search, regionFilter, mergedFilter, pageSize])

  const activeList = activeTab === 'provinces34'
    ? filteredProvinces
    : activeTab === 'mappings63'
      ? filteredMappings
      : filteredQueue

  const pagedRows = useMemo(() => {
    const start = (page - 1) * pageSize
    return activeList.slice(start, start + pageSize)
  }, [activeList, page, pageSize])

  // Export registration (Excel .xlsx + PDF .pdf in global subbar)
  useVinaPageExport({
    title: 'Sáp nhập 34 Tỉnh/TP VN 2025 & Ánh xạ 63↔34',
    onExportExcel: () => {
      if (activeTab === 'mappings63') {
        return exportCurrentTable(
          'xlsx',
          'Bảng Ánh xạ 63 Tỉnh Cũ → 34 Tỉnh/TP 2025 (Bỏ Cấp Huyện)',
          ['Mã 63', 'Tỉnh cũ (63)', 'Quận/Huyện cũ (Bỏ)', 'Phường/Xã cũ', 'Mã 34', 'Tỉnh/TP 2025', 'Phường/Xã 2 cấp', 'Phân loại'],
          filteredMappings.map((m) => [
            m.oldProvinceCode63, m.oldProvinceName63, m.oldDistrictSample, m.oldWardSample,
            m.newProvinceCode34, m.newProvinceName34, m.newWard2TierSample, m.mappingType === 'Merged' ? 'Sáp nhập' : 'Giữ nguyên'
          ]),
          'AnhXa63Sang34'
        )
      }
      return exportCurrentTable(
        'xlsx',
        'Danh mục 34 Tỉnh/Thành phố Chuẩn 2025 (Dùng chung 40 App)',
        ['Mã 34', 'Tỉnh / TP chuẩn 2025', 'Loại hình', 'Miền', 'Sáp nhập từ (63 tỉnh)', 'Trung tâm HC', 'Vùng cước', 'Mã CQT TT78', 'Hiệu lực'],
        filteredProvinces.map((p) => [
          p.code34, p.name34, p.kind, p.region,
          (p.mergedFrom63 || []).join(' + '), p.adminCenter, p.logisticsZone, p.taxAuthorityCode, p.effectiveDate
        ]),
        'DanhMuc34Tinh2025'
      )
    },
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'DANH MỤC 34 TỈNH/THÀNH PHỐ CHUẨN 2025 — BỎ CẤP HUYỆN',
      ['Mã 34', 'Tỉnh / TP 2025', 'Miền', 'Sáp nhập từ (63 tỉnh)', 'Vùng cước', 'Mã CQT TT78', 'Hiệu lực'],
      filteredProvinces.map((p) => [
        p.code34, p.name34, p.region, (p.mergedFrom63 || []).join(' + '),
        p.logisticsZone, p.taxAuthorityCode, p.effectiveDate
      ])
    )
  }, [activeTab, filteredProvinces, filteredMappings])

  // KPI metrics
  const mergedProvCount = useMemo(() => provinces.filter((p) => p.isMerged).length, [provinces])
  const cityProvCount = useMemo(() => provinces.filter((p) => String(p.kind || '').includes('Trung ương')).length, [provinces])
  const migratedCountInQueue = useMemo(() => queueRows.filter((r) => r.status === 'migrated').length, [queueRows])

  const kpiItems = useMemo(() => [
    {
      key: 'all34',
      label: 'Tỉnh / TP chuẩn 2025',
      value: `${provinces.length || 34}`,
      delta: `${cityProvCount || 6} TP TW`,
      deltaType: 'up',
      subtext: 'Hiệu lực 01/07/2025 · 40 App',
      tone: 'brand',
      active: activeTab === 'provinces34' && mergedFilter === 'all' && !regionFilter
    },
    {
      key: 'merged23',
      label: 'Cụm Tỉnh Sáp nhập',
      value: `${mergedProvCount || 23}`,
      delta: '63 → 34',
      deltaType: 'up',
      subtext: `${provinces.length - mergedProvCount || 11} tỉnh giữ nguyên địa giới`,
      tone: 'info',
      active: activeTab === 'provinces34' && mergedFilter === 'merged'
    },
    {
      key: 'mappings63',
      label: 'Quy tắc Ánh xạ 2 cấp',
      value: `${mappings.length || 63}`,
      delta: '100% bỏ cấp Huyện',
      deltaType: 'up',
      subtext: 'Phường/Xã → Tỉnh/TP trực tiếp',
      tone: 'success',
      active: activeTab === 'mappings63'
    },
    {
      key: 'auditJobs',
      label: 'Lô Chuẩn hóa & Audit',
      value: `${jobs.length}`,
      delta: `${migratedCountInQueue}/${queueRows.length} lô hiện tại`,
      deltaType: migratedCountInQueue > 0 ? 'up' : 'neutral',
      subtext: 'Lưu vết bất biến Before/After',
      tone: 'warning',
      active: activeTab === 'batchQueue'
    }
  ], [provinces.length, cityProvCount, mergedProvCount, mappings.length, jobs.length, migratedCountInQueue, queueRows.length, activeTab, mergedFilter, regionFilter])

  const handleKpiSelect = (key) => {
    if (key === 'all34') {
      setActiveTab('provinces34')
      setRegionFilter('')
      setMergedFilter('all')
    } else if (key === 'merged23') {
      setActiveTab('provinces34')
      setRegionFilter('')
      setMergedFilter('merged')
    } else if (key === 'mappings63') {
      setActiveTab('mappings63')
      setMergedFilter('all')
    } else if (key === 'auditJobs') {
      setActiveTab('batchQueue')
    }
  }

  // Selection helpers for Batch Migration Queue (VinaFloatingBulkBar)
  const toggleRowSelect = (id) => {
    setSelectedIds((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]))
  }

  const selectAllQueue = () => {
    setSelectedIds(filteredQueue.map((r) => r.recordId))
  }

  const addConvertedToQueue = () => {
    const newId = `CONV-${String(queueRows.length + 1).padStart(3, '0')}`
    const row = {
      recordId: newId,
      entityName: `Địa chỉ chuyển đổi · ${convForm.oldProvince63}`,
      entityType: 'Khách hàng CRM',
      oldProvince63: convForm.oldProvince63,
      oldDistrict: convForm.oldDistrict,
      oldWard: convForm.oldWard,
      street: convForm.street,
      status: 'pending',
      migrated: null
    }
    setQueueRows((prev) => [row, ...prev])
    setSelectedIds((prev) => Array.from(new Set([newId, ...prev])))
    setActiveTab('batchQueue')
    setFlash({ ok: true, text: `Đã thêm ${newId} vào hàng đợi và chọn sẵn để chuẩn hóa hàng loạt.` })
  }

  const runBatchMigrateSelected = async () => {
    const targetRows = queueRows.filter((r) => selectedIds.includes(r.recordId))
    if (targetRows.length === 0) {
      setFlash({ warn: true, text: 'Hãy chọn ít nhất 1 địa chỉ trong Hàng đợi để chuẩn hóa hàng loạt.' })
      return
    }
    setBatchBusy(true)
    try {
      const res = await api.vn2025BatchMigrate({
        sourceApp: batchSourceApp,
        note: `Chuẩn hóa ${targetRows.length} bản ghi địa chỉ 3 cấp → 2 cấp (34 tỉnh/TP 2025)`,
        records: targetRows.map((r) => ({
          recordId: r.recordId,
          entityName: r.entityName,
          entityType: r.entityType,
          oldProvince63: r.oldProvince63,
          oldDistrict: r.oldDistrict,
          oldWard: r.oldWard,
          street: r.street
        }))
      })
      const job = res.data
      const byId = new Map((job.items || []).map((it) => [it.recordId, it]))
      setQueueRows((prev) =>
        prev.map((row) => {
          const hit = byId.get(row.recordId)
          if (!hit) return row
          return {
            ...row,
            status: hit.matched ? 'migrated' : 'unmatched',
            migrated: hit
          }
        })
      )
      setJobs((prev) => [job, ...prev])
      setAuditJob(job)
      setAuditOpen(true)
      setFlash({
        ok: true,
        text: `Đã chuẩn hóa lô ${job.jobCode}: ${job.convertedCount}/${job.totalCount} địa chỉ chuyển sang 2 cấp (bỏ ${job.districtDroppedCount} cấp quận/huyện) và ghi Audit Log bất biến.`
      })
    } catch (e) {
      setFlash({ ok: false, text: e.message || 'Chuẩn hóa hàng loạt thất bại.' })
    } finally {
      setBatchBusy(false)
    }
  }

  const openJobAudit = (job) => {
    if (!job) return
    setAuditJob(job)
    setAuditOpen(true)
  }

  const savedViewsDefault = useMemo(() => [
    { id: 'v_merged', name: '23 Tỉnh Sáp nhập 2025', filters: { regionFilter: '', mergedFilter: 'merged', activeTab: 'provinces34' }, count: mergedProvCount || 23, isPinned: true },
    { id: 'v_city', name: '6 TP Trung ương', filters: { regionFilter: '', mergedFilter: 'city', activeTab: 'provinces34' }, count: cityProvCount || 6, isPinned: true },
    { id: 'v_north', name: 'Miền Bắc', filters: { regionFilter: 'Bắc', mergedFilter: 'all', activeTab: 'provinces34' }, isPinned: false },
    { id: 'v_central', name: 'Miền Trung', filters: { regionFilter: 'Trung', mergedFilter: 'all', activeTab: 'provinces34' }, isPinned: false },
    { id: 'v_south', name: 'Miền Nam', filters: { regionFilter: 'Nam', mergedFilter: 'all', activeTab: 'provinces34' }, isPinned: false }
  ], [mergedProvCount, cityProvCount])

  const currentFilterState = useMemo(() => ({
    regionFilter,
    mergedFilter,
    activeTab,
    search
  }), [regionFilter, mergedFilter, activeTab, search])

  return (
    <div style={{ display: 'grid', gap: 14, minWidth: 0, maxWidth: '100%' }}>
      {/* Header giới thiệu chuẩn 34 Tỉnh/TP 2025 */}
      <div className="card" style={{ marginBottom: 0, padding: '16px 20px' }}>
        <div style={{ display: 'flex', flexWrap: 'wrap', justifyContent: 'space-between', alignItems: 'center', gap: 12 }}>
          <div style={{ minWidth: 0 }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
              <h1 style={{ margin: 0 }}>Bản đồ Hành chính Sáp nhập 34 Tỉnh/Thành phố VN 2025</h1>
              <span className="badge primary">Dual-Mapping 63 ↔ 34</span>
              <span className="badge success">2 Cấp · Bỏ Cấp Huyện</span>
            </div>
            <div className="muted" style={{ marginTop: 4 }}>
              Danh mục chuẩn 34 Tỉnh/TP hiệu lực <strong>01/07/2025</strong> dùng chung cho toàn hệ sinh thái 40 App · API chuẩn hóa địa chỉ 3 cấp → 2 cấp &amp; ghi nhật ký kiểm toán bất biến.
            </div>
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            {jobs.length > 0 && (
              <button type="button" className="btn ghost sm" onClick={() => openJobAudit(jobs[0])}>
                Xem Audit Diff mới nhất ({jobs[0].jobCode})
              </button>
            )}
            <button
              type="button"
              className="btn sm"
              onClick={() => {
                setActiveTab('batchQueue')
                if (selectedIds.length === 0) selectAllQueue()
              }}
            >
              Chuẩn hóa hàng loạt ({selectedIds.length})
            </button>
          </div>
        </div>
      </div>

      <Flash msg={flash} onDismiss={() => setFlash(null)} />

      {/* 1. VinaKpiStrip */}
      <VinaKpiStrip items={kpiItems} loading={loading} onSelect={handleKpiSelect} />

      {/* 2. Trình Chuyển đổi trực tiếp 63 Tỉnh (3 cấp) → 34 Tỉnh (2 cấp) */}
      <section className="card" style={{ marginBottom: 0 }}>
        <div className="card-header" style={{ marginBottom: 12 }}>
          <div>
            <h2 className="card-title">Chuyển đổi Địa chỉ 63 Tỉnh (3 cấp) → 34 Tỉnh (2 cấp)</h2>
            <div className="muted">Nhập địa chỉ cũ gồm Tỉnh (63) + Quận/Huyện + Phường/Xã — hệ thống tự động ánh xạ sang 34 Tỉnh/TP 2025 và lược bỏ sạch cấp Quận/Huyện.</div>
          </div>
          <span className="badge info">POST /api/v1/geo/vn2025/convert-address</span>
        </div>

        {/* Preset chips */}
        <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6, marginBottom: 12 }}>
          {QUICK_CONVERTER_PRESETS.map((pr) => (
            <button
              key={pr.label}
              type="button"
              className="btn xs ghost"
              onClick={() => {
                const next = {
                  oldProvince63: pr.oldProvince63,
                  oldDistrict: pr.oldDistrict,
                  oldWard: pr.oldWard,
                  street: pr.street
                }
                setConvForm(next)
                runConvert(next)
              }}
            >
              {pr.label}
            </button>
          ))}
        </div>

        <div className="split-grid" style={{ marginBottom: 0 }}>
          {/* Input form */}
          <form
            onSubmit={(e) => {
              e.preventDefault()
              runConvert()
            }}
            style={{ display: 'grid', gap: 10, alignContent: 'start' }}
          >
            <div className="form-grid" style={{ gridTemplateColumns: 'repeat(auto-fit, minmax(170px, 1fr))' }}>
              <div>
                <label htmlFor="vn34-old-prov">Tỉnh / TP cũ (63 tỉnh) *</label>
                <input
                  id="vn34-old-prov"
                  value={convForm.oldProvince63}
                  onChange={(e) => setConvForm((f) => ({ ...f, oldProvince63: e.target.value }))}
                  placeholder="Vd: Bình Dương, Hải Dương, Quảng Nam..."
                  required
                />
              </div>
              <div>
                <label htmlFor="vn34-old-dist">Quận / Huyện cũ (sẽ lược bỏ)</label>
                <input
                  id="vn34-old-dist"
                  value={convForm.oldDistrict}
                  onChange={(e) => setConvForm((f) => ({ ...f, oldDistrict: e.target.value }))}
                  placeholder="Vd: TP. Thủ Dầu Một, Huyện..."
                />
              </div>
              <div>
                <label htmlFor="vn34-old-ward">Phường / Xã / Thị trấn cũ</label>
                <input
                  id="vn34-old-ward"
                  value={convForm.oldWard}
                  onChange={(e) => setConvForm((f) => ({ ...f, oldWard: e.target.value }))}
                  placeholder="Vd: Phường Phú Cường..."
                />
              </div>
              <div>
                <label htmlFor="vn34-street">Số nhà / Đường phố</label>
                <input
                  id="vn34-street"
                  value={convForm.street}
                  onChange={(e) => setConvForm((f) => ({ ...f, street: e.target.value }))}
                  placeholder="Vd: 538 Đại lộ Bình Dương"
                />
              </div>
            </div>
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginTop: 4 }}>
              <button type="submit" className="btn sm" disabled={convBusy}>
                {convBusy ? 'Đang chuyển đổi...' : 'Chuyển đổi sang chuẩn 2 cấp 2025'}
              </button>
              <button type="button" className="btn ghost sm" onClick={addConvertedToQueue}>
                + Thêm vào Hàng đợi chuẩn hóa lô
              </button>
            </div>
          </form>

          {/* Live normalized output */}
          <div
            style={{
              background: '#f8fafc',
              border: '1px solid var(--border)',
              borderRadius: 12,
              padding: 14,
              display: 'grid',
              gap: 10,
              alignContent: 'start'
            }}
          >
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
              <strong style={{ fontSize: 13.5 }}>Kết quả Chuẩn hóa 2 Cấp (2025)</strong>
              {convResult && (
                <span className={`badge ${convResult.matched ? 'success' : 'danger'}`}>
                  {convResult.matched ? `Khớp ${convResult.confidencePct}%` : 'Chưa khớp'}
                </span>
              )}
            </div>

            {convResult ? (
              <>
                <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>
                  <span>Trước (3 cấp): </span>
                  <span>{[convResult.street, convResult.oldWard].filter(Boolean).join(', ')}</span>
                  {convResult.droppedDistrict && (
                    <>
                      <span>, </span>
                      <span style={{ textDecoration: 'line-through', color: '#dc2626', fontWeight: 600 }} title="Đã bỏ cấp Quận/Huyện">
                        {convResult.droppedDistrict}
                      </span>
                    </>
                  )}
                  <span>, {convResult.oldProvince63}</span>
                </div>

                <div
                  style={{
                    background: '#ecfdf5',
                    border: '1px solid #a7f3d0',
                    borderRadius: 9,
                    padding: '10px 12px'
                  }}
                >
                  <div style={{ fontSize: 11, fontWeight: 700, color: '#047857', textTransform: 'uppercase', letterSpacing: '0.03em' }}>
                    Địa chỉ chuẩn 2 cấp 2025 (Phường/Xã → Tỉnh/TP)
                  </div>
                  <div style={{ fontSize: 15, fontWeight: 800, color: '#0f172a', marginTop: 2 }}>
                    {convResult.normalizedAddress2Tier || '—'}
                  </div>
                </div>

                <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
                  <span className="badge primary">Tỉnh 34: {convResult.newProvince34} ({convResult.newProvinceCode34})</span>
                  <span className="badge info">Phường/Xã 2 cấp: {convResult.newWard2Tier}</span>
                  {convResult.districtDropped && <span className="badge warning">Đã bỏ cấp Huyện: {convResult.droppedDistrict}</span>}
                  {convResult.logisticsZone && <span className="badge secondary">Vùng cước: {convResult.logisticsZone}</span>}
                  {convResult.taxAuthorityCode && <span className="badge secondary mono">{convResult.taxAuthorityCode}</span>}
                </div>

                <div className="muted" style={{ fontSize: 12 }}>{convResult.mergedNote}</div>
              </>
            ) : (
              <div className="muted">Nhập thông tin địa chỉ cũ bên trái và bấm chuyển đổi để xem kết quả 2 cấp 2025.</div>
            )}
          </div>
        </div>
      </section>

      {/* 3. VinaSavedViewsBar */}
      <VinaSavedViewsBar
        appCode="minigeo"
        screenKey="vn34_merger"
        apiBaseUrl="/api/v1/saved-views"
        currentFilters={currentFilterState}
        defaultViews={savedViewsDefault}
        onApplyView={(filters) => {
          setRegionFilter(filters.regionFilter ?? '')
          setMergedFilter(filters.mergedFilter ?? 'all')
          if (filters.activeTab) setActiveTab(filters.activeTab)
          if (filters.search !== undefined) setSearch(filters.search)
        }}
        onResetFilters={() => {
          setRegionFilter('')
          setMergedFilter('all')
          setSearch('')
          setActiveTab('provinces34')
        }}
        allLabel="Tất cả 34 Tỉnh/TP"
        saveButtonLabel="Lưu phân khúc"
      />

      {/* 4. VinaListToolbar */}
      <VinaListToolbar
        searchValue={search}
        onSearchChange={setSearch}
        searchPlaceholder="Tìm theo mã 63/34, tên tỉnh cũ/mới, trung tâm HC, mã CQT TT78..."
        filters={
          activeTab === 'provinces34'
            ? [
                { key: 'all', label: 'Tất cả miền', active: !regionFilter, onClick: () => setRegionFilter('') },
                { key: 'Bắc', label: 'Miền Bắc', active: regionFilter === 'Bắc', onClick: () => setRegionFilter('Bắc') },
                { key: 'Trung', label: 'Miền Trung', active: regionFilter === 'Trung', onClick: () => setRegionFilter('Trung') },
                { key: 'Nam', label: 'Miền Nam', active: regionFilter === 'Nam', onClick: () => setRegionFilter('Nam') },
                {
                  key: 'mergedOnly',
                  label: 'Chỉ tỉnh sáp nhập',
                  count: mergedProvCount,
                  active: mergedFilter === 'merged',
                  onClick: () => setMergedFilter((cur) => (cur === 'merged' ? 'all' : 'merged'))
                }
              ]
            : activeTab === 'mappings63'
              ? [
                  { key: 'all', label: 'Tất cả 63 quy tắc', active: mergedFilter === 'all', onClick: () => setMergedFilter('all') },
                  { key: 'merged', label: 'Nhóm sáp nhập', active: mergedFilter === 'merged', onClick: () => setMergedFilter('merged') },
                  { key: 'retained', label: 'Giữ nguyên tỉnh (bỏ huyện)', active: mergedFilter === 'retained', onClick: () => setMergedFilter('retained') }
                ]
              : [
                  {
                    key: 'selectAll',
                    label: `Chọn tất cả (${filteredQueue.length})`,
                    active: selectedIds.length === filteredQueue.length && filteredQueue.length > 0,
                    onClick: selectAllQueue
                  }
                ]
        }
        viewMode={activeTab}
        viewModes={[
          { key: 'provinces34', label: `34 Tỉnh/TP (${filteredProvinces.length})` },
          { key: 'mappings63', label: `Ánh xạ 63↔34 (${filteredMappings.length})` },
          { key: 'batchQueue', label: `Chuẩn hóa lô (${queueRows.length})` }
        ]}
        onViewModeChange={setActiveTab}
        primaryAction={{
          label: 'Chuẩn hóa hàng loạt',
          onClick: () => {
            if (activeTab !== 'batchQueue') {
              setActiveTab('batchQueue')
              if (selectedIds.length === 0) selectAllQueue()
            } else {
              runBatchMigrateSelected()
            }
          }
        }}
      />

      {/* 5. Main Data Panel */}
      <section className="card" style={{ marginBottom: 0 }}>
        {loading ? (
          <VinaSkeletonTable rows={8} columns={6} />
        ) : activeTab === 'provinces34' ? (
          filteredProvinces.length === 0 ? (
            <VinaEmptyState
              title="Không tìm thấy tỉnh/thành phố phù hợp"
              description="Thử xóa từ khóa hoặc đặt lại bộ lọc miền địa lý."
              action={{
                label: 'Đặt lại bộ lọc',
                onClick: () => {
                  setSearch('')
                  setRegionFilter('')
                  setMergedFilter('all')
                }
              }}
            />
          ) : (
            <>
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Mã 34</th>
                      <th>Tỉnh / TP chuẩn 2025</th>
                      <th>Loại hình</th>
                      <th>Miền</th>
                      <th>Sáp nhập từ (63 tỉnh cũ)</th>
                      <th>Trung tâm HC</th>
                      <th>Tọa độ (Lat, Lng)</th>
                      <th>Vùng cước</th>
                      <th>Mã CQT TT78</th>
                      <th>Hiệu lực</th>
                    </tr>
                  </thead>
                  <tbody>
                    {pagedRows.map((p) => (
                      <tr key={p.code34}>
                        <td className="mono"><strong>{p.code34}</strong></td>
                        <td>
                          <strong>{p.name34}</strong>
                          <div className="muted" style={{ fontSize: 11.5 }}>
                            {p.areaKm2?.toLocaleString('vi-VN')} km² · {p.population?.toLocaleString('vi-VN')} dân
                          </div>
                        </td>
                        <td>
                          <span className={`badge ${String(p.kind).includes('Trung ương') ? 'primary' : 'secondary'}`}>
                            {p.kind}
                          </span>
                        </td>
                        <td>{p.region}</td>
                        <td>
                          {p.isMerged ? (
                            <div style={{ display: 'flex', flexWrap: 'wrap', gap: 4 }}>
                              {(p.mergedFrom63 || []).map((oldName) => (
                                <span key={oldName} className="badge info">{oldName}</span>
                              ))}
                            </div>
                          ) : (
                            <span className="muted">Giữ nguyên địa giới ({(p.mergedFrom63 || []).join(', ')})</span>
                          )}
                        </td>
                        <td>{p.adminCenter}</td>
                        <td className="mono" style={{ fontSize: 12 }}>
                          {Number(p.centerLat).toFixed(4)}, {Number(p.centerLng).toFixed(4)}
                        </td>
                        <td><span className="badge secondary mono">{p.logisticsZone}</span></td>
                        <td className="mono">{p.taxAuthorityCode}</td>
                        <td className="mono">{p.effectiveDate}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <Pagination
                page={page}
                pageSize={pageSize}
                total={filteredProvinces.length}
                onPageChange={setPage}
                onPageSizeChange={setPageSize}
              />
            </>
          )
        ) : activeTab === 'mappings63' ? (
          filteredMappings.length === 0 ? (
            <VinaEmptyState
              title="Không có quy tắc ánh xạ 63↔34 phù hợp"
              description="Thử nhập tên tỉnh cũ như Bình Dương, Hải Dương, Quảng Nam, Bắc Giang..."
              action={{ label: 'Hiển thị tất cả 63 quy tắc', onClick: () => { setSearch(''); setMergedFilter('all') } }}
            />
          ) : (
            <>
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Mã 63</th>
                      <th>Tỉnh cũ (3 cấp)</th>
                      <th>Quận/Huyện cũ (Bỏ cấp)</th>
                      <th>Phường/Xã cũ</th>
                      <th>Mã 34</th>
                      <th>Tỉnh/TP 2025 (2 cấp)</th>
                      <th>Phường/Xã chuẩn 2 cấp</th>
                      <th>Phân loại</th>
                      <th>Thao tác</th>
                    </tr>
                  </thead>
                  <tbody>
                    {pagedRows.map((m) => (
                      <tr key={m.id}>
                        <td className="mono">{m.oldProvinceCode63}</td>
                        <td><strong>{m.oldProvinceName63}</strong></td>
                        <td>
                          <span style={{ textDecoration: 'line-through', color: '#dc2626' }}>{m.oldDistrictSample}</span>
                        </td>
                        <td>{m.oldWardSample}</td>
                        <td className="mono"><strong>{m.newProvinceCode34}</strong></td>
                        <td><strong>{m.newProvinceName34}</strong></td>
                        <td><span className="badge success">{m.newWard2TierSample}</span></td>
                        <td>
                          <span className={`badge ${m.mappingType === 'Merged' ? 'warning' : 'secondary'}`}>
                            {m.mappingType === 'Merged' ? 'Sáp nhập 2025' : 'Giữ nguyên tỉnh'}
                          </span>
                        </td>
                        <td>
                          <button
                            type="button"
                            className="btn xs ghost"
                            onClick={() => {
                              const next = {
                                oldProvince63: m.oldProvinceName63,
                                oldDistrict: m.oldDistrictSample,
                                oldWard: m.oldWardSample,
                                street: 'Số 10 Trung Tâm'
                              }
                              setConvForm(next)
                              runConvert(next)
                              window.scrollTo({ top: 0, behavior: 'smooth' })
                            }}
                          >
                            Thử chuyển đổi
                          </button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <Pagination
                page={page}
                pageSize={pageSize}
                total={filteredMappings.length}
                onPageChange={setPage}
                onPageSizeChange={setPageSize}
              />
            </>
          )
        ) : (
          /* Tab 3: Hàng đợi Chuẩn hóa Hàng loạt & Lịch sử Audit Jobs */
          <div style={{ display: 'grid', gap: 16 }}>
            <div style={{ display: 'flex', flexWrap: 'wrap', justifyContent: 'space-between', alignItems: 'center', gap: 10 }}>
              <div>
                <h2 className="card-title" style={{ margin: 0 }}>Hàng đợi Chuẩn hóa Địa chỉ Hàng loạt (Khách hàng · Đại lý · Hóa đơn TT78)</h2>
                <div className="muted">Tick chọn các dòng địa chỉ cũ (3 cấp) để kích hoạt thanh nổi <strong>Chuẩn hóa hàng loạt địa chỉ</strong> và xem nhật ký Audit Diff chi tiết.</div>
              </div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                <label htmlFor="vn34-src-app" style={{ margin: 0, whiteSpace: 'nowrap' }}>Ứng dụng nguồn:</label>
                <select
                  id="vn34-src-app"
                  value={batchSourceApp}
                  onChange={(e) => setBatchSourceApp(e.target.value)}
                  style={{ width: 'auto', minWidth: 190 }}
                >
                  <option value="MiniGeo · Đồng bộ 40 App">MiniGeo · Đồng bộ 40 App</option>
                  <option value="MiniCRM · Khách hàng">MiniCRM · Khách hàng</option>
                  <option value="MiniDMS · Đại lý 3S">MiniDMS · Đại lý 3S</option>
                  <option value="QinvoiceLite · Hóa đơn TT78">QinvoiceLite · Hóa đơn TT78</option>
                  <option value="DropshipOpsVN · Vận đơn">DropshipOpsVN · Vận đơn</option>
                </select>
              </div>
            </div>

            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th style={{ width: 38 }}>
                      <input
                        type="checkbox"
                        aria-label="Chọn tất cả bản ghi"
                        checked={filteredQueue.length > 0 && selectedIds.length === filteredQueue.length}
                        onChange={(e) => (e.target.checked ? selectAllQueue() : setSelectedIds([]))}
                      />
                    </th>
                    <th>Mã bản ghi</th>
                    <th>Đối tượng</th>
                    <th>Địa chỉ cũ (63 tỉnh · 3 cấp)</th>
                    <th>Địa chỉ sau chuẩn hóa (34 tỉnh · 2 cấp)</th>
                    <th>Trạng thái</th>
                  </tr>
                </thead>
                <tbody>
                  {pagedRows.map((row) => {
                    const checked = selectedIds.includes(row.recordId)
                    return (
                      <tr key={row.recordId}>
                        <td>
                          <input
                            type="checkbox"
                            aria-label={`Chọn ${row.recordId}`}
                            checked={checked}
                            onChange={() => toggleRowSelect(row.recordId)}
                          />
                        </td>
                        <td className="mono"><strong>{row.recordId}</strong></td>
                        <td>
                          <strong>{row.entityName}</strong>
                          <div><span className="badge secondary">{row.entityType}</span></div>
                        </td>
                        <td>
                          <div>{[row.street, row.oldWard].filter(Boolean).join(', ')}</div>
                          <div className="muted" style={{ fontSize: 12 }}>
                            <span style={{ color: '#dc2626' }}>{row.oldDistrict}</span> · <strong>{row.oldProvince63}</strong>
                          </div>
                        </td>
                        <td>
                          {row.migrated ? (
                            <div>
                              <strong style={{ color: '#047857' }}>{row.migrated.afterAddress2Tier}</strong>
                              <div className="muted" style={{ fontSize: 11.5 }}>
                                CQT: <span className="mono">{row.migrated.taxAuthorityCode}</span> · Vùng: <span className="mono">{row.migrated.logisticsZone}</span> · Khớp {row.migrated.confidencePct}%
                              </div>
                            </div>
                          ) : (
                            <span className="muted">Chờ chuẩn hóa hàng loạt...</span>
                          )}
                        </td>
                        <td>
                          {row.status === 'migrated' ? (
                            <span className="badge success">Đã chuẩn hóa 2 cấp</span>
                          ) : row.status === 'unmatched' ? (
                            <span className="badge danger">Cần rà soát</span>
                          ) : (
                            <span className="badge warning">Chờ chuyển đổi</span>
                          )}
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>

            <Pagination
              page={page}
              pageSize={pageSize}
              total={filteredQueue.length}
              onPageChange={setPage}
              onPageSizeChange={setPageSize}
            />

            {/* Lịch sử các lô chuẩn hóa đã ghi bất biến trong DB */}
            <div>
              <h2 className="card-title" style={{ marginBottom: 8 }}>Lịch sử Lô Chuẩn hóa Địa chỉ (VnAddressMigrationJobs · Bất biến)</h2>
              {jobs.length === 0 ? (
                <div className="muted" style={{ padding: '12px 0' }}>
                  Chưa có lô chuẩn hóa nào được ghi nhận. Chọn bản ghi phía trên và bấm <strong>Chuẩn hóa hàng loạt địa chỉ</strong> để tạo lô đầu tiên.
                </div>
              ) : (
                <div className="table-wrap">
                  <table>
                    <thead>
                      <tr>
                        <th>Mã lô</th>
                        <th>Ứng dụng nguồn</th>
                        <th>Người thực hiện</th>
                        <th>Kết quả (2 cấp)</th>
                        <th>Bỏ cấp Huyện</th>
                        <th>Thời gian (UTC)</th>
                        <th>Kiểm toán Diff</th>
                      </tr>
                    </thead>
                    <tbody>
                      {jobs.map((job) => (
                        <tr key={job.id}>
                          <td className="mono"><strong>{job.jobCode}</strong></td>
                          <td>{job.sourceApp}</td>
                          <td>{job.actor} <span className="muted">({job.actorRole})</span></td>
                          <td><span className="badge success">{job.convertedCount}/{job.totalCount}</span></td>
                          <td><span className="badge info">{job.districtDroppedCount} bản ghi</span></td>
                          <td className="mono" style={{ fontSize: 12 }}>{new Date(job.createdAtUtc).toLocaleString('vi-VN')}</td>
                          <td>
                            <button type="button" className="btn xs ghost" onClick={() => openJobAudit(job)}>
                              Mở Audit Diff
                            </button>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </div>
          </div>
        )}
      </section>

      {/* 6. VinaFloatingBulkBar */}
      <VinaFloatingBulkBar
        selectedCount={selectedIds.length}
        totalCount={queueRows.length}
        unitLabel="địa chỉ cũ (3 cấp)"
        onSelectAll={selectAllQueue}
        onClearSelection={() => setSelectedIds([])}
        actions={[
          {
            key: 'migrate',
            label: 'Chuẩn hóa hàng loạt địa chỉ',
            variant: 'primary',
            loading: batchBusy,
            loadingLabel: 'Đang chuẩn hóa 63→34...',
            onClick: runBatchMigrateSelected
          },
          ...(jobs.length > 0
            ? [{
                key: 'diff',
                label: 'Xem Audit Diff gần nhất',
                onClick: () => openJobAudit(jobs[0])
              }]
            : [])
        ]}
      />

      {/* 7. VinaAuditDiffDrawer */}
      <VinaAuditDiffDrawer
        open={auditOpen}
        onClose={() => setAuditOpen(false)}
        title={auditJob ? `Nhật ký Chuẩn hóa Lô ${auditJob.jobCode}` : 'Nhật ký Chuẩn hóa Địa chỉ 2025'}
        subtitle={auditJob ? `${auditJob.sourceApp} · ${auditJob.convertedCount}/${auditJob.totalCount} địa chỉ chuyển sang 2 cấp (bỏ ${auditJob.districtDroppedCount} cấp huyện)` : ''}
        entries={buildAuditEntriesForJob(auditJob)}
        fieldLabels={AUDIT_FIELD_LABELS}
        initialChangedOnly={true}
      />
    </div>
  )
}
