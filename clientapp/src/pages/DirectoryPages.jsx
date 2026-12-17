import React, { useEffect, useMemo, useState } from 'react'
import { NavLink, useNavigate } from 'react-router-dom'
import { api, downloadExport, exportCurrentTable, REGIONS } from '../api'
import { BoundaryPreview, DetailDrawer, EnterpriseBarChart, EnterpriseDonutChart, Icon, Pagination } from '../components/EnterprisePrimitives'
import { VinaWorkflowMap, useVinaPageExport } from '../vinacore-ui/index.js'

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

export function Dashboard() {
  const [d, setD] = useState(null)
  const [provs, setProvs] = useState([])
  const [gates, setGates] = useState([])
  const [counts, setCounts] = useState({ dealers: 24, zones: 6, leadTimes: 0 })
  const [err, setErr] = useState(null)
  const [openCode, setOpenCode] = useState(null)
  const navigate = useNavigate()

  useEffect(() => {
    Promise.all([
      api.dashboard(),
      api.provinces(),
      api.borderGates({ page: 1, pageSize: 100 }),
      api.dealers({ page: 1, pageSize: 1 }).catch(() => ({ data: { total: 24 } })),
      api.freightZones({ page: 1, pageSize: 1 }).catch(() => ({ data: { total: 6 } })),
      api.leadTimes({ page: 1, pageSize: 1 }).catch(() => ({ data: { total: 0 } }))
    ])
      .then(([dashR, provR, gateR, dealR, zoneR, ltR]) => {
        setD(dashR.data)
        setProvs(provR.data || [])
        setGates(gateR.data?.items || [])
        setCounts({
          dealers: dealR.data?.total ?? 24,
          zones: zoneR.data?.total ?? (dashR.data?.freightZones || 6),
          leadTimes: ltR.data?.total ?? (dashR.data?.leadTimes || 0)
        })
      })
      .catch(e => setErr(e.message))
  }, [])

  useVinaPageExport({
    title: 'Tổng quan Địa giới & Hạ tầng Logistics VN 2025',
    onExportExcel: () => downloadExport(api.exportExcelUrl(), 'MiniGeo-DiaGioi-2025.xlsx'),
    onExportPdf: () => downloadExport(api.exportPdfUrl(), 'MiniGeo-DiaGioi-2025.pdf')
  }, [])

  if (err) return <Flash msg={{ ok: false, text: `Lỗi tải dữ liệu tổng quan: ${err}` }} />
  if (!d) return <div className="card"><p className="muted">Đang tải dữ liệu hành chính & logistics 2025…</p></div>

  const byRegion = REGIONS.map(reg => ({ label: `Miền ${reg}`, value: provs.filter(p => p.region === reg).length }))
  const kindSlices = [
    { label: 'TP Trung ương', value: d.cities, color: '#0369a1' },
    { label: 'Tỉnh', value: Math.max(0, d.provinces - d.cities), color: '#0ea5e9' }
  ]

  const congestedGates = gates.filter(g => g.operationalState !== 'NormalOpen').length
  const workflowSteps = [
    {
      id: 'b1', stepNo: 1, phase: 'input',
      title: 'Danh mục Tỉnh/Huyện/Xã & Sáp nhập 34 Tỉnh',
      subtitle: 'Cây hành chính 2 cấp VN 2025, ranh giới GeoJSON & mã CQT TT78',
      role: 'Quản trị',
      count: `${d.provinces} tỉnh`,
      status: 'ok',
      to: '/provinces'
    },
    {
      id: 'b2', stepNo: 2, phase: 'input',
      title: 'Chuẩn hóa Địa chỉ & Hàng đợi Ngoại lệ',
      subtitle: 'Ánh xạ 63↔34 tỉnh thành, chuẩn hóa Batch & xử lý địa chỉ ngoại lệ',
      role: 'Vận hành',
      count: `${d.oldMapped} ánh xạ`,
      status: 'ok',
      to: '/convert?tab=exceptions',
      passLabel: 'Khớp 34 tỉnh → Mạng lưới ĐL',
      passRoute: '/dealer-locator',
      failLabel: 'Ngoại lệ → Xử lý chuyển đổi',
      failRoute: '/convert?tab=exceptions'
    },
    {
      id: 'b3', stepNo: 3, phase: 'process',
      title: 'Cửa khẩu, Cảng biển ICD & Hub Logistics',
      subtitle: 'Quản trị Hữu Nghị, Tân Thanh, Móng Cái, Lào Cai, Cát Lái, Hải Phòng',
      role: 'Logistics',
      count: d.borderGates || gates.length,
      countLabel: 'cổng/hub',
      status: 'ok',
      to: '/border-gates'
    },
    {
      id: 'b4', stepNo: 4, phase: 'process',
      title: 'Mạng lưới 24 Đại lý & Bản đồ Định vị',
      subtitle: 'Định vị GPS Haversine, Geo-Fence bán kính & điều phối showroom 3S',
      role: 'Kinh doanh',
      count: counts.dealers,
      countLabel: 'đại lý',
      status: 'ok',
      to: '/dealer-locator'
    },
    {
      id: 'b5', stepNo: 5, phase: 'approve',
      title: 'Giám sát Tắc biên & Tự động Đổi tuyến',
      subtitle: 'Phát hiện ùn tắc cửa khẩu (+24h) & kích hoạt Auto-Reroute tức thời',
      role: 'Điều phối',
      count: congestedGates,
      countLabel: 'tắc biên',
      pendingCount: congestedGates,
      status: congestedGates > 0 ? 'warn' : 'ok',
      to: '/border-gates?tab=reroute',
      passLabel: 'Thông tuyến → Biểu cước ODA',
      passRoute: '/freight-zones',
      failLabel: 'Tắc biên → Báo giá Đổi tuyến',
      failRoute: '/estimator'
    },
    {
      id: 'b6', stepNo: 6, phase: 'finance',
      title: 'Biểu cước Vùng sâu/Hải đảo & ODA',
      subtitle: 'Phân vùng cước Z1–Z6, hệ số DIM, BAF %, phụ phí ODA & tính cước',
      role: 'Kế toán',
      count: `${counts.zones} Zone`,
      status: 'ok',
      to: '/freight-zones'
    },
    {
      id: 'b7', stepNo: 7, phase: 'done',
      title: 'Heatmap Lead-Time 34×34 & Rủi ro Lưu bãi',
      subtitle: 'Ma trận Lead-Time 34×34 tỉnh, giờ Cut-off & cảnh báo lưu kho bãi',
      role: 'Quản lý',
      count: `${counts.leadTimes} tuyến`,
      status: 'ok',
      to: '/lead-times?tab=heatmap'
    }
  ]

  return (
    <>
      <VinaWorkflowMap
        title="Bản đồ Luồng Địa giới 34 Tỉnh, Cửa khẩu & Mạng lưới Đại lý (7 Bước)"
        subtitle="Lọc theo vai trò phụ trách hoặc nhấp vào từng bước để mở ngay màn hình chuẩn hóa, tắc biên, biểu cước hay Heatmap 34×34."
        steps={workflowSteps}
        activeStepId="b1"
        onSelectStep={(step) => {
          const target = step?.route || step?.to
          if (target) navigate(target)
        }}
      />

      <div className="toolbar">
        <div>
          <h1>Tổng quan Địa giới & Hạ tầng Logistics VN 2025</h1>
          <div className="muted">Danh mục 2 cấp (34 Tỉnh/TP → Phường/Xã/Đặc khu), ánh xạ 63↔34, Cửa khẩu, Phân vùng Giá cước & Ma trận Lead-Time.</div>
        </div>
        <div className="sp" />
      </div>

      <div className="kpi-grid">
        <div className="kpi"><div className="kpi-top"><span className="kpi-label">Tổng ĐVHC Cấp tỉnh</span><span className="kpi-icon"><Icon name="globe" /></span></div><div className="kpi-val">{d.provinces}</div><div className="kpi-sub"><span>TP TW: {d.cities} · Tỉnh: {Math.max(0, d.provinces - d.cities)}</span><span className="delta-up">VN 2025</span></div></div>
        <div className="kpi"><div className="kpi-top"><span className="kpi-label">Phường / Xã / Đặc khu</span><span className="kpi-icon"><Icon name="list" /></span></div><div className="kpi-val">{d.wards.toLocaleString('vi-VN')}</div><div className="kpi-sub"><span>Ánh xạ tỉnh cũ: {d.oldMapped}</span></div></div>
        <div className="kpi"><div className="kpi-top"><span className="kpi-label">Cửa khẩu, Cảng & Hub</span><span className="kpi-icon"><Icon name="gate" /></span></div><div className="kpi-val" style={{ color: 'var(--brand)' }}>{d.borderGates || gates.length}</div><div className="kpi-sub"><span>Cảnh báo ùn tắc: <b style={{ color: d.congestedGates > 0 ? 'var(--warn)' : 'var(--ok)' }}>{d.congestedGates || 0}</b></span></div></div>
        <div className="kpi"><div className="kpi-top"><span className="kpi-label">Vùng cước & Lead-Time</span><span className="kpi-icon"><Icon name="truck" /></span></div><div className="kpi-val">{d.freightZones || 0} / {d.leadTimes || 0}</div><div className="kpi-sub"><span>Zone Z1–Z6 & Tuyến SLA</span></div></div>
      </div>

      <div className="charts-grid">
        <div className="card"><div className="card-header"><h2 className="card-title">Phân bổ Tỉnh/Thành theo 3 Vùng miền</h2><span className="muted">Tổng {provs.length} đơn vị</span></div><EnterpriseBarChart data={byRegion} /></div>
        <div className="card"><div className="card-header"><h2 className="card-title">Cơ cấu Tỉnh & TP Trung ương</h2><span className="muted">Tỷ trọng 2025</span></div><EnterpriseDonutChart slices={kindSlices} centerLabel="Cấp tỉnh" /></div>
      </div>

      <div className="split-grid">
        <div className="card">
          <div className="card-header"><h2 className="card-title">Tỉnh / TP trọng điểm (Nhấp để xem chi tiết)</h2><NavLink to="/provinces" className="btn xs ghost">Xem 34 tỉnh →</NavLink></div>
          <div className="table-wrap">
            <table><thead><tr><th>Mã</th><th>Tỉnh / Thành phố</th><th>Loại</th><th>CQT</th><th className="right">Diện tích (km²)</th></tr></thead>
              <tbody>{provs.slice(0, 8).map(p => (
                <tr key={p.code} className="clickable" onClick={() => setOpenCode(p.code)}>
                  <td className="mono"><b>{p.code}</b></td><td><b>{p.name}</b></td>
                  <td><span className={`badge ${p.kind.includes('Thành phố') ? 'primary' : 'secondary'}`}>{p.kind}</span></td>
                  <td className="mono">{p.taxAuthorityCode || '—'}</td>
                  <td className="right tnum">{p.areaKm2?.toLocaleString('vi-VN') || '—'}</td>
                </tr>))}
              </tbody>
            </table>
          </div>
        </div>

        <div className="card">
          <div className="card-header">
            <h2 className="card-title">Trạng thái Cửa khẩu & Cảng biển Live</h2>
            <div style={{ display: 'flex', gap: 6 }}>
              <NavLink to="/estimator" className="btn xs">Tính cước</NavLink>
              <NavLink to="/border-gates" className="btn xs ghost">Điều phối →</NavLink>
            </div>
          </div>
          <div className="table-wrap">
            <table><thead><tr><th>Mã</th><th>Tên Cửa khẩu / Cảng</th><th>Trạng thái</th><th className="right">Thông quan</th></tr></thead>
              <tbody>{gates.slice(0, 8).map(g => (
                <tr key={g.code}>
                  <td className="mono"><b>{g.code}</b></td>
                  <td><b>{g.name}</b><div className="muted">{g.gateType} · {g.provinceName}</div></td>
                  <td><span className={`badge ${stateBadgeClass(g.operationalState)}`}>{g.operationalState}</span></td>
                  <td className="right tnum">{g.avgClearanceHours}h{g.congestionDelayHours > 0 ? ` (+${g.congestionDelayHours}h)` : ''}</td>
                </tr>))}
              </tbody>
            </table>
          </div>
        </div>
      </div>
      <ProvinceDrawer code={openCode} onClose={() => setOpenCode(null)} onJumpDistance={c => { setOpenCode(null); navigate('/distance?from=' + c) }} />
    </>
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
