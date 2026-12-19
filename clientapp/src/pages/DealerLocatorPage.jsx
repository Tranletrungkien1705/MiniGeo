import React, { useEffect, useMemo, useRef, useState } from 'react'
import L from 'leaflet'
import 'leaflet/dist/leaflet.css'
import { api, downloadExport, exportCurrentTable } from '../api'
import { Icon, Modal, Pagination } from '../components/EnterprisePrimitives'
import { useVinaPageExport } from '../vinacore-ui'

const TILE_LAYERS = {
  esri: {
    label: 'Esri Street (Keyless)',
    url: 'https://server.arcgisonline.com/ArcGIS/rest/services/World_Street_Map/MapServer/tile/{z}/{y}/{x}',
    attribution: 'Tiles &copy; Esri &mdash; Source: Esri, DeLorme, NAVTEQ'
  },
  osm: {
    label: 'OpenStreetMap',
    url: 'https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png',
    attribution: '&copy; OpenStreetMap contributors'
  }
}

const PRESET_ORIGINS = [
  { label: 'Hà Nội (Hoàn Kiếm)', lat: 21.0285, lng: 105.8542, code: '01' },
  { label: 'TP.HCM (Quận 1)', lat: 10.7769, lng: 106.7009, code: '79' },
  { label: 'Bình Dương (Thủ Dầu Một)', lat: 10.9804, lng: 106.6519, code: '79' },
  { label: 'Đà Nẵng (Hải Châu)', lat: 16.0544, lng: 108.2022, code: '48' },
  { label: 'Hải Phòng (Hồng Bàng)', lat: 20.8449, lng: 106.6881, code: '31' },
  { label: 'Cần Thơ (Ninh Kiều)', lat: 10.0452, lng: 105.7469, code: '92' },
  { label: 'Nghệ An (TP. Vinh)', lat: 18.6796, lng: 105.6813, code: '40' },
  { label: 'Khánh Hòa (Nha Trang)', lat: 12.2388, lng: 109.1967, code: '56' }
]

function escHtml(v) {
  return String(v ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
}

function tierColor(tier) {
  if (tier === '3S') return '#0369a1'
  if (tier === '1S') return '#059669'
  return '#d97706'
}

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
  const [locating, setLocating] = useState(false)
  const [tileMode, setTileMode] = useState('esri')
  const [selectedDealer, setSelectedDealer] = useState(null)

  const [dealerModal, setDealerModal] = useState(null) // null | { mode: 'create'|'edit', form }
  const [inqModal, setInqModal] = useState(false)
  const [inqForm, setInqForm] = useState({ customerName: '', customerPhone: '', productOrVehicle: 'Hyundai Santa Fe 2026', serviceType: 'TestDrive', dealerId: '', note: '' })
  const [flash, setFlash] = useState(null)

  // Leaflet refs
  const mapElRef = useRef(null)
  const mapRef = useRef(null)
  const tileRef = useRef(null)
  const markersLayerRef = useRef(null)
  const overlayLayerRef = useRef(null)
  const markersByIdRef = useRef(new Map())

  const loadMetaAndPins = async () => {
    try {
      const [pr, pins] = await Promise.all([
        api.provinces(),
        api.dealers({ page: 1, pageSize: 50, lat: originLat, lng: originLng })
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
        province: provinceFilter || undefined,
        tier: tierFilter || undefined,
        serviceType: serviceFilter || undefined,
        lat: originLat || undefined,
        lng: originLng || undefined,
        radiusKm: maxKm || undefined,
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
        province: provinceFilter || undefined,
        tier: tierFilter || undefined,
        serviceType: serviceFilter || undefined,
        radiusKm: maxKm || undefined,
        limit: 5
      })
      setNearestRes(r.data)
      if (r.data?.items?.[0]?.dealer) {
        setSelectedDealer(r.data.items[0].dealer)
        if (mapRef.current) {
          mapRef.current.flyTo([Number(latVal), Number(lngVal)], 11, { duration: 0.7 })
        }
      }
    } catch (e) { setFlash({ ok: false, text: e.message }) }
  }

  const locateMeAndFindNearest = () => {
    if (!navigator.geolocation) {
      setFlash({ ok: true, text: 'Trình duyệt không hỗ trợ GPS — đang tìm 5 đại lý gần tọa độ hiện tại.' })
      runNearestSearch(Number(originLat), Number(originLng))
      return
    }
    setLocating(true)
    navigator.geolocation.getCurrentPosition(
      (pos) => {
        const lat = Number(pos.coords.latitude.toFixed(4))
        const lng = Number(pos.coords.longitude.toFixed(4))
        setOriginLat(lat)
        setOriginLng(lng)
        setLocating(false)
        setFlash({ ok: true, text: `Đã lấy vị trí GPS (${lat}, ${lng}) — đang sắp xếp 5 đại lý gần nhất.` })
        runNearestSearch(lat, lng)
      },
      () => {
        setLocating(false)
        setFlash({ ok: true, text: `Dùng tọa độ đang chọn (${originLat}, ${originLng}) để tìm 5 đại lý gần nhất.` })
        runNearestSearch(Number(originLat), Number(originLng))
      },
      { enableHighAccuracy: false, timeout: 4500 }
    )
  }

  useEffect(() => {
    loadMetaAndPins()
    runNearestSearch(21.0285, 105.8542)
    loadInquiries(1, pageSize)
  }, [])

  useEffect(() => {
    if (tab === 'dealers') loadList(page, pageSize)
    else loadInquiries(page, pageSize)
  }, [tab, page, pageSize, q, provinceFilter, tierFilter, serviceFilter, originLat, originLng, maxKm])

  const distanceByCode = useMemo(() => {
    const map = {}
    for (const item of nearestRes?.items || []) {
      map[item.dealer.code] = { distanceKm: item.distanceKm, withinGeoFence: item.withinGeoFence }
    }
    for (const item of listData?.items || []) {
      if (item.distanceKm != null && !map[item.code]) {
        map[item.code] = { distanceKm: item.distanceKm, withinGeoFence: !!item.withinGeoFence }
      }
    }
    return map
  }, [nearestRes, listData])

  const mapPins = useMemo(() => {
    return allPins.filter(d => {
      if (provinceFilter) {
        const p = provinceFilter.toLowerCase()
        const matchProv = (d.provinceCode || '').toLowerCase() === p
          || (d.provinceName || '').toLowerCase().includes(p)
          || (d.districtOrWard || '').toLowerCase().includes(p)
          || (d.address || '').toLowerCase().includes(p)
        if (!matchProv) return false
      }
      if (tierFilter && (d.dealerTier || '').toLowerCase() !== tierFilter.toLowerCase()) return false
      if (serviceFilter) {
        const s = serviceFilter.toLowerCase()
        if (s === '3s' && !d.is3S) return false
        else if (s === 'showroom' && !d.hasShowroom) return false
        else if (s === 'bodypaint' && !d.hasBodyPaint) return false
        else if (s !== '3s' && s !== 'showroom' && s !== 'bodypaint' && !(d.services || '').toLowerCase().includes(s)) return false
      }
      return true
    })
  }, [allPins, provinceFilter, tierFilter, serviceFilter])

  // Initialize Leaflet map once
  useEffect(() => {
    if (!mapElRef.current || mapRef.current) return
    const map = L.map(mapElRef.current, {
      center: [16.2, 106.5],
      zoom: 6,
      scrollWheelZoom: true,
      zoomControl: true
    })
    const cfg = TILE_LAYERS.esri
    tileRef.current = L.tileLayer(cfg.url, { maxZoom: 18, attribution: cfg.attribution }).addTo(map)
    overlayLayerRef.current = L.layerGroup().addTo(map)
    markersLayerRef.current = L.layerGroup().addTo(map)
    mapRef.current = map
    setTimeout(() => map.invalidateSize(), 200)

    return () => {
      map.remove()
      mapRef.current = null
      tileRef.current = null
      markersLayerRef.current = null
      overlayLayerRef.current = null
      markersByIdRef.current.clear()
    }
  }, [])

  // Switch tile provider cleanly
  useEffect(() => {
    const map = mapRef.current
    if (!map) return
    if (tileRef.current) map.removeLayer(tileRef.current)
    const cfg = TILE_LAYERS[tileMode] || TILE_LAYERS.esri
    tileRef.current = L.tileLayer(cfg.url, { maxZoom: 18, attribution: cfg.attribution }).addTo(map)
  }, [tileMode])

  // Sync markers & popups with filtered dealers
  useEffect(() => {
    const map = mapRef.current
    const layer = markersLayerRef.current
    if (!map || !layer) return
    layer.clearLayers()
    markersByIdRef.current.clear()

    mapPins.forEach(d => {
      const isSel = selectedDealer?.id === d.id
      const color = tierColor(d.dealerTier)
      const distInfo = distanceByCode[d.code]
      const badges = [
        d.is3S ? '<span style="background:#e0f2fe;color:#0369a1;padding:2px 6px;border-radius:999px;font-size:11px;font-weight:600">3S</span>' : '',
        d.hasShowroom ? '<span style="background:#dcfce7;color:#15803d;padding:2px 6px;border-radius:999px;font-size:11px;font-weight:600">Showroom</span>' : '',
        d.hasBodyPaint ? '<span style="background:#fef3c7;color:#b45309;padding:2px 6px;border-radius:999px;font-size:11px;font-weight:600">Đồng sơn</span>' : ''
      ].filter(Boolean).join(' ')

      const gmapsUrl = `https://www.google.com/maps/dir/?api=1&destination=${encodeURIComponent(`${d.latitude},${d.longitude}`)}`
      const popupHtml = `
        <div style="min-width:225px;font-family:system-ui,-apple-system,sans-serif;line-height:1.45">
          <div style="font-weight:700;font-size:13.5px;color:#0f172a;margin-bottom:4px">${escHtml(d.name)}</div>
          <div style="display:flex;gap:4px;flex-wrap:wrap;margin-bottom:6px">${badges}</div>
          <div style="font-size:12px;color:#475569;margin-bottom:4px">${escHtml(d.address)}</div>
          <div style="font-size:12px;color:#334155"><b>Giờ mở cửa:</b> ${escHtml(d.operatingHours)}</div>
          <div style="font-size:12px;color:#334155"><b>Dịch vụ:</b> ${escHtml(d.services)}</div>
          ${distInfo ? `<div style="font-size:12px;color:#059669;margin-top:3px"><b>Khoảng cách:</b> ${escHtml(distInfo.distanceKm)} km</div>` : ''}
          <div style="display:flex;gap:8px;margin-top:8px;flex-wrap:wrap">
            <a href="tel:${escHtml(d.hotline)}" style="background:#0369a1;color:#fff;padding:4px 9px;border-radius:6px;text-decoration:none;font-size:12px;font-weight:600">Hotline: ${escHtml(d.hotline)}</a>
            <a href="${gmapsUrl}" target="_blank" rel="noopener noreferrer" style="background:#f1f5f9;color:#0f172a;padding:4px 9px;border-radius:6px;text-decoration:none;font-size:12px;font-weight:600;border:1px solid #cbd5e1">Chỉ đường</a>
          </div>
        </div>
      `

      const marker = L.circleMarker([d.latitude, d.longitude], {
        radius: isSel ? 10 : 7.5,
        color: isSel ? '#0f172a' : '#ffffff',
        weight: isSel ? 2.8 : 2,
        fillColor: color,
        fillOpacity: 0.94
      }).bindPopup(popupHtml, { maxWidth: 290 })

      marker.on('click', () => setSelectedDealer(d))
      marker.addTo(layer)
      markersByIdRef.current.set(d.id, marker)
    })
  }, [mapPins, selectedDealer, distanceByCode])

  // Sync user GPS pin, Geo-Fence circle & nearest polyline
  useEffect(() => {
    const layer = overlayLayerRef.current
    if (!layer) return
    layer.clearLayers()

    const oLat = Number(originLat)
    const oLng = Number(originLng)
    if (!Number.isNaN(oLat) && !Number.isNaN(oLng)) {
      L.circleMarker([oLat, oLng], {
        radius: 8,
        color: '#dc2626',
        weight: 2.5,
        fillColor: '#ef4444',
        fillOpacity: 0.45
      })
        .bindTooltip(`Vị trí tìm kiếm (${oLat}, ${oLng})`, { direction: 'top' })
        .addTo(layer)
    }

    if (selectedDealer) {
      L.circle([selectedDealer.latitude, selectedDealer.longitude], {
        radius: (selectedDealer.geoFenceRadiusKm || 15) * 1000,
        color: '#0369a1',
        weight: 1.5,
        dashArray: '5 5',
        fillColor: '#0284c7',
        fillOpacity: 0.1
      }).addTo(layer)
    }

    const nearestTop = nearestRes?.items?.[0]?.dealer
    if (nearestTop && !Number.isNaN(oLat) && !Number.isNaN(oLng)) {
      L.polyline([[oLat, oLng], [nearestTop.latitude, nearestTop.longitude]], {
        color: '#059669',
        weight: 2.5,
        dashArray: '6 4'
      }).addTo(layer)
    }
  }, [originLat, originLng, selectedDealer, nearestRes])

  // Pan map to filtered province bounds
  useEffect(() => {
    const map = mapRef.current
    if (!map || mapPins.length === 0) return
    if (provinceFilter) {
      const bounds = L.latLngBounds(mapPins.map(d => [d.latitude, d.longitude]))
      map.fitBounds(bounds.pad(0.25), { maxZoom: 12 })
    }
  }, [provinceFilter, mapPins])

  const focusDealerOnMap = (dealer) => {
    setSelectedDealer(dealer)
    const map = mapRef.current
    if (map && dealer?.latitude && dealer?.longitude) {
      map.flyTo([dealer.latitude, dealer.longitude], 13, { duration: 0.6 })
      const mk = markersByIdRef.current.get(dealer.id)
      if (mk) setTimeout(() => mk.openPopup(), 350)
    }
  }

  const openCreateModal = () => {
    setDealerModal({
      mode: 'create',
      form: {
        code: '', name: '', dealerTier: '3S', brand: 'Hyundai',
        provinceCode: '01', districtOrWard: '', address: '',
        latitude: 21.0285, longitude: 105.8542,
        services: 'Sales, Service, SpareParts, BodyPaint', operatingHours: '08:00 - 18:00',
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
      if (selectedDealer?.id === d.id) setSelectedDealer(null)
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

  const topNearest = nearestRes?.items?.[0]

  useVinaPageExport({
    title: tab === 'inquiries' ? 'Yêu cầu Đặt lịch & Điều phối Đại lý' : 'Bản đồ Định vị Đại lý 3S — DealerLocator',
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
            <h1 className="card-title">Bản đồ Định vị Đại lý 3S — DealerLocator</h1>
            <div className="muted">Bản đồ tương tác Leaflet (Esri Street / OSM miễn phí, không API key) · 25 đại lý Hyundai / VinaCore toàn quốc · Định vị Haversine GPS</div>
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn sm" onClick={locateMeAndFindNearest} disabled={locating}>
              <Icon name="compass" size={14} /> {locating ? 'Đang định vị...' : 'Tìm Đại lý gần tôi nhất'}
            </button>
            <button type="button" className="btn sm ghost" onClick={() => setInqModal(true)}>Đặt lịch Lái thử / Dịch vụ</button>
            <button type="button" className="btn sm ghost" onClick={openCreateModal}>+ Thêm Đại lý</button>
          </div>
        </div>

        {flash && <div className={`flash ${flash.ok ? 'ok' : 'err'}`}>{flash.text}</div>}

        <div className="kpi-grid">
          <div className="kpi"><div className="kpi-label">Tổng Đại lý trên mạng lưới</div><div className="kpi-val">{allPins.length}</div><div className="kpi-sub">3S: {allPins.filter(d => d.is3S || d.dealerTier === '3S').length} · Đồng sơn: {allPins.filter(d => d.hasBodyPaint).length}</div></div>
          <div className="kpi"><div className="kpi-label">Gần điểm tìm kiếm nhất</div><div className="kpi-val">{topNearest ? `${topNearest.distanceKm} km` : '—'}</div><div className="kpi-sub">{topNearest ? topNearest.dealer.name : 'Chọn tọa độ GPS'}</div></div>
          <div className="kpi"><div className="kpi-label">Trong vùng Geo-Fence</div><div className="kpi-val">{(nearestRes?.items || []).filter(i => i.withinGeoFence).length}</div><div className="kpi-sub">Theo bán kính phục vụ từng đại lý</div></div>
          <div className="kpi"><div className="kpi-label">Yêu cầu khách hàng</div><div className="kpi-val">{inqData.total}</div><div className="kpi-sub">Lái thử · Bảo dưỡng · Phụ tùng</div></div>
        </div>

        <div className="split-grid">
          <div className="card" style={{ marginBottom: 0, background: '#f8fafc' }}>
            <div className="card-header" style={{ paddingBottom: 8, marginBottom: 10 }}>
              <h2 className="card-title">Bản đồ Tương tác Đại lý Toàn quốc ({mapPins.length} điểm)</h2>
              <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                <button
                  type="button"
                  className={`btn xs ${tileMode === 'esri' ? '' : 'ghost'}`}
                  onClick={() => setTileMode('esri')}
                >Esri Street</button>
                <button
                  type="button"
                  className={`btn xs ${tileMode === 'osm' ? '' : 'ghost'}`}
                  onClick={() => setTileMode('osm')}
                >OSM</button>
                <button
                  type="button"
                  className="btn xs ghost"
                  onClick={() => mapRef.current?.setView([16.2, 106.5], 6)}
                >Toàn quốc</button>
              </div>
            </div>
            <div
              ref={mapElRef}
              style={{
                width: '100%',
                height: 460,
                borderRadius: 10,
                border: '1px solid var(--border)',
                overflow: 'hidden',
                zIndex: 1
              }}
            />
            <div style={{ display: 'flex', gap: 12, marginTop: 10, fontSize: 12, flexWrap: 'wrap' }}>
              <span><b style={{ color: '#0369a1' }}>●</b> 3S Toàn diện</span>
              <span><b style={{ color: '#059669' }}>●</b> Showroom 1S</span>
              <span><b style={{ color: '#d97706' }}>●</b> Service Center</span>
              <span><b style={{ color: '#dc2626' }}>◎</b> Vị trí khách hàng</span>
              <span className="muted">Nhấn vào điểm trên bản đồ để xem Hotline &amp; Chỉ đường</span>
            </div>
          </div>

          <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
            <div className="card" style={{ marginBottom: 0 }}>
              <div className="card-header" style={{ paddingBottom: 8, marginBottom: 10 }}>
                <h2 className="card-title">Tìm Đại lý Gần nhất (Haversine GPS)</h2>
                <button type="button" className="btn xs" onClick={locateMeAndFindNearest} disabled={locating}>
                  {locating ? '...' : 'Gần tôi nhất'}
                </button>
              </div>
              <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginBottom: 10 }}>
                {PRESET_ORIGINS.map(p => (
                  <button
                    key={p.label}
                    type="button"
                    className="btn xs ghost"
                    onClick={() => { setOriginLat(p.lat); setOriginLng(p.lng); runNearestSearch(p.lat, p.lng) }}
                  >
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
                <Icon name="compass" size={14} /> Quét 5 Đại lý gần nhất
              </button>

              {nearestRes?.items?.length > 0 && (
                <div style={{ marginTop: 12 }}>
                  <div className="muted" style={{ marginBottom: 6 }}>Top {nearestRes.items.length} đại lý gần <b>{nearestRes.originLabel}</b>:</div>
                  {nearestRes.items.slice(0, 5).map((it, idx) => (
                    <div
                      key={it.dealer.id}
                      onClick={() => focusDealerOnMap(it.dealer)}
                      style={{
                        padding: '8px 10px',
                        border: '1px solid var(--border)',
                        borderRadius: 8,
                        marginBottom: 6,
                        cursor: 'pointer',
                        background: selectedDealer?.id === it.dealer.id ? 'var(--brand-soft)' : '#fff'
                      }}
                    >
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
                  <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap' }}>
                    <span className="badge primary">{selectedDealer.dealerTier}</span>
                    {selectedDealer.hasShowroom && <span className="badge success">Showroom</span>}
                    {selectedDealer.hasBodyPaint && <span className="badge warning">Đồng sơn</span>}
                  </div>
                </div>
                <div className="detail-kv-grid" style={{ border: '1px solid var(--border)', borderRadius: 8 }}>
                  <div className="detail-kv"><div className="detail-kv-label">Tỉnh / Khu vực</div><div className="detail-kv-val">{selectedDealer.provinceName} ({selectedDealer.districtOrWard})</div></div>
                  <div className="detail-kv"><div className="detail-kv-label">Giờ hoạt động</div><div className="detail-kv-val">{selectedDealer.operatingHours}</div></div>
                  <div className="detail-kv"><div className="detail-kv-label">Hotline</div><div className="detail-kv-val mono">{selectedDealer.hotline}</div></div>
                  <div className="detail-kv"><div className="detail-kv-label">Bán kính Geo-Fence</div><div className="detail-kv-val">{selectedDealer.geoFenceRadiusKm} km</div></div>
                  <div className="detail-kv full"><div className="detail-kv-label">Địa chỉ</div><div className="detail-kv-val">{selectedDealer.address}</div></div>
                  <div className="detail-kv full"><div className="detail-kv-label">Dịch vụ</div><div className="detail-kv-val">{selectedDealer.services}</div></div>
                </div>
                <div style={{ display: 'flex', gap: 8, marginTop: 10, flexWrap: 'wrap' }}>
                  <a className="btn xs" href={`tel:${selectedDealer.hotline}`}>Gọi Hotline</a>
                  <a
                    className="btn xs ghost"
                    href={`https://www.google.com/maps/dir/?api=1&destination=${selectedDealer.latitude},${selectedDealer.longitude}`}
                    target="_blank"
                    rel="noopener noreferrer"
                  >Chỉ đường Google Maps</a>
                  <button
                    type="button"
                    className="btn xs ghost"
                    onClick={() => { setInqForm(f => ({ ...f, dealerId: String(selectedDealer.id) })); setInqModal(true) }}
                  >Đặt lịch tại đại lý này</button>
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
          <input style={{ maxWidth: 240 }} placeholder="Tìm mã ĐL, tên, địa chỉ, hotline..." value={q} onChange={e => { setQ(e.target.value); setPage(1) }} />
          {tab === 'dealers' && (
            <>
              <select style={{ maxWidth: 195 }} value={provinceFilter} onChange={e => { setProvinceFilter(e.target.value); setPage(1) }}>
                <option value="">Tất cả Tỉnh/TP</option>
                {provinces.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}
                <option value="Bình Dương">Bình Dương (Thủ Dầu Một)</option>
              </select>
              <select style={{ maxWidth: 150 }} value={tierFilter} onChange={e => { setTierFilter(e.target.value); setPage(1) }}>
                <option value="">Tất cả Hạng</option>
                <option value="3S">3S</option>
                <option value="1S">1S</option>
                <option value="ServiceCenter">ServiceCenter</option>
              </select>
              <select style={{ maxWidth: 185 }} value={serviceFilter} onChange={e => { setServiceFilter(e.target.value); setPage(1) }}>
                <option value="">Tất cả Dịch vụ</option>
                <option value="3S">Chuẩn 3S Toàn diện</option>
                <option value="Showroom">Showroom Bán xe</option>
                <option value="BodyPaint">Xưởng Đồng sơn (BodyPaint)</option>
                <option value="Service">Bảo dưỡng (Service)</option>
                <option value="SpareParts">Phụ tùng (SpareParts)</option>
                <option value="EV Charging">Trạm sạc EV</option>
              </select>
            </>
          )}
        </div>

        {tab === 'dealers' ? (
          <>
            <div className="table-wrap">
              <table>
                <thead><tr><th>Mã ĐL</th><th>Đại lý</th><th>Hạng / Tiện ích</th><th>Tỉnh/TP</th><th>Dịch vụ</th><th>GeoFence</th><th>Khoảng cách GPS</th><th>Hotline</th><th>Thao tác</th></tr></thead>
                <tbody>
                  {(listData.items || []).map(d => {
                    const distInfo = distanceByCode[d.code] || (d.distanceKm != null ? { distanceKm: d.distanceKm, withinGeoFence: d.withinGeoFence } : null)
                    return (
                      <tr key={d.id} className="clickable" onClick={() => focusDealerOnMap(d)}>
                        <td className="mono"><strong>{d.code}</strong></td>
                        <td><div><strong>{d.name}</strong></div><div className="muted" style={{ fontSize: 11.5 }}>{d.address}</div></td>
                        <td>
                          <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap' }}>
                            <span className={`badge ${d.dealerTier === '3S' ? 'primary' : d.dealerTier === '1S' ? 'success' : 'warning'}`}>{d.dealerTier}</span>
                            {d.hasBodyPaint && <span className="badge secondary">Đồng sơn</span>}
                          </div>
                        </td>
                        <td>{d.provinceName}</td>
                        <td style={{ fontSize: 12 }}>{d.services}</td>
                        <td className="tnum">{d.geoFenceRadiusKm} km</td>
                        <td>{distInfo ? <span className={`badge ${distInfo.withinGeoFence ? 'success' : 'secondary'}`}>{distInfo.distanceKm} km</span> : '—'}</td>
                        <td className="mono">{d.hotline}</td>
                        <td onClick={e => e.stopPropagation()} style={{ whiteSpace: 'nowrap' }}>
                          <button type="button" className="btn xs ghost" onClick={() => focusDealerOnMap(d)}>Xem Map</button>{' '}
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
                {provinces.length === 0 && <option value="">— Đang tải danh sách Tỉnh/TP —</option>}
                {provinces.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}
              </select>
            </div>
            <div><label>Phường/Quận</label><input value={dealerModal.form.districtOrWard} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, districtOrWard: e.target.value } })} /></div>
            <div><label>Latitude</label><input type="number" step="0.0001" value={dealerModal.form.latitude} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, latitude: e.target.value } })} /></div>
            <div><label>Longitude</label><input type="number" step="0.0001" value={dealerModal.form.longitude} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, longitude: e.target.value } })} /></div>
            <div><label>Geo-Fence Radius (km)</label><input type="number" value={dealerModal.form.geoFenceRadiusKm} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, geoFenceRadiusKm: e.target.value } })} /></div>
            <div><label>Hotline</label><input value={dealerModal.form.hotline || ''} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, hotline: e.target.value } })} /></div>
            <div><label>Email</label><input type="email" placeholder="dealer@vinacore.vn" value={dealerModal.form.email || ''} onChange={e => setDealerModal({ ...dealerModal, form: { ...dealerModal.form, email: e.target.value } })} /></div>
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
