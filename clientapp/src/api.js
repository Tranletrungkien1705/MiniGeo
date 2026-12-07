const base = '/api/v1'
async function req(path, opts = {}) {
  const res = await fetch(base + path, {
    headers: { 'Content-Type': 'application/json' },
    credentials: 'same-origin',
    ...opts,
    body: opts.body ? JSON.stringify(opts.body) : undefined
  })
  const text = await res.text()
  const data = text ? JSON.parse(text) : null
  if (!res.ok) throw new Error(data?.error || `Lỗi ${res.status}`)
  return { data, cache: res.headers.get('X-Cache') }
}

export const api = {
  dashboard: () => req('/dashboard'),
  provinces: (region) => req(`/provinces${region ? `?region=${encodeURIComponent(region)}` : ''}`),
  province: (code) => req(`/provinces/${encodeURIComponent(code)}`),
  boundary: (code) => req(`/provinces/${encodeURIComponent(code)}/boundary`),
  hierarchy: () => req('/hierarchy'),
  autocomplete: (q, limit = 12) => req(`/autocomplete?q=${encodeURIComponent(q)}&limit=${limit}`),
  distance: (from, to) => req(`/distance?from=${encodeURIComponent(from)}&to=${encodeURIComponent(to)}`),
  lookup: (address) => req('/lookup', { method: 'POST', body: { address } }),
  search: (q) => req(`/search?q=${encodeURIComponent(q)}`),
  convert: (old) => req(`/convert?old=${encodeURIComponent(old)}`),
  exportExcelUrl: (region) => `${base}/export/geo.xlsx${region ? `?region=${encodeURIComponent(region)}` : ''}`,
  exportPdfUrl: (region) => `${base}/export/geo.pdf${region ? `?region=${encodeURIComponent(region)}` : ''}`
}
export const REGIONS = ['Bắc', 'Trung', 'Nam']
