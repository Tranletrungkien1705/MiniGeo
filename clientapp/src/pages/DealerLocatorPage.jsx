import React, { useEffect, useMemo, useState } from 'react'
import { api, downloadExport, exportCurrentTable } from '../api'
import { Icon, Modal, Pagination } from '../components/EnterprisePrimitives'
import { useVinaPageExport } from '../vinacore-ui'

const LAT_MIN = 8.2
const LAT_MAX = 23.6
const LNG_MIN = 102.0
const LNG_MAX = 109.8
const MAP_W = 460
const MAP_H = 620

function projectLatLng(lat, lng) {
  const x = 36 + ((Number(lng) - LNG_MIN) / (LNG_MAX - LNG_MIN)) * (MAP_W - 72)
  const y = 32 + ((LAT_MAX - Number(lat)) / (LAT_MAX - LAT_MIN)) * (MAP_H - 64)
  return { x: Math.max(16, Math.min(MAP_W - 16, x)), y: Math.max(16, Math.min(MAP_H - 16, y)) }
}

const PRESET_ORIGINS = [
  { label: 'Hà Nội (Hoàn Kiếm)', lat: 21.0285, lng: 105.8542, code: '01' },
  { label: 'TP.HCM (Quận 1)', lat: 10.7769, lng: 106.7009, code: '79' },
  { label: 'Đà Nẵng (Hải Châu)', lat: 16.0544, lng: 108.2022, code: '48' },
  { label: 'Hải Phòng (Hồng Bàng)', lat: 20.8449, lng: 106.6881, code: '31' },
  { label: 'Cần Thơ (Ninh Kiều)', lat: 10.0452, lng: 105.7469, code: '92' },
  { label: 'Buôn Ma Thuột', lat: 12.6662, lng: 108.0378, code: '66' },
  { label: 'Nha Trang', lat: 12.2388, lng: 109.1967, code: '56' }
]

// Đường nét khái quát lãnh thổ Việt Nam trên khung tọa độ 102.0..109.8 E, 8.2..23.6 N
const VN_SILHOUETTE_PTS = [
  [22.6, 103.5], [23.4, 105.3], [22.9, 106.7], [21.5, 108.0],
  [20.8, 106.8], [19.8, 105.9], [18.7, 105.8], [17.0, 107.1],
  [16.0, 108.3], [15.1, 108.9], [13.8, 109.2], [12.2, 109.2],
  [10.9, 108.1], [10.3, 107.1], [9.2, 105.8], [8.6, 104.9],
  [9.9, 105.0], [10.6, 105.0], [11.3, 106.0], [12.0, 107.6],
  [14.2, 107.6], [16.5, 106.6], [18.4, 105.2], [20.4, 104.5],
  [21.4, 103.0], [22.6, 103.5]
]

export function DealerLocatorPage() {
  const [tab, setTab] = useState('dealers') // dealers | inquiries
  const [provinces, setProvinces] = useState([])
  const [allPins, setAllPins] = useState([])
  const [listData, setListData] = useState({ items: [], total: 0, page: 1, pageSize: 15, totalPages: 1 })
  const [inqData, setInqData] = useState({ items: [], total: 0, page: 1, pageSize: 15, totalPages: 1 })
  const [nearestRes, setNearestRes] = useState(null)

  const [q, setQ] = useState('')
  const [provinceFilter, setProvinceFilter] = useState('')
  const [tierFilter, setTierFilter] = useState('')
  const [serviceFilter, setServiceFilter] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)

  const [originLat, setOriginLat] = useState(21.0285)
  const [originLng, setOriginLng] = useState(105.8542)
  const [maxKm, setMaxKm] = useState('')
  const [selectedDealer, setSelectedDealer] = useState(null)

  const [dealerModal, setDealerModal] = useState(null) // null | { mode: 'create'|'edit', form }
  const [inqModal, setInqModal] = useState(false)
  const [inqForm, setInqForm] = useState({ customerName: '', customerPhone: '', productOrVehicle: 'Hyundai Santa Fe 2026', serviceType: 'TestDrive', dealerId: '', note: '' })
  const [flash, setFlash] = useState(null)

  const loadMetaAndPins = async () => {
    try {
      const [pr, pins] = await Promise.all([
        api.provinces(),
        api.dealers({ page: 1, pageSize: 50 })
      ])
      setProvinces(pr.data || [])
      const items = pins.data?.items || []
      setAllPins(items)
      if (!selectedDealer && items[0]) setSelectedDealer(items[0])
    } catch (e) { setFlash({ ok: false, text: e.message }) }
  }

  const loadList = async (p = page, ps = pageSize) => {
    try {
      const r = await api.dealers({
        q: q || undefined,
        provinceCode: provinceFilter || undefined,
        tier: tierFilter || undefined,
        service: serviceFilter || undefined,
        page: p,
        pageSize: ps
      })
      setListData(r.data)
    } catch (e) { setFlash({ ok: false, text: e.message }) }
  }

  const loadInquiries = async (p = page, ps = pageSize) => {
    try {
      const r = await api.dealerInquiries({ q: q || undefined, page: p, pageSize: ps })
      setInqData(r.data)
    } catch (e) { setFlash({ ok: false, text: e.message }) }
  }

  const runNearestSearch = async (latVal = originLat, lngVal = originLng) => {
    try {
      const r = await api.nearestDealers({
        lat: latVal,
        lng: lngVal,
        tier: tierFilter || undefined,
        service: serviceFilter || undefined,
        maxDistanceKm: maxKm || undefined,
        limit: 15
      })
      setNearestRes(r.data)
      if (r.data?.items?.[0]?.dealer) setSelectedDealer(r.data.items[0].dealer)
    } catch (e) { setFlash({ ok: false, text: e.message }) }
  }

  useEffect(() => {
    loadMetaAndPins()
    runNearestSearch(21.0285, 105.8542)
  }, [])

  useEffect(() => {
    if (tab === 'dealers') loadList(page, pageSize)
    else loadInquiries(page, pageSize)
  }, [tab, page, pageSize, q, provinceFilter, tierFilter, serviceFilter])

  const distanceByCode = useMemo(() => {
    const map = {}
    for (const item of nearestRes?.items || []) {
      map[item.dealer.code] = { distanceKm: item.distanceKm, withinGeoFence: item.withinGeoFence }
    }
    return map
  }, [nearestRes])

  const silhouettePath = useMemo(() => {
    return VN_SILHOUETTE_PTS.map(([lat, lng], idx) => {
      const { x, y } = projectLatLng(lat, lng)
      return `${idx === 0 ? 'M' : 'L'}${x.toFixed(1)},${y.toFixed(1)}`
    }).join(' ') + ' Z'
  }, [])

  const openCreateModal = () => {
    setDealerModal({
      mode: 'create',
      form: {
        code: '', name: '', dealerTier: '3S', brand: 'Hyundai',
        provinceCode: '01', districtOrWard: '', address: '',
        latitude: 21.0285, longitude: 105.8542,
        services: 'Sales, Service, SpareParts', operatingHours: '08:00 - 18:00',
        hotline: '1900-636-099', email: '', geoFenceRadiusKm: 15, flagActive: true
      }
    })
  }

  const openEditModal = (d) => {
    setDealerModal({
      mode: 'edit',
      id: d.id,
      form: { ...d }
    })
  }

  const saveDealer = async () => {
    try {
      const f = dealerModal.form
      const payload = {
        ...f,
        latitude: Number(f.latitude),
        longitude: Number(f.longitude),
        geoFenceRadiusKm: Number(f.geoFenceRadiusKm || 15)
      }
      if (dealerModal.mode === 'create') await api.createDealer(payload)
      else await api.updateDealer(dealerModal.id, payload)
      setDealerModal(null)
      setFlash({ ok: true, text: dealerModal.mode === 'create' ? 'Đã thêm đại lý mới.' : 'Đã cập nhật thông tin đại lý.' })
      loadMetaAndPins()
      loadList()
      runNearestSearch()
    } catch (e) { setFlash({ ok: false, text: e.message }) }
  }

  const removeDealer = async (d) => {
    try {
      await api.deleteDealer(d.id)
      setFlash({ ok: true, text: `Đã xóa đại lý ${d.code}.` })
      loadMetaAndPins()
      loadList()
      runNearestSearch()
    } catch (e) { setFlash({ ok: false, text: e.message }) }
  }

  const submitInquiry = async () => {
    try {
      const r = await api.createDealerInquiry({
        ...inqForm,
        dealerId: inqForm.dealerId ? Number(inqForm.dealerId) : null,
        latitude: Number(originLat),
        longitude: Number(originLng)
      })
      setInqModal(false)
      setInqForm({ customerName: '', customerPhone: '', productOrVehicle: 'Hyundai Santa Fe 2026', serviceType: 'TestDrive', dealerId: '', note: '' })
      setFlash({ ok: true, text: `Đã ghi nhận yêu cầu ${r.data.inquiry?.requestCode} — khớp đại lý ${r.data.inquiry?.dealerCode} (${r.data.inquiry?.distanceKm} km).` })
      loadInquiries()
    } catch (e) { setFlash({ ok: false, text: e.message }) }
  }

  const originPt = projectLatLng(originLat, originLng)
  const topNearest = nearestRes?.items?.[0]

  useVinaPageExport({
    title: tab === 'inquiries' ? 'Yêu cầu Đặt lịch & Điều phối Đại lý' : 'Mạng lưới Đại lý 3S/1S & Geo-Fencing',
    onExportExcel: () => tab === 'inquiries'
      ? exportCurrentTable(
          'xlsx',
          'Yêu cầu Đặt lịch và Điều phối Đại lý',
          ['Mã YC', 'Khách hàng', 'SĐT', 'Dòng xe / Sản phẩm', 'Loại DV', 'Đại lý điều phối', 'Cự ly (km)', 'Trạng thái'],
          (inqData.items || []).map(i => [i.requestCode, i.customerName, i.customerPhone, i.productOrVehicle, i.serviceType, i.dealerCode, i.distanceKm, i.status]),
          'YeuCauDaiLy'
        )
      : downloadExport(api.exportDealersExcelUrl({ provinceCode: provinceFilter, tier: tierFilter }), 'MiniGeo-DaiLy3S.xlsx'),
    onExportPdf: () => tab === 'inquiries'
      ? exportCurrentTable(
          'pdf',
          'YÊU CẦU ĐẶT LỊCH & ĐIỀU PHỐI ĐẠI LÝ',
          ['Mã YC', 'Khách hàng', 'SĐT', 'Dòng xe', 'Loại DV', 'Đại lý', 'Cự ly', 'Trạng thái'],
          (inqData.items || []).map(i => [i.requestCode, i.customerName, i.customerPhone, i.productOrVehicle, i.serviceType, i.dealerCode, `${i.distanceKm} km`, i.status])
        )
      : downloadExport(api.exportDealersPdfUrl({ provinceCode: provinceFilter, tier: tierFilter }), 'MiniGeo-DaiLy3S.pdf')
  }, [tab, provinceFilter, tierFilter, inqData])

  return (
    <>
      <div className="card">
        <div className="card-header">
          <div>
            <h1 className="card-title">Dealer Locator &amp; Geo-Fencing Hub (3S / 1S / Service Center Toàn quốc)</h1>
            <div className="muted">Định vị đại lý gần nhất theo tọa độ Haversine (R=6.371 km), vùng bán kính Geo-Fence và điều phối lái thử / bảo hành</div>
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn sm ghost" onClick={() => setInqModal(true)}>Đặt lịch Lái thử / Dịch vụ</button>
            <button type="button" className="btn sm" onClick={openCreateModal}>+ Thêm Đại lý</button>
          </div>
        </div>

        {flash && <div className={`flash ${flash.ok ? 'ok' : 'err'}`}>{flash.text}</div>}

        <div className="kpi-grid">
          <div className="kpi"><div className="kpi-label">Tổng Đại lý trên mạng lưới</div><div className="kpi-val">{allPins.length}</div><div className="kpi-sub">3S: {allPins.filter(d => d.dealerTier === '3S').length} · 1S/SC: {allPins.filter(d => d.dealerTier !== '3S').length}</div></div>
          <div className="kpi"><div className="kpi-label">Gần điểm tìm kiếm nhất</div><div className="kpi-val">{topNearest ? `${topNearest.distanceKm} km` : '—'}</div><div className="kpi-sub">{topNearest ? topNearest.dealer.name : 'Chọn tọa độ GPS'}</div></div>
          <div className="kpi"><div className="kpi-label">Trong vùng Geo-Fence</div><div className="kpi-val">{(nearestRes?.items || []).filter(i => i.withinGeoFence).length}</div><div className="kpi-sub">Theo bán kính phục vụ từng đại lý</div></div>
          <div className="kpi"><div className="kpi-label">Yêu cầu khách hàng</div><div className="kpi-val">{inqData.total}</div><div className="kpi-sub">Lái thử · Bảo dưỡng · Phụ tùng</div></div>
        </div>

        <div className="split-grid">
          <div className="card" style={{ marginBottom: 0, background: '#f8fafc' }}>
            <div className="card-header" style={{ paddingBottom: 8, marginBottom: 10 }}>
              <h2 className="card-title">Bản đồ Mạng lưới Đại lý Việt Nam &amp; Vùng Geo-Fence</h2>
              <span className="pill">SVG Geographic Projection</span>
            </div>
            <div style={{ display: 'flex', justifyContent: 'center', alignItems: 'center', background: '#fff', border: '1px solid var(--border)', borderRadius: 10, padding: 8 }}>
              <svg viewBox={`0 0 ${MAP_W} ${MAP_H}`} style={{ width: '100%', maxWidth: 420, height: 'auto', display: 'block' }}>
                <rect x="0" y="0" width={MAP_W} height={MAP_H} rx="10" fill="#f0f9ff" />
                {[10, 14, 18, 22].map(lat => {
                  const pt = projectLatLng(lat, 102.5)
                  return (
                    <g key={lat}>
                      <line x1="20" y1={pt.y} x2={MAP_W - 20} y2={pt.y} stroke="#bae6fd" strokeDasharray="4 4" />
                      <text x="24" y={pt.y - 3} fontSize="9.5" fill="#64748b">{lat}°N</text>
                    </g>
                  )
                })}
                <path d={silhouettePath} fill="#e0f2fe" stroke="#0284c7" strokeWidth="1.6" />

                {selectedDealer && (() => {
                  const pt = projectLatLng(selectedDealer.latitude, selectedDealer.longitude)
                  const pxRadius = Math.max(12, (selectedDealer.geoFenceRadiusKm || 15) * 0.8)
                  return <circle cx={pt.x} cy={pt.y} r={pxRadius} fill="rgba(3, 105, 161, 0.14)" stroke="#0369a1" strokeDasharray="3 3" />
                })()}

                {topNearest && (() => {
                  const np = projectLatLng(topNearest.dealer.latitude, topNearest.dealer.longitude)
                  return <line x1={originPt.x} y1={originPt.y} x2={np.x} y2={np.y} stroke="#059669" strokeWidth="2" strokeDasharray="5 3" />
                })()}

                {allPins.map(d => {
                  const pt = projectLatLng(d.latitude, d.longitude)
                  const isSel = selectedDealer?.id === d.id
                  const fill = d.dealerTier === '3S' ? '#0369a1' : d.dealerTier === '1S' ? '#059669' : '#d97706'
                  return (
                    <g key={d.id} style={{ cursor: 'pointer' }} onClick={() => setSelectedDealer(d)}>
                      <title>{`${d.code} · ${d.name} (${d.dealerTier})`}</title>
                      {isSel && <circle cx={pt.x} cy={pt.y} r="10" fill="none" stroke="#0f172a" strokeWidth="1.8" />}
                      <circle cx={pt.x} cy={pt.y} r={isSel ? 6.5 : 4.8} fill={fill} stroke="#fff" strokeWidth="1.5" />
                    </g>
                  )
                })}

                <g>
                  <title>{`Điểm tìm kiếm GPS (${originLat}, ${originLng})`}</title>
                  <circle cx={originPt.x} cy={originPt.y} r="7" fill="#dc2626" fillOpacity="0.22" stroke="#dc2626" strokeWidth="1.6" />
                  <circle cx={originPt.x} cy={originPt.y} r="3" fill="#dc2626" />
                </g>
              </svg>
            </div>
            <div style={{ display: 'flex', gap: 12, marginTop: 10, fontSize: 12, flexWrap: 'wrap' }}>
              <span><b style={{ color: '#0369a1' }}>●</b> 3S Toàn diện</span>
              <span><b style={{ color: '#059669' }}>●</b> Showroom 1S</span>
              <span><b style={{ color: '#d97706' }}>●</b> Service Center</span>
              <span><b style={{ color: '#dc2626' }}>◎</b> Vị trí khách hàng</span>
            </div>
          </div>

          <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
            <div className="card" style={{ marginBottom: 0 }}>
              <div className="card-header" style={{ paddingBottom: 8, marginBottom: 10 }}>
                <h2 className="card-title">Tìm Đại lý Gần nhất (Haversine GPS)</h2>
              </div>
              <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginBottom: 10 }}>
                {PRESET_ORIGINS.map(p => (
                  <button key={p.code} type="button" className="btn xs ghost" onClick={() => { setOriginLat(p.lat); setOriginLng(p.lng); runNearestSearch(p.lat, p.lng) }}>
                    {p.label}
                  </button>
                ))}
              </div>
              <div className="form-grid" style={{ marginBottom: 10 }}>
                <div><label>Vĩ độ (Latitude)</label><input type="number" step="0.0001" value={originLat} onChange={e => setOriginLat(e.target.value)} /></div>
                <div><label>Kinh độ (Longitude)</label><input type="number" step="0.0001" value={originLng} onChange={e => setOriginLng(e.target.value)} /></div>
                <div><label>Bán kính tối đa (km)</label><input type="number" placeholder="Tất cả" value={maxKm} onChange={e => setMaxKm(e.target.value)} /></div>
              </div>
              <button type="button" className="btn sm" onClick={() => runNearestSearch(Number(originLat), Number(originLng))}>
                <Icon name="compass" size={14} /> Quét Haversine Gần nhất
              </button>

              {nearestRes?.items?.length > 0 && (
                <div style={{ marginTop: 12 }}>
                  <div className="muted" style={{ marginBottom: 6 }}>Top đại lý gần <b>{nearestRes.originLabel}</b>:</div>
                  {nearestRes.items.slice(0, 4).map((it, idx) => (
                    <div key={it.dealer.id} onClick={() => setSelectedDealer(it.dealer)} style={{ padding: '8px 10px', border: '1px solid var(--border)', borderRadius: 8, marginBottom: 6, cursor: 'pointer', background: selectedDealer?.id === it.dealer.id ? 'var(--brand-soft)' : '#fff' }}>
                      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8 }}>
                        <strong>#{idx + 1} {it.dealer.name}</strong>
                        <span className={`badge ${it.withinGeoFence ? 'success' : 'secondary'}`}>{it.distanceKm} km {it.withinGeoFence ? '· Trong GeoFence' : ''}</span>
                      </div>
                      <div className="muted" style={{ fontSize: 11.5 }}>{it.dealer.address} · Hotline: {it.dealer.hotline}</div>
                    </div>
                  ))}
                </div>
              )}
            </div>

            {selectedDealer && (
              <div className="card" style={{ marginBottom: 0 }}>
                <div className="card-header" style={{ paddingBottom: 8, marginBottom: 10 }}>
                  <h2 className="card-title">{selectedDealer.code} — {selectedDealer.name}</h2>
                  <span className="badge primary">{selectedDealer.dealerTier} · {selectedDealer.brand}</span>
                </div>
                <div className="detail-kv-grid" style={{ border: '1px solid var(--border)', borderRadius: 8 }}>
                  <div className="detail-kv"><div className="detail-kv-label">Tỉnh / Khu vực</div><div className="detail-kv-val">{selectedDealer.provinceName} ({selectedDealer.districtOrWard})</div></div>
                  <div className="detail-kv"><div className="detail-kv-label">Giờ hoạt động</div><div className="detail-kv-val">{selectedDealer.operatingHours}</div></div>
                  <div className="detail-kv"><div className="detail-kv-label">Hotline</div><div className="detail-kv-val mono">{selectedDealer.hotline}</div></div>
                  <div className="detail-kv"><div className="detail-kv-label">Bán kính Geo-Fence</div><div className="detail-kv-val">{selectedDealer.geoFenceRadiusKm} km</div></div>
                  <div className="detail-kv full"><div className="detail-kv-label">Địa chỉ</div><div className="detail-kv-val">{selectedDealer.address}</div></div>
                  <div className="detail-kv full"><div className="detail-kv-label">Dịch vụ</div><div className="detail-kv-val">{selectedDealer.services}</div></div>
                </div>
              </div>
            )}
          </div>
        </div>
      </div>

      <div className="card">
        <div className="tab-strip">
          <button type="button" className={`tab-btn ${tab === 'dealers' ? 'active' : ''}`} onClick={() => { setTab('dealers'); setPage(1) }}>Danh bạ Đại lý 3S/1S ({listData.total})</button>
          <button type="button" className={`tab-btn ${tab === 'inquiries' ? 'active' : ''}`} onClick={() => { setTab('inquiries'); setPage(1) }}>Yêu cầu Đặt lịch &amp; Điều phối ({inqData.total})</button>
        </div>

        <div className="toolbar">
          <input style={{ maxWidth: 260 }} placeholder="Tìm mã ĐL, tên, địa chỉ, hotline..." value={q} onChange={e => { setQ(e.target.value); setPage(1) }} />
          {tab === 'dealers' && (
            <>
              <select style={{ maxWidth: 190 }} value={provinceFilter} onChange={e => { setProvinceFilter(e.target.value); setPage(1) }}>
                <option value="">Tất cả Tỉnh/TP</option>
                {provinces.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}
              </select>
              <select style={{ maxWidth: 160 }} value={tierFilter} onChange={e => { setTierFilter(e.target.value); setPage(1) }}>
                <option value="">Tất cả Hạng</option>
                <option value="3S">3S</option>
                <option value="1S">1S</option>
                <option value="ServiceCenter">ServiceCenter</option>
              </select>
              <select style={{ maxWidth: 180 }} value={serviceFilter} onChange={e => { setServiceFilter(e.target.value); setPage(1) }}>
                <option value="">Tất cả Dịch vụ</option>
                <option value="Sales">Sales (Bán xe)</option>
                <option value="Service">Service (Bảo dưỡng)</option>
                <option value="SpareParts">SpareParts (Phụ tùng)</option>
                <option value="EV Charging">Trạm sạc EV</option>
              </select>
            </>
          )}
        </div>

        {tab === 'dealers' ? (
          <>
            <div className="table-wrap">
              <table>
                <thead><tr><th>Mã ĐL</th><th>Đại lý</th><th>Hạng</th><th>Tỉnh/TP</th><th>Dịch vụ</th><th>GeoFence</th><th>Khoảng cách GPS</th><th>Hotline</th><th>Thao tác</th></tr></thead>
                <tbody>
                  {(listData.items || []).map(d => {
                    const distInfo = distanceByCode[d.code]
                    return (
                      <tr key={d.id} className="clickable" onClick={() => setSelectedDealer(d)}>
                        <td className="mono"><strong>{d.code}</strong></td>
                        <td><div><strong>{d.name}</strong></div><div className="muted" style={{ fontSize: 11.5 }}>{d.address}</div></td>
                        <td><span className={`badge ${d.dealerTier === '3S' ? 'primary' : d.dealerTier === '1S' ? 'success' : 'warning'}`}>{d.dealerTier}</span></td>
                        <td>{d.provinceName}</td>
                        <td style={{ fontSize: 12 }}>{d.services}</td>
                        <td className="tnum">{d.geoFenceRadiusKm} km</td>
                        <td>{distInfo ? <span className={`badge ${distInfo.withinGeoFence ? 'success' : 'secondary'}`}>{distInfo.distanceKm} km</span> : '—'}</td>
                        <td className="mono">{d.hotline}</td>
                        <td onClick={e => e.stopPropagation()} style={{ whiteSpace: 'nowrap' }}>
                          <button type="button" className="btn xs ghost" onClick={() => openEditModal(d)}>Sửa</button>{' '}
                          <button type="button" className="btn xs danger" onClick={() => removeDealer(d)}>Xóa</button>
                        </td>
                      </tr>
                    )
                  })}
                  {(!listData.items || listData.items.length === 0) && <tr><td colSpan={9} className="center muted">Không có đại lý phù hợp.</td></tr>}
                </tbody>
              </table>
            </div>
            <Pagination page={listData.page || page} pageSize={listData.pageSize || pageSize} total={listData.total || 0} onPageChange={setPage} onPageSizeChange={s => { setPageSize(s); setPage(1) }} />
          </>
        ) : (
          <>
            <div className="table-wrap">
              <table>
                <thead><tr><th>Mã YC</th><th>Khách hàng</th><th>Dòng xe / Sản phẩm</th><th>Loại DV</th><th>Đại lý điều phối</th><th>Cự ly</th><th>Trạng thái</th></tr></thead>
                <tbody>
                  {(inqData.items || []).map(i => (
                    <tr key={i.id}>
                      <td className="mono"><strong>{i.requestCode}</strong></td>
                      <td><div><strong>{i.customerName}</strong></div><div className="mono muted" style={{ fontSize: 11 }}>{i.customerPhone}</div></td>
                      <td>{i.productOrVehicle}</td>
                      <td><span className="pill">{i.serviceType}</span></td>
                      <td className="mono">{i.dealerCode}</td>
                      <td className="tnum">{i.distanceKm} km</td>
                      <td><span className="badge success">{i.status}</span></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pagination page={inqData.page || page} pageSize={inqData.pageSize || pageSize} total={inqData.total || 0} onPageChange={setPage} onPageSizeChange={s => { setPageSize(s); setPage(1) }} />
          </>
        )}
      </div>

      {dealerModal && (
        <Modal
          open={true}
          title={dealerModal.mode === 'create' ? 'Thêm Đại lý mới' : `Cập nhật ${dealerModal.form.code}`}
          onClose={() => setDealerModal(null)}
          footer={<button type="button" className="btn" onClick={saveDealer}>Lưu Đại lý</button>}
        >
          <div className="form-grid">
            <div><label>Mã Đại lý *</label><input disabled={dealerModal.mode === 'edit'} value={dealerModal.form.code} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, code: e.target.value } })} /></div>
            <div><label>Tên Đại lý *</label><input value={dealerModal.form.name} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, name: e.target.value } })} /></div>
            <div><label>Hạng ĐL</label>
              <select value={dealerModal.form.dealerTier} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, dealerTier: e.target.value } })}>
                <option value="3S">3S</option><option value="1S">1S</option><option value="ServiceCenter">ServiceCenter</option>
              </select>
            </div>
            <div><label>Thương hiệu</label><input value={dealerModal.form.brand} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, brand: e.target.value } })} /></div>
            <div><label>Tỉnh/TP</label>
              <select value={dealerModal.form.provinceCode} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, provinceCode: e.target.value } })}>
                {provinces.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}
              </select>
            </div>
            <div><label>Phường/Quận</label><input value={dealerModal.form.districtOrWard} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, districtOrWard: e.target.value } })} /></div>
            <div><label>Latitude</label><input type="number" step="0.0001" value={dealerModal.form.latitude} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, latitude: e.target.value } })} /></div>
            <div><label>Longitude</label><input type="number" step="0.0001" value={dealerModal.form.longitude} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, longitude: e.target.value } })} /></div>
            <div><label>Geo-Fence Radius (km)</label><input type="number" value={dealerModal.form.geoFenceRadiusKm} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, geoFenceRadiusKm: e.target.value } })} /></div>
            <div><label>Hotline</label><input value={dealerModal.form.hotline} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, hotline: e.target.value } })} /></div>
          </div>
          <div style={{ marginTop: 10 }}><label>Địa chỉ</label><input value={dealerModal.form.address} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, address: e.target.value } })} /></div>
          <div style={{ marginTop: 10 }}><label>Dịch vụ cung cấp</label><input value={dealerModal.form.services} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, services: e.target.value } })} /></div>
        </Modal>
      )}

      {inqModal && (
        <Modal
          open={true}
          title="Đặt lịch Lái thử / Bảo dưỡng & Điều phối Haversine"
          onClose={() => setInqModal(false)}
          footer={<button type="button" className="btn" onClick={submitInquiry}>Gửi Yêu cầu</button>}
        >
          <div className="form-grid">
            <div><label>Họ tên khách hàng *</label><input value={inqForm.customerName} onChange={e => setInqForm({ ...inqForm, customerName: e.target.value })} /></div>
            <div><label>Số điện thoại *</label><input value={inqForm.customerPhone} onChange={e => setInqForm({ ...inqForm, customerPhone: e.target.value })} /></div>
            <div><label>Dòng xe / Thiết bị</label><input value={inqForm.productOrVehicle} onChange={e => setInqForm({ ...inqForm, productOrVehicle: e.target.value })} /></div>
            <div><label>Nhu cầu</label>
              <select value={inqForm.serviceType} onChange={e => setInqForm({ ...inqForm, serviceType: e.target.value })}>
                <option value="TestDrive">Lái thử xe (TestDrive)</option>
                <option value="Maintenance">Bảo dưỡng / Sửa chữa</option>
                <option value="SpareParts">Mua Phụ tùng</option>
              </select>
            </div>
            <div><label>Chọn Đại lý (bỏ trống tự tìm gần nhất)</label>
              <select value={inqForm.dealerId} onChange={e => setInqForm({ ...inqForm, dealerId: e.target.value })}>
                <option value="">Tự động gán Đại lý gần nhất theo GPS</option>
                {allPins.map(d => <option key={d.id} value={d.id}>{d.code} — {d.name}</option>)}
              </select>
            </div>
          </div>
          <div style={{ marginTop: 10 }}><label>Ghi chú</label><input value={inqForm.note} onChange={e => setInqForm({ ...inqForm, note: e.target.value })} /></div>
        </Modal>
      )}
    </>
  )
}
