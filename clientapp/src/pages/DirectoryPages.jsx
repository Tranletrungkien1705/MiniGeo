import React, { useEffect, useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, downloadExport, exportCurrentTable, REGIONS } from '../api'
import { BoundaryPreview, DetailDrawer, Icon, Pagination } from '../components/EnterprisePrimitives'
import { useVinaPageExport } from '../vinacore-ui/index.js'
import { VinaScene } from '../scene/VinaScene.jsx'

export function Flash({ msg, onDismiss }) {
  if (!msg) return null
  const cls = msg.ok === true ? 'ok' : msg.warn ? 'warn' : 'err'
  return (
    <div className={`flash ${cls}`} role="alert">
      <span>{msg.text}</span>
      {onDismiss && <button type="button" className="btn xs ghost" onClick={onDismiss}>Đóng</button>}
    </div>
  )
}

export function stateBadgeClass(state) {
  switch (state) {
    case 'NormalOpen': return 'success'
    case 'PeakQueue': return 'warning'
    case 'Congested':
    case 'CustomsHold':
    case 'EmergencyClosed': return 'danger'
    default: return 'secondary'
  }
}

export function ProvinceDrawer({ code, onClose, onJumpDistance }) {
  const [p, setP] = useState(null)
  const [err, setErr] = useState(null)
  const [wardFilter, setWardFilter] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [copied, setCopied] = useState(false)

  useEffect(() => {
    setP(null); setErr(null); setWardFilter(''); setPage(1); setCopied(false)
    if (code) {
      api.province(code)
        .then(r => setP(r.data))
        .catch(e => setErr(e.message))
    }
  }, [code])

  const wards = useMemo(() => {
    const list = p?.wards || []
    const q = wardFilter.trim().toLowerCase()
    return q ? list.filter(w => `${w.code} ${w.name} ${w.oldDistrict || ''} ${w.mergedFrom || ''}`.toLowerCase().includes(q)) : list
  }, [p, wardFilter])

  useEffect(() => { setPage(1) }, [wardFilter, pageSize])
  const pagedWards = useMemo(() => {
    const start = (page - 1) * pageSize
    return wards.slice(start, start + pageSize)
  }, [wards, page, pageSize])

  const copyGeo = () => {
    if (p?.boundaryGeoJson && navigator.clipboard) {
      navigator.clipboard.writeText(p.boundaryGeoJson)
      setCopied(true)
      setTimeout(() => setCopied(false), 2000)
    }
  }

  return (
    <DetailDrawer
      open={Boolean(code)}
      onClose={onClose}
      badge={p && <span className="detail-code-pill">MÃ {p.code}</span>}
      title={p ? p.name : (err ? 'Không thể tải tỉnh/thành' : 'Đang tải…')}
      subtitle={p ? `${p.kind} · Vùng ${p.region} · Trung tâm HC: ${p.adminCenter || '—'}` : ''}
      footer={p && <>
        <button type="button" className="btn ghost sm" onClick={copyGeo}>{copied ? '✓ Đã sao chép GeoJSON' : 'Sao chép GeoJSON'}</button>
        <div style={{ display: 'flex', gap: 8 }}>
          {onJumpDistance && <button type="button" className="btn sm" onClick={() => onJumpDistance(p.code)}>Tính khoảng cách →</button>}
          <button type="button" className="btn gray sm" onClick={onClose}>Đóng</button>
        </div>
      </>}
    >
      {err && <Flash msg={{ ok: false, text: err }} />}
      {p && (
        <>
          <div className="detail-section">
            <div className="detail-section-head"><span>Ranh giới & Tọa độ trung tâm</span><span className="mono">{p.latitude?.toFixed(4)}, {p.longitude?.toFixed(4)}</span></div>
            <div style={{ padding: 12 }}>
              <BoundaryPreview geojsonText={p.boundaryGeoJson} lat={p.latitude} lng={p.longitude} label={p.name} />
            </div>
          </div>

          <div className="detail-section">
            <div className="detail-section-head">Chỉ số hành chính & Thuế TT78</div>
            <div className="detail-kv-grid">
              <div className="detail-kv"><div className="detail-kv-label">Diện tích</div><div className="detail-kv-val tnum">{p.areaKm2 ? p.areaKm2.toLocaleString('vi-VN') + ' km²' : '—'}</div></div>
              <div className="detail-kv"><div className="detail-kv-label">Dân số ước tính</div><div className="detail-kv-val tnum">{p.population ? p.population.toLocaleString('vi-VN') : '—'}</div></div>
              <div className="detail-kv"><div className="detail-kv-label">Mã CQT (TT78)</div><div className="detail-kv-val mono">{p.taxAuthorityCode || '—'}</div></div>
              <div className="detail-kv"><div className="detail-kv-label">Vùng cước mặc định</div><div className="detail-kv-val mono">{p.defaultZoneCode || '—'}</div></div>
              <div className="detail-kv full"><div className="detail-kv-label">Đơn vị tiền thân (63 tỉnh trước 2025)</div><div className="detail-kv-val">{(p.oldUnits || []).map(o => o.oldCode ? `${o.oldName} (${o.oldCode})` : o.oldName).join(' · ') || 'Giữ nguyên địa giới'}</div></div>
            </div>
          </div>

          <div className="detail-section">
            <div className="detail-section-head"><span>Phường / Xã / Đặc khu ({p.wards.length})</span></div>
            <div style={{ padding: '10px 12px', borderBottom: '1px solid #f1f5f9' }}>
              <input placeholder="Lọc theo tên phường/xã, mã ĐV hoặc quận/huyện cũ…" value={wardFilter} onChange={e => setWardFilter(e.target.value)} />
            </div>
            <div className="table-wrap" style={{ border: 'none', maxHeight: 280 }}>
              <table><tbody>
                {pagedWards.map(w => (
                  <tr key={w.code}>
                    <td>
                      <b>{w.name}</b> <span className="mono muted" style={{ fontSize: 11 }}>{w.code}</span>
                      <div className="muted">{w.oldDistrict ? `Trước: ${w.oldDistrict}` : ''} {w.mergedFrom ? `· (${w.mergedFrom})` : ''}</div>
                    </td>
                    <td className="right">
                      <span className="badge info">{w.kind}</span>
                      {w.isRemoteOda && <span className="badge warning" style={{ marginLeft: 4 }}>ODA</span>}
                    </td>
                  </tr>
                ))}
                {pagedWards.length === 0 && <tr><td colSpan={2} className="muted center" style={{ padding: 16 }}>Chưa có dữ liệu phường/xã phù hợp.</td></tr>}
              </tbody></table>
            </div>
            <Pagination page={page} pageSize={pageSize} total={wards.length} onPageChange={setPage} onPageSizeChange={setPageSize} />
          </div>
        </>
      )}
    </DetailDrawer>
  )
}

const DASH = {
  provinces: () => api.provinces().then(r => r.data || []),
  dealers: () => api.dealers({ page: 1, pageSize: 50 }).then(r => r.data),
  gates: () => api.borderGates({ page: 1, pageSize: 100 }).then(r => r.data),
  inquiries: () => api.dealerInquiries({ page: 1, pageSize: 50 }).then(r => r.data)
}
const nf = new Intl.NumberFormat('vi-VN')
const GATE_STATE = { NormalOpen: 'Thông thoáng', PeakQueue: 'Đang xếp hàng', Congested: 'Ùn tắc', CustomsHold: 'Hải quan tạm giữ', EmergencyClosed: 'Đóng khẩn cấp' }
const dayKey = d => new Date(d).toLocaleDateString('sv-SE', { timeZone: 'Asia/Ho_Chi_Minh' })

// Mỗi khối tự tải và tự báo lỗi, một nguồn hỏng không làm trắng cả trang.
function DashBlock({ of, state, retry, height = 90, children }) {
  const broken = of.filter(k => state.failed[k])
  if (broken.length) return <p className="mp-failed" role="alert">Không tải được phần này. <button type="button" onClick={() => broken.forEach(retry)}>Thử lại</button></p>
  if (of.some(k => !state.data[k])) return <div className="mp-skel" style={{ height }} role="status" aria-label="Đang tải" />
  return children()
}

export function Dashboard() {
  const [state, setState] = useState({ data: {}, failed: {} })
  const [openCode, setOpenCode] = useState(null)
  const navigate = useNavigate()

  const load = key => {
    setState(s => ({ ...s, failed: { ...s.failed, [key]: false } }))
    return DASH[key]()
      .then(data => setState(s => ({ ...s, data: { ...s.data, [key]: data } })))
      .catch(() => setState(s => ({ ...s, failed: { ...s.failed, [key]: true } })))
  }
  useEffect(() => { Object.keys(DASH).forEach(load) }, [])

  useVinaPageExport({
    title: 'Tổng quan mạng lưới điểm',
    onExportExcel: () => downloadExport(api.exportExcelUrl(), 'MiniGeo-DiaGioi-2025.xlsx'),
    onExportPdf: () => downloadExport(api.exportPdfUrl(), 'MiniGeo-DiaGioi-2025.pdf')
  }, [])

  const { provinces, dealers, gates, inquiries } = state.data
  const slow = (gates?.items || []).filter(g => g.operationalState !== 'NormalOpen')
  const pins = useMemo(() => {
    if (!provinces || !dealers || !gates) return []
    return provinces.map(p => {
      const d = dealers.items.filter(x => x.provinceCode === p.code).length
      const g = gates.items.filter(x => x.provinceCode === p.code)
      return { code: p.code, name: p.name, lng: p.longitude, lat: p.latitude, dealers: d, gates: g.length, value: d + g.length, bad: g.some(x => x.operationalState !== 'NormalOpen') }
    }).filter(p => p.value > 0).sort((a, b) => b.value - a.value)
      .reduce((far, p) => (far.length < 7 && far.every(q => Math.hypot(q.lng - p.lng, q.lat - p.lat) > 1.2) ? [...far, p] : far), []) // cờ sát nhau thì che nhau, chỉ cắm tỉnh nhiều điểm hơn
  }, [provinces, dealers, gates])
  const scene = useMemo(() => ({ pins, dots: (dealers?.items || []).map(d => [d.longitude, d.latitude]) }), [pins, dealers])

  const days = Array.from({ length: 14 }, (_, i) => { const day = dayKey(Date.now() - (13 - i) * 864e5); return { day, n: (inquiries?.items || []).filter(q => dayKey(q.createdAt) === day).length } })
  const top = Math.max(1, ...days.map(d => d.n))
  const waiting = (inquiries?.items || []).filter(q => q.status === 'MATCHED').length

  return (
    <div className="mp" data-dash="nen-ban-do">
      <section className="mp-stage">
        <VinaScene
          className="mp-scene"
          label="Bản đồ nổi Việt Nam, ghim theo tỉnh"
          load={() => import('../scene/globe.js')}
          data={scene}
          items={pins.map(p => ({ label: p.name, note: [p.dealers && `${p.dealers} đại lý`, p.gates && `${p.gates} cửa khẩu, cảng`].filter(Boolean).join(', ') }))}
          onPick={i => pins[i] && setOpenCode(pins[i].code)}
        />
        <div className="mp-rail">
          <DashBlock of={['dealers', 'gates']} state={state} retry={load} height={210}>
            {() => (
              <>
                <h1><b>{nf.format(dealers.total + gates.total)}</b> điểm trên bản đồ</h1>
                <p>{`${nf.format(dealers.total)} đại lý và ${nf.format(gates.total)} cửa khẩu, cảng, kho trung chuyển.`}</p>
                {dealers.total + gates.total === 0 && <p>Chưa có điểm nào, nên bản đồ chưa có ghim.</p>}
              </>
            )}
          </DashBlock>
          <h2>Cần xử lý</h2>
          <DashBlock of={['gates', 'inquiries']} state={state} retry={load} height={132}>
            {() => slow.length + waiting === 0 ? <p>Các cửa khẩu đều thông thoáng, không có khách chờ gọi.</p> : (
              <ul className="mp-todo">
                {slow.slice(0, 3).map(g => (
                  <li key={g.code}><button type="button" onClick={() => navigate('/border-gates')}><strong>{g.name}</strong><span className="late">{`${GATE_STATE[g.operationalState] || g.operationalState}, chậm ${nf.format(g.congestionDelayHours)} giờ`}</span></button></li>
                ))}
                {waiting > 0 && <li><button type="button" onClick={() => navigate('/dealer-locator')}><strong>{`${waiting} khách chờ đại lý gọi lại`}</strong><span>Đã ghép đại lý gần nhất</span></button></li>}
              </ul>
            )}
          </DashBlock>
        </div>
      </section>

      <section className="mp-below">
        <div>
          <h2>Khách tìm đại lý, 14 ngày</h2>
          <DashBlock of={['inquiries']} state={state} retry={load} height={210}>
            {() => days.every(d => d.n === 0) ? <p>14 ngày qua chưa có khách nào gửi yêu cầu.</p> : (
              <div className="mp-days" role="img" aria-label={days.filter(d => d.n).map(d => `${d.day}: ${d.n} khách`).join('; ')}>
                {days.map(d => <div key={d.day} title={`${d.day.slice(8)}/${d.day.slice(5, 7)}: ${d.n} khách`}>{d.n > 0 && <b>{d.n}</b>}<i style={{ height: `${(d.n / top) * 130}px` }} /><small>{`${d.day.slice(8)}/${d.day.slice(5, 7)}`}</small></div>)}
              </div>
            )}
          </DashBlock>
          <h2>Thông quan lâu nhất</h2>
          <DashBlock of={['gates']} state={state} retry={load} height={180}>
            {() => {
              const rows = gates.items.map(g => ({ ...g, hours: g.avgClearanceHours + g.congestionDelayHours })).sort((a, b) => b.hours - a.hours).slice(0, 6)
              return rows.length === 0 ? <p>Chưa khai báo cửa khẩu nào.</p> : (
                <ul className="mp-gates">
                  {rows.map(g => <li key={g.code}><span>{g.name}</span><i className={g.operationalState === 'NormalOpen' ? '' : 'late'} style={{ '--w': g.hours / Math.max(1, rows[0].hours) }} /><b>{`${nf.format(g.hours)} giờ`}</b></li>)}
                </ul>
              )
            }}
          </DashBlock>
        </div>
        <div>
          <h2>Yêu cầu mới nhất</h2>
          <DashBlock of={['inquiries']} state={state} retry={load} height={420}>
            {() => inquiries.items.length === 0 ? <p>Chưa có yêu cầu nào.</p> : (
              <ul className="mp-list">
                {inquiries.items.slice(0, 7).map(q => (
                  <li key={q.id}><strong>{q.customerName}</strong><span>{`${q.productOrVehicle || 'Chưa ghi sản phẩm'}, cách đại lý ${nf.format(q.distanceKm)} km`}</span><time>{new Date(q.createdAt).toLocaleDateString('vi-VN')}</time></li>
                ))}
              </ul>
            )}
          </DashBlock>
          <button type="button" className="mp-link" onClick={() => navigate('/dealer-locator')}>Mở mạng lưới đại lý</button>
        </div>
      </section>
      <ProvinceDrawer code={openCode} onClose={() => setOpenCode(null)} onJumpDistance={c => { setOpenCode(null); navigate('/distance?from=' + c) }} />
    </div>
  )
}

export function Provinces() {
  const [rows, setRows] = useState([])
  const [region, setRegion] = useState('')
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [err, setErr] = useState(null)
  const [openCode, setOpenCode] = useState(null)
  const navigate = useNavigate()

  useEffect(() => {
    api.provinces(region || null)
      .then(r => { setRows(r.data || []); setErr(null) })
      .catch(e => setErr(e.message))
  }, [region])

  const filtered = useMemo(() => {
    const k = q.trim().toLowerCase()
    return k ? rows.filter(p => `${p.code} ${p.name} ${p.mergedFrom || ''} ${p.taxAuthorityCode || ''}`.toLowerCase().includes(k)) : rows
  }, [rows, q])

  useEffect(() => { setPage(1) }, [region, q, pageSize])
  const paged = useMemo(() => {
    const start = (page - 1) * pageSize
    return filtered.slice(start, start + pageSize)
  }, [filtered, page, pageSize])

  useVinaPageExport({
    title: 'Danh sách 34 Tỉnh & Thành phố Trung ương (2025)',
    onExportExcel: () => exportCurrentTable(
      'xlsx',
      'Danh sách 34 Tỉnh và Thành phố Trung ương 2025',
      ['Mã', 'Tên Tỉnh / TP', 'Loại', 'Vùng', 'Mã CQT', 'Zone', 'Diện tích (km²)', 'Dân số', 'Phường/Xã', 'Sáp nhập từ'],
      filtered.map(p => [p.code, p.name, p.kind, p.region, p.taxAuthorityCode || '', p.defaultZoneCode || '', p.areaKm2 || 0, p.population || 0, p.wards || 0, p.mergedFrom || 'Giữ nguyên']),
      'TinhThanh2025'
    ),
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'DANH SÁCH 34 TỈNH & THÀNH PHỐ TRUNG ƯƠNG (2025)',
      ['Mã', 'Tên Tỉnh / TP', 'Loại', 'Vùng', 'Mã CQT', 'Zone', 'Phường/Xã', 'Sáp nhập từ'],
      filtered.map(p => [p.code, p.name, p.kind, p.region, p.taxAuthorityCode || '—', p.defaultZoneCode || '—', p.wards || 0, p.mergedFrom || 'Giữ nguyên'])
    )
  }, [filtered])

  return (
    <>
      <div className="toolbar">
        <div><h1>34 Tỉnh & Thành phố Trung ương (2025)</h1><div className="muted">Nhấp vào bất kỳ dòng nào để mở ngăn kéo chi tiết, ranh giới GeoJSON và danh sách phường/xã.</div></div>
        <div className="sp" />
        <select style={{ maxWidth: 160 }} value={region} onChange={e => setRegion(e.target.value)}><option value="">— Vùng miền —</option>{REGIONS.map(r => <option key={r} value={r}>Miền {r}</option>)}</select>
        <input style={{ maxWidth: 230 }} placeholder="Lọc tên tỉnh / mã / tỉnh cũ…" value={q} onChange={e => setQ(e.target.value)} />
      </div>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap" style={{ border: 'none' }}>
          <table><thead><tr><th>Mã</th><th>Tên Tỉnh / TP</th><th>Loại</th><th>Vùng</th><th>Mã CQT</th><th>Zone</th><th className="right">Diện tích</th><th className="right">Dân số</th><th className="right">Phường/Xã</th><th>Sáp nhập từ</th></tr></thead>
            <tbody>{paged.map(p => (
              <tr key={p.code} className="clickable" onClick={() => setOpenCode(p.code)}>
                <td className="mono"><b>{p.code}</b></td><td><b>{p.name}</b></td>
                <td><span className={`badge ${p.kind.includes('Thành phố') ? 'primary' : 'secondary'}`}>{p.kind}</span></td>
                <td>{p.region}</td>
                <td className="mono">{p.taxAuthorityCode || '—'}</td>
                <td className="mono">{p.defaultZoneCode || '—'}</td>
                <td className="right tnum">{p.areaKm2?.toLocaleString('vi-VN') || '—'}</td>
                <td className="right tnum">{p.population ? (p.population / 1e6).toFixed(2) + 'M' : '—'}</td>
                <td className="right tnum">{p.wards}</td>
                <td className="muted">{p.mergedFrom || 'Giữ nguyên'}</td>
              </tr>))}
              {paged.length === 0 && <tr><td colSpan={10} className="muted center" style={{ padding: 24 }}>Không có tỉnh/thành phù hợp.</td></tr>}
            </tbody>
          </table>
        </div>
        <Pagination page={page} pageSize={pageSize} total={filtered.length} onPageChange={setPage} onPageSizeChange={setPageSize} />
      </div>
      <ProvinceDrawer code={openCode} onClose={() => setOpenCode(null)} onJumpDistance={c => { setOpenCode(null); navigate('/distance?from=' + c) }} />
    </>
  )
}

export function WardsDirectory() {
  const [provs, setProvs] = useState([])
  const [data, setData] = useState({ items: [], total: 0, page: 1, pageSize: 15, totalPages: 1 })
  const [provinceCode, setProvinceCode] = useState('')
  const [kind, setKind] = useState('')
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [err, setErr] = useState(null)
  const [openCode, setOpenCode] = useState(null)
  const navigate = useNavigate()

  useEffect(() => {
    api.provinces().then(r => setProvs(r.data || [])).catch(e => setErr(e.message))
  }, [])

  useEffect(() => {
    api.wards({ provinceCode, kind, q, page, pageSize })
      .then(r => { setData(r.data); setErr(null) })
      .catch(e => setErr(e.message))
  }, [provinceCode, kind, q, page, pageSize])

  useVinaPageExport({
    title: 'Danh mục Phường / Xã / Đặc khu (2025)',
    onExportExcel: () => exportCurrentTable(
      'xlsx',
      'Danh mục Phường Xã Đặc khu 2025',
      ['Mã ĐV', 'Tên Phường / Xã / Đặc khu', 'Phân loại', 'Tỉnh / Thành phố', 'Vùng', 'Quận / Huyện cũ', 'Sáp nhập từ', 'Địa hình / ODA'],
      (data.items || []).map(w => [w.code, w.name, w.kind, w.provinceName, w.region, w.oldDistrict || '—', w.mergedFrom || '—', w.isRemoteOda ? `${w.geographyTier || 'ODA'} (ODA)` : (w.geographyTier || 'Đô thị')]),
      'PhuongXa2025'
    ),
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'DANH MỤC PHƯỜNG / XÃ / ĐẶC KHU (2025)',
      ['Mã ĐV', 'Tên Phường / Xã', 'Phân loại', 'Tỉnh / TP', 'Quận/Huyện cũ', 'Địa hình / ODA'],
      (data.items || []).map(w => [w.code, w.name, w.kind, w.provinceName, w.oldDistrict || '—', w.isRemoteOda ? `${w.geographyTier || 'ODA'} (ODA)` : (w.geographyTier || 'Đô thị')])
    )
  }, [data])

  return (
    <>
      <div className="toolbar">
        <div><h1>Danh mục Phường / Xã / Đặc khu (2025)</h1><div className="muted">Tra cứu, lọc theo Tỉnh/TP, phân loại hành chính, quận/huyện cũ và vùng ODA hải đảo.</div></div>
        <div className="sp" />
        <select style={{ maxWidth: 190 }} value={provinceCode} onChange={e => { setProvinceCode(e.target.value); setPage(1) }}>
          <option value="">— Tất cả Tỉnh/TP —</option>
          {provs.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}
        </select>
        <select style={{ maxWidth: 165 }} value={kind} onChange={e => { setKind(e.target.value); setPage(1) }}>
          <option value="">— Phân loại —</option>
          <option value="Phường">Phường</option>
          <option value="Xã">Xã</option>
          <option value="Đặc khu">Đặc khu</option>
          <option value="Cửa khẩu">Cửa khẩu</option>
          <option value="Cảng biển">Cảng biển</option>
          <option value="Kho trung chuyển">Kho trung chuyển</option>
        </select>
        <input style={{ maxWidth: 220 }} placeholder="Tìm tên phường/xã, huyện cũ…" value={q} onChange={e => { setQ(e.target.value); setPage(1) }} />
      </div>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap" style={{ border: 'none' }}>
          <table>
            <thead><tr><th>Mã ĐV</th><th>Tên Phường / Xã / Đặc khu</th><th>Phân loại</th><th>Tỉnh / Thành phố</th><th>Quận / Huyện cũ</th><th>Sáp nhập từ</th><th>Địa hình / ODA</th></tr></thead>
            <tbody>
              {(data.items || []).map(w => (
                <tr key={w.code} className="clickable" onClick={() => setOpenCode(w.provinceCode)}>
                  <td className="mono"><b>{w.code}</b></td>
                  <td><b>{w.name}</b></td>
                  <td><span className={`badge ${w.kind === 'Đặc khu' ? 'warning' : 'info'}`}>{w.kind}</span></td>
                  <td><b>{w.provinceName}</b> <span className="muted">({w.region})</span></td>
                  <td className="muted">{w.oldDistrict || '—'}</td>
                  <td className="muted">{w.mergedFrom || '—'}</td>
                  <td>
                    <span className="badge secondary">{w.geographyTier || 'Đô thị'}</span>
                    {w.isRemoteOda && <span className="badge warning" style={{ marginLeft: 4 }}>ODA</span>}
                  </td>
                </tr>
              ))}
              {(!data.items || data.items.length === 0) && <tr><td colSpan={7} className="muted center" style={{ padding: 24 }}>Không có phường/xã phù hợp.</td></tr>}
            </tbody>
          </table>
        </div>
        <Pagination page={data.page} pageSize={pageSize} total={data.total} onPageChange={setPage} onPageSizeChange={s => { setPageSize(s); setPage(1) }} />
      </div>
      <ProvinceDrawer code={openCode} onClose={() => setOpenCode(null)} onJumpDistance={c => { setOpenCode(null); navigate('/distance?from=' + c) }} />
    </>
  )
}

export function Hierarchy() {
  const [tree, setTree] = useState(null)
  const [err, setErr] = useState(null)
  const [region, setRegion] = useState('')
  const [q, setQ] = useState('')
  const [expanded, setExpanded] = useState({})
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [openCode, setOpenCode] = useState(null)
  const navigate = useNavigate()

  useEffect(() => {
    api.hierarchy()
      .then(r => { setTree(r.data); setErr(null) })
      .catch(e => setErr(e.message))
  }, [])

  const flatProvinces = useMemo(() => {
    if (!tree?.regions) return []
    const k = q.trim().toLowerCase()
    return tree.regions
      .filter(r => !region || r.region === region)
      .flatMap(r => r.provinces.map(p => ({ ...p, region: r.region })))
      .filter(p => !k || `${p.code} ${p.name} ${(p.oldUnits || []).join(' ')}`.toLowerCase().includes(k))
  }, [tree, region, q])

  useEffect(() => { setPage(1) }, [region, q, pageSize])
  const paged = useMemo(() => {
    const start = (page - 1) * pageSize
    return flatProvinces.slice(start, start + pageSize)
  }, [flatProvinces, page, pageSize])

  useVinaPageExport({
    title: 'Cây Phân cấp Hành chính 2 Cấp & Đơn vị Cũ',
    onExportExcel: () => exportCurrentTable(
      'xlsx',
      'Cây Phân cấp Hành chính 2 Cấp VN 2025',
      ['Mã tỉnh', 'Tỉnh / Thành phố', 'Vùng', 'Trung tâm HC', 'Đơn vị tiền thân (63 tỉnh)', 'Số Phường/Xã'],
      flatProvinces.map(p => [p.code, p.name, p.region, p.adminCenter || '', (p.oldUnits || []).join(', '), p.wardsCount ?? (p.wards || []).length]),
      'PhanCap2Cap'
    ),
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'CÂY PHÂN CẤP HÀNH CHÍNH 2 CẤP & ĐƠN VỊ CŨ',
      ['Mã', 'Tỉnh / Thành phố', 'Vùng', 'Trung tâm HC', 'Đơn vị tiền thân', 'Phường/Xã'],
      flatProvinces.map(p => [p.code, p.name, p.region, p.adminCenter || '', (p.oldUnits || []).join(', '), p.wardsCount ?? (p.wards || []).length])
    )
  }, [flatProvinces])

  if (err) return <Flash msg={{ ok: false, text: err }} />
  if (!tree) return <div className="card"><p className="muted">Đang tải cây hành chính…</p></div>

  const toggleExpand = (code) => setExpanded(prev => ({ ...prev, [code]: !prev[code] }))

  return (
    <>
      <div className="toolbar">
        <div>
          <h1>Cây Phân cấp Hành chính ({tree.country})</h1>
          <div className="muted">{tree.model} · Tổng {tree.totalProvinces} tỉnh/TP và {tree.totalWards} phường/xã/hub. Mở rộng từng dòng để xem đơn vị con.</div>
        </div>
        <div className="sp" />
        <select style={{ maxWidth: 160 }} value={region} onChange={e => setRegion(e.target.value)}>
          <option value="">— Tất cả vùng —</option>
          {REGIONS.map(r => <option key={r} value={r}>Miền {r}</option>)}
        </select>
        <input style={{ maxWidth: 220 }} placeholder="Lọc tỉnh hoặc tỉnh cũ…" value={q} onChange={e => setQ(e.target.value)} />
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap" style={{ border: 'none' }}>
          <table>
            <thead><tr><th style={{ width: 42 }}></th><th>Mã</th><th>Tỉnh / Thành phố</th><th>Vùng</th><th>Trung tâm HC</th><th>Đơn vị tiền thân (63 tỉnh)</th><th className="right">Phường/Xã</th><th className="right">Chi tiết</th></tr></thead>
            <tbody>
              {paged.map(p => {
                const isOpen = Boolean(expanded[p.code])
                return (
                  <React.Fragment key={p.code}>
                    <tr className="clickable" onClick={() => toggleExpand(p.code)}>
                      <td className="center"><button type="button" className="btn xs ghost" onClick={e => { e.stopPropagation(); toggleExpand(p.code) }}>{isOpen ? '▾' : '▸'}</button></td>
                      <td className="mono"><b>{p.code}</b></td>
                      <td><b>{p.name}</b> <span className="muted">({p.kind})</span></td>
                      <td>Miền {p.region}</td>
                      <td>{p.adminCenter || '—'}</td>
                      <td className="muted">{(p.oldUnits || []).join(', ')}</td>
                      <td className="right tnum"><b>{p.wardsCount}</b></td>
                      <td className="right"><button type="button" className="btn xs ghost" onClick={e => { e.stopPropagation(); setOpenCode(p.code) }}>Ranh giới</button></td>
                    </tr>
                    {isOpen && (
                      <tr className="subrow">
                        <td colSpan={8}>
                          <div style={{ fontWeight: 700, marginBottom: 6, color: 'var(--brand)' }}>Đơn vị cơ sở trực thuộc {p.name} ({(p.wards || []).length}):</div>
                          <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
                            {(p.wards || []).map(w => (
                              <span key={w.code} className="pill">
                                <span className="mono">{w.code}</span> {w.name}
                                {w.oldDistrict && <span className="muted">({w.oldDistrict})</span>}
                              </span>
                            ))}
                            {(!p.wards || p.wards.length === 0) && <span className="muted">Chưa có phường/xã con.</span>}
                          </div>
                        </td>
                      </tr>
                    )}
                  </React.Fragment>
                )
              })}
              {paged.length === 0 && <tr><td colSpan={8} className="muted center" style={{ padding: 24 }}>Không có dữ liệu phù hợp.</td></tr>}
            </tbody>
          </table>
        </div>
        <Pagination page={page} pageSize={pageSize} total={flatProvinces.length} onPageChange={setPage} onPageSizeChange={setPageSize} />
      </div>
      <ProvinceDrawer code={openCode} onClose={() => setOpenCode(null)} onJumpDistance={c => { setOpenCode(null); navigate('/distance?from=' + c) }} />
    </>
  )
}
