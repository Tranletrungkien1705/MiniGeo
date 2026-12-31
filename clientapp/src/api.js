const base = '/api/v1'

async function req(path, opts = {}) {
  const isRoot = path.startsWith('/api/')
  const url = isRoot ? path : base + path
  const res = await fetch(url, {
    headers: { 'Content-Type': 'application/json', ...(opts.headers || {}) },
    credentials: 'same-origin',
    ...opts,
    body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined
  })
  const text = await res.text()
  let data = null
  if (text) {
    try {
      data = JSON.parse(text)
    } catch {
      data = { raw: text }
    }
  }
  if (!res.ok) {
    throw new Error(data?.error || data?.title || `Lỗi máy chủ (${res.status})`)
  }
  return { data, cache: res.headers.get('X-Cache') }
}

function qs(params) {
  const sp = new URLSearchParams()
  Object.entries(params || {}).forEach(([k, v]) => {
    if (v !== undefined && v !== null && String(v).trim() !== '') sp.set(k, String(v))
  })
  const str = sp.toString()
  return str ? `?${str}` : ''
}

export const api = {
  seedStatus: () => req('/api/seed-status'),
  dashboard: () => req('/dashboard'),
  provinces: (region) => req(`/provinces${qs({ region })}`),
  province: (code) => req(`/provinces/${encodeURIComponent(code)}`),
  boundary: (code) => req(`/provinces/${encodeURIComponent(code)}/boundary`),
  wards: (params) => req(`/wards${qs(params)}`),
  hierarchy: () => req('/hierarchy'),
  autocomplete: (q, limit = 12) => req(`/autocomplete${qs({ q, limit })}`, { cache: 'no-store' }),
  distance: (from, to, opts = {}) => req(`/distance${qs({ from, to })}`, { cache: 'no-store', ...(opts.signal ? { signal: opts.signal } : {}) }),
  lookup: (address) => req('/lookup', { method: 'POST', body: { address } }),
  lookupBatch: (addresses) => req('/lookup/batch', { method: 'POST', body: { addresses } }),
  search: (q) => req(`/search${qs({ q })}`, { cache: 'no-store' }),
  convert: (old) => req(`/convert${qs({ old })}`),
  resolveOldToNew: (q) => req(`/resolver/old-to-new${qs({ q })}`),
  resolveNewToOld: (code) => req(`/resolver/new-to-old/${encodeURIComponent(code)}`),

  // BorderGatePort CRUD & State
  borderGates: (params) => req(`/border-gates${qs(params)}`),
  createBorderGate: (body) => req('/border-gates', { method: 'POST', body }),
  updateBorderGate: (code, body) => req(`/border-gates/${encodeURIComponent(code)}`, { method: 'PUT', body }),
  toggleBorderGateState: (code, body) => req(`/border-gates/${encodeURIComponent(code)}/state`, { method: 'POST', body }),
  deleteBorderGate: (code) => req(`/border-gates/${encodeURIComponent(code)}`, { method: 'DELETE' }),

  // FreightRateZone CRUD
  freightZones: (params) => req(`/freight-zones${qs(params)}`),
  createFreightZone: (body) => req('/freight-zones', { method: 'POST', body }),
  updateFreightZone: (zoneCode, body) => req(`/freight-zones/${encodeURIComponent(zoneCode)}`, { method: 'PUT', body }),
  deleteFreightZone: (zoneCode) => req(`/freight-zones/${encodeURIComponent(zoneCode)}`, { method: 'DELETE' }),

  // LeadTimeMatrix CRUD
  leadTimes: (params) => req(`/lead-times${qs(params)}`),
  createLeadTime: (body) => req('/lead-times', { method: 'POST', body }),
  updateLeadTime: (id, body) => req(`/lead-times/${id}`, { method: 'PUT', body }),
  deleteLeadTime: (id) => req(`/lead-times/${id}`, { method: 'DELETE' }),

  // Freight Cost & Lead-Time Estimator
  estimateFreight: (body) => req('/logistics/estimate', { method: 'POST', body }),

  // Dealer Locator & Geo-Fencing
  dealers: (params) => req(`/dealer-locator/dealers${qs(params)}`),
  nearestDealers: (params) => req(`/dealer-locator/nearest${qs(params)}`),
  createDealer: (body) => req('/dealer-locator/dealers', { method: 'POST', body }),
  updateDealer: (id, body) => req(`/dealer-locator/dealers/${id}`, { method: 'PUT', body }),
  deleteDealer: (id) => req(`/dealer-locator/dealers/${id}`, { method: 'DELETE' }),
  dealerInquiries: (params) => req(`/dealer-locator/inquiries${qs(params)}`),
  createDealerInquiry: (body) => req('/dealer-locator/inquiries', { method: 'POST', body }),

  // VN 2025 · 34 Provinces Merger & 63<->34 Dual-Mapping Studio (Shared 40-App API)
  vn2025Provinces34: (params) => req(`/geo/vn2025/provinces34${qs(params)}`),
  vn2025Mappings: (params) => req(`/geo/vn2025/mappings${qs(params)}`),
  vn2025ConvertAddress: (body) => req('/geo/vn2025/convert-address', { method: 'POST', body }),
  vn2025BatchMigrate: (body) => req('/geo/vn2025/batch-migrate', { method: 'POST', body }),
  vn2025MigrationJobs: (limit = 25) => req(`/geo/vn2025/migration-jobs${qs({ limit })}`),

  // Exports
  exportExcelUrl: (region) => `${base}/export/geo.xlsx${qs({ region })}`,
  exportPdfUrl: (region) => `${base}/export/geo.pdf${qs({ region })}`,
  exportLogisticsExcelUrl: () => `${base}/export/logistics-matrix.xlsx`,
  exportLogisticsPdfUrl: () => `${base}/export/logistics-matrix.pdf`,
  exportEstimateExcelUrl: (params) => `${base}/export/estimate-quote.xlsx${qs(params)}`,
  exportEstimatePdfUrl: (params) => `${base}/export/estimate-quote.pdf${qs(params)}`,
  exportDealersExcelUrl: (params) => `${base}/export/dealers.xlsx${qs(params)}`,
  exportDealersPdfUrl: (params) => `${base}/export/dealers.pdf${qs(params)}`
}

export async function downloadExport(url, fallbackName, opts = {}) {
  const headers = opts.body !== undefined ? { 'Content-Type': 'application/json' } : {}
  const res = await fetch(url, {
    method: opts.method || 'GET',
    credentials: 'same-origin',
    headers,
    body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined
  })
  if (!res.ok) throw new Error(`Xuất tệp thất bại (HTTP ${res.status})`)
  const blob = await res.blob()
  const blobUrl = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = blobUrl
  a.download = fallbackName
  document.body.appendChild(a)
  a.click()
  a.remove()
  setTimeout(() => URL.revokeObjectURL(blobUrl), 1500)
}

export function exportCurrentTable(kind, title, columns, rows, sheetName) {
  const url = kind === 'xlsx' ? `${base}/export/table.xlsx` : `${base}/export/table.pdf`
  const slug = String(title || 'minigeo-export')
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd')
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/(^-|-$)/g, '')
  return downloadExport(url, `${slug || 'minigeo-export'}.${kind}`, {
    method: 'POST',
    body: { title, columns, rows, sheetName }
  })
}

export const REGIONS = ['Bắc', 'Trung', 'Nam']
export const GATE_STATES = ['NormalOpen', 'PeakQueue', 'Congested', 'CustomsHold', 'EmergencyClosed']
export const GATE_TYPES = ['Biên giới bộ', 'Cảng biển', 'Kho trung chuyển', 'Hàng không']
export const SERVICE_LEVELS = ['Standard', 'Express', 'Cold']
