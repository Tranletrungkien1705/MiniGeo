import React, { useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react'
import { NavLink, useLocation, useSearchParams } from 'react-router-dom'
import { api, exportCurrentTable } from '../api'
import { Pagination } from '../components/EnterprisePrimitives'
import { Flash, ProvinceDrawer } from './DirectoryPages'
import { useVinaPageExport } from '../vinacore-ui'
import './geo-search-workspace.css'

export function Search() {
  const [q, setQ] = useState('')
  const [hits, setHits] = useState([])
  const [auto, setAuto] = useState([])
  const [addr, setAddr] = useState('')
  const [lookupRes, setLookupRes] = useState(null)
  const [err, setErr] = useState(null)
  const [openCode, setOpenCode] = useState(null)
  const queryGeneration = useRef(0)
  const lookupGeneration = useRef(0)

  useEffect(() => () => { queryGeneration.current++; lookupGeneration.current++ }, [])

  const onType = async (val) => {
    const generation = ++queryGeneration.current
    setQ(val); setAuto([]); setHits([]); setErr(null); setOpenCode(null)
    if (!val.trim()) return
    try {
      const r = await api.autocomplete(val.trim(), 8)
      if (generation === queryGeneration.current) setAuto(r.data || [])
    } catch (e) { if (generation === queryGeneration.current) setErr(e.message) }
  }

  const doSearch = async () => {
    const generation = ++queryGeneration.current
    setAuto([]); setHits([]); setErr(null); setOpenCode(null)
    if (!q.trim()) return
    try {
      const r = await api.search(q.trim())
      if (generation === queryGeneration.current) setHits(r.data || [])
    } catch (e) { if (generation === queryGeneration.current) setErr(e.message) }
  }

  const changeAddress = (val) => {
    lookupGeneration.current++
    setAddr(val); setLookupRes(null); setErr(null)
  }
  const doLookup = async () => {
    const generation = ++lookupGeneration.current
    setLookupRes(null); setErr(null)
    if (!addr.trim()) return
    try {
      const r = await api.lookup(addr.trim())
      if (generation === lookupGeneration.current) setLookupRes(r.data)
    } catch (e) { if (generation === lookupGeneration.current) setErr(e.message) }
  }

  const lookupScore = Number.isFinite(lookupRes?.confidenceScore) && lookupRes.confidenceScore >= 0 && lookupRes.confidenceScore <= 1
    ? Math.round(lookupRes.confidenceScore * 100) + '%'
    : 'Chưa xác định'

  useVinaPageExport({
    title: 'Tìm kiếm & Chuẩn hóa Địa chỉ 2025',
    onExportExcel: () => exportCurrentTable(
      'xlsx',
      'Kết quả Tìm kiếm và Chuẩn hóa Địa chỉ 2025',
      ['Loại', 'Tên đơn vị', 'Chi tiết', 'Mã tỉnh'],
      hits.length > 0
        ? hits.map(h => [h.type, h.name, h.detail, h.code || '—'])
        : auto.length > 0
          ? auto.map(a => [a.level, a.label, a.subLabel, a.code || '—'])
          : lookupRes
            ? [['AddressLookup', lookupRes.canonicalAddress || addr, lookupRes.note || '', lookupRes.provinceCode || '—']]
            : [['Gợi ý', q || addr, 'Chưa có kết quả tìm kiếm', '—']],
      'TimKiemDiaChi'
    ),
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'TÌM KIẾM & CHUẨN HÓA ĐỊA CHỈ 2025',
      ['Loại', 'Tên đơn vị', 'Chi tiết', 'Mã tỉnh'],
      hits.length > 0
        ? hits.map(h => [h.type, h.name, h.detail, h.code || '—'])
        : auto.length > 0
          ? auto.map(a => [a.level, a.label, a.subLabel, a.code || '—'])
          : lookupRes
            ? [['AddressLookup', lookupRes.canonicalAddress || addr, lookupRes.note || '', lookupRes.provinceCode || '—']]
            : [['Gợi ý', q || addr, 'Chưa có kết quả tìm kiếm', '—']]
    )
  }, [hits, auto, lookupRes, q, addr])

  return (
    <section className="geo-search-workspace">
      <div className="toolbar geo-search-head">
        <div><h1>Tìm kiếm & Chuẩn hóa địa chỉ 2025</h1><div className="muted">Tra cứu tên và mã địa danh trong danh mục; địa chỉ hệ thống trả về là gợi ý tham chiếu, cần đối chiếu địa giới theo thời điểm trước khi sử dụng.</div></div>
        <div className="sp" />
      </div>
      {err && <Flash msg={{ ok: false, text: err }} onDismiss={() => setErr(null)} />}

      <div className="charts-grid geo-search-board">
        <div className="card geo-search-card geo-search-query">
          <div className="card-header"><h2 className="card-title">Tìm kiếm & Autocomplete</h2></div>
          <div className="geo-search-input-row" style={{ display: 'flex', gap: 8 }}>
            <input aria-label="Tên hoặc mã địa danh" value={q} onChange={e => onType(e.target.value)} placeholder="Nhập tên tỉnh, mã GSO, phường/xã, quận cũ…" onKeyDown={e => e.key === 'Enter' && doSearch()} />
            <button type="button" className="btn" disabled={!q.trim()} onClick={doSearch}>Tìm</button>
          </div>
          {auto.length > 0 && (
            <div className="geo-search-suggestions" style={{ marginTop: 10, border: '1px solid var(--border)', borderRadius: 8, overflow: 'hidden' }}>
              {auto.map((a, i) => (
                <div key={i} className="clickable geo-search-suggestion" style={{ padding: '8px 12px', borderBottom: '1px solid #f1f5f9', display: 'flex', justifyContent: 'space-between', cursor: 'pointer' }}
                  onClick={() => a.code && setOpenCode(a.code)}>
                  <div><b>{a.label}</b><div className="muted">{a.subLabel}</div></div>
                  <span className="badge info">{a.level}</span>
                </div>
              ))}
            </div>
          )}
        </div>

        <div className="card geo-search-card geo-search-address">
          <div className="card-header"><h2 className="card-title">Chuẩn hóa Địa chỉ (Address Lookup)</h2></div>
          <div className="geo-search-input-row" style={{ display: 'flex', gap: 8 }}>
            <input aria-label="Địa chỉ cần đối chiếu" value={addr} onChange={e => changeAddress(e.target.value)} placeholder="Nhập địa chỉ cần đối chiếu, ghi rõ tỉnh/thành nếu biết" onKeyDown={e => e.key === 'Enter' && doLookup()} />
            <button type="button" className="btn" disabled={!addr.trim()} onClick={doLookup}>Chuẩn hóa</button>
          </div>
          {lookupRes && (
            <div className="geo-search-result" data-match={lookupRes.ok === true ? 'suggested' : 'unmatched'}>
              {lookupRes.ok === true ? (
                <>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8 }}>
                    <span className="muted">Địa chỉ hệ thống gợi ý:</span>
                    <span className="badge info geo-search-score">Điểm khớp tham chiếu: {lookupScore}</span>
                  </div>
                  <div style={{ fontWeight: 800, fontSize: 15, margin: '4px 0' }}>{typeof lookupRes.canonicalAddress === 'string' && lookupRes.canonicalAddress.trim() ? lookupRes.canonicalAddress : 'Chưa có địa chỉ gợi ý'}</div>
                  <div className="muted">
                    {lookupRes.note} · Mã CQT ghi kèm: <b className="mono">{lookupRes.taxAuthorityCode || '—'}</b> · Zone ghi kèm: <b className="mono">{lookupRes.defaultZoneCode || '—'}</b>
                  </div>
                </>
              ) : <div>{lookupRes.note || 'Chưa có kết quả gợi ý địa chỉ.'}</div>}
            </div>
          )}
        </div>
      </div>

      <div className="card geo-search-results-table" style={{ padding: 0 }}>
        <div className="table-wrap" style={{ border: 'none' }}>
          <table><thead><tr><th>Loại</th><th>Tên đơn vị</th><th>Chi tiết</th><th>Mã tỉnh</th></tr></thead>
            <tbody>{hits.map((h, i) => (
              <tr key={i} className="clickable" onClick={() => h.code && setOpenCode(h.code)}>
                <td><span className="badge primary">{h.type}</span></td><td><b>{h.name}</b></td><td className="muted">{h.detail}</td><td className="mono">{h.code || '—'}</td>
              </tr>))}
              {hits.length === 0 && <tr><td colSpan={4} className="muted center" style={{ padding: 20 }}>Nhập từ khóa và nhấn Tìm để liệt kê kết quả.</td></tr>}
            </tbody>
          </table>
        </div>
      </div>
      <ProvinceDrawer code={openCode} onClose={() => setOpenCode(null)} />
    </section>
  )
}

export function Convert() {
  const [sp, setSp] = useSearchParams()
  const initTab = sp.get('tab')
  const [tab, setTabState] = useState(
    initTab === 'newToOld' || initTab === 'batch' || initTab === 'exceptions' ? initTab : 'oldToNew'
  )
  const setTab = (next) => {
    setTabState(next)
    setSp({ tab: next }, { replace: true })
  }
  useEffect(() => {
    const t = sp.get('tab')
    setTabState(t === 'newToOld' || t === 'batch' || t === 'exceptions' ? t : 'oldToNew')
  }, [sp])
  const [oldQuery, setOldQuery] = useState('Vĩnh Phúc')
  const [oldList, setOldList] = useState([])
  const [selectedConvert, setSelectedConvert] = useState(null)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)

  const [provs, setProvs] = useState([])
  const [selectedNewCode, setSelectedNewCode] = useState('79')
  const [newDetail, setNewDetail] = useState(null)

  const [batchText, setBatchText] = useState(
    'Phường Sài Gòn, Quận 1, Bình Dương\n' +
    'phuong thu dau mot, tinh binh duong\n' +
    'TP. Vĩnh Yên, Vĩnh Phúc\n' +
    'Phường Hội An, Quảng Nam\n' +
    'Đặc khu Phú Quốc, Kiên Giang\n' +
    'Cửa khẩu Hữu Nghị, Lạng Sơn'
  )
  const [batchRes, setBatchRes] = useState(null)
  const [exceptions, setExceptions] = useState([
    { id: 1, rawAddress: 'KCN VSIP 1, Thuận An, Bình Dương (cũ)', reason: 'Trùng tên huyện sáp nhập 2025', targetCode: '79', status: 'Pending' },
    { id: 2, rawAddress: 'Phường Tam Kỳ, TP Tam Kỳ, Quảng Nam', reason: 'Chưa gắn mã CQT mới', targetCode: '48', status: 'Pending' },
    { id: 3, rawAddress: 'Ấp Bãi Thơm, Phú Quốc, Kiên Giang', reason: 'Vùng hải đảo ODA — cần xác nhận Zone', targetCode: '89', status: 'Pending' },
    { id: 4, rawAddress: 'Xã Đồng Đăng, Cao Lộc, Lạng Sơn', reason: 'Địa bàn cửa khẩu quốc tế', targetCode: '20', status: 'Pending' }
  ])
  const [err, setErr] = useState(null)

  const loadOldList = async (q = '') => {
    try {
      const r = await api.resolveOldToNew(q)
      setOldList(r.data || [])
      setErr(null)
    } catch (e) { setErr(e.message) }
  }

  const doConvert = async (val) => {
    const q = (val ?? oldQuery).trim()
    if (!q) return
    try {
      const r = await api.convert(q)
      setSelectedConvert(r.data)
      setErr(null)
    } catch (e) {
      setErr(e.message)
      setSelectedConvert(null)
    }
  }

  const loadNewDetail = async (code) => {
    if (!code) return
    try {
      const r = await api.resolveNewToOld(code)
      setNewDetail(r.data)
      setErr(null)
    } catch (e) { setErr(e.message) }
  }

  const runBatch = async () => {
    const lines = batchText.split(/\r?\n/).map(s => s.trim()).filter(Boolean)
    if (!lines.length) { setErr('Cần nhập ít nhất 1 dòng địa chỉ để chuẩn hóa.'); return }
    try {
      const r = await api.lookupBatch(lines)
      setBatchRes(r.data)
      const lowConf = (r.data?.results || []).filter(x => !x.ok || (x.confidenceScore || 0) < 0.85)
      if (lowConf.length > 0) {
        setExceptions(prev => [
          ...lowConf.map((x, idx) => ({
            id: Date.now() + idx,
            rawAddress: x.input,
            reason: x.ok ? `Độ tin cậy thấp (${Math.round((x.confidenceScore || 0) * 100)}%)` : (x.note || 'Không khớp địa danh'),
            targetCode: x.provinceCode || '79',
            status: 'Pending'
          })),
          ...prev
        ])
      }
      setErr(null)
    } catch (e) { setErr(e.message) }
  }

  const resolveException = async (ex) => {
    try {
      const r = await api.lookup(ex.rawAddress).catch(() => ({ data: null }))
      const matched = provs.find(p => p.code === ex.targetCode)
      const canonical = r?.data?.canonicalAddress || (matched ? `${ex.rawAddress} → [${matched.code}] ${matched.name}` : ex.rawAddress)
      setExceptions(prev => prev.map(item => item.id === ex.id ? {
        ...item,
        status: 'Resolved',
        resolvedAddress: canonical,
        targetCode: r?.data?.provinceCode || ex.targetCode
      } : item))
    } catch (e) { setErr(e.message) }
  }

  useEffect(() => {
    loadOldList('')
    doConvert('Vĩnh Phúc')
    api.provinces().then(r => setProvs(r.data || [])).catch(e => setErr(e.message))
    loadNewDetail('79')
  }, [])

  const filteredOld = useMemo(() => {
    const q = oldQuery.trim().toLowerCase()
    if (!q) return oldList
    return oldList.filter(o => `${o.oldCode} ${o.oldName} ${o.newCode} ${o.newProvince} ${o.taxAuthorityCode || ''}`.toLowerCase().includes(q))
  }, [oldList, oldQuery])

  useEffect(() => { setPage(1) }, [oldQuery, pageSize])
  const pagedOld = useMemo(() => {
    const start = (page - 1) * pageSize
    return filteredOld.slice(start, start + pageSize)
  }, [filteredOld, page, pageSize])

  const selectedOldDetail = useMemo(() => {
    if (!selectedConvert) return null
    return oldList.find(o => o.oldCode === selectedConvert.oldCode || o.oldName === selectedConvert.oldName) || null
  }, [oldList, selectedConvert])

  useVinaPageExport({
    title: tab === 'oldToNew' ? 'Bảng Chuyển đổi 63 Tỉnh cũ sang 34 Tỉnh mới'
      : tab === 'newToOld' ? 'Tra cứu 34 Tỉnh mới & Đơn vị Tiền thân'
      : tab === 'batch' ? 'Kết quả Chuẩn hóa Địa chỉ Hàng loạt'
      : 'Hàng đợi Ngoại lệ Chuẩn hóa Địa chỉ',
    onExportExcel: () => {
      if (tab === 'oldToNew') return exportCurrentTable('xlsx', 'Chuyển đổi 63 Tỉnh cũ sang 34 Tỉnh mới', ['Mã GSO cũ', 'Tỉnh / Thành cũ', 'Mã 2025', 'Tỉnh / TP Mới', 'Vùng', 'Trung tâm HC', 'Mã CQT', 'Trạng thái'], filteredOld.map(o => [o.oldCode || '—', o.oldName, o.newCode, o.newProvince, o.region, o.adminCenter || '—', o.taxAuthorityCode || '—', o.isMerged ? 'Hợp nhất' : 'Giữ nguyên']), 'ChuyenDoi63_34')
      if (tab === 'newToOld') return exportCurrentTable('xlsx', `Phường Xã trực thuộc ${newDetail?.name || selectedNewCode}`, ['Mã', 'Tên đơn vị', 'Quận/Huyện cũ', 'Loại'], (newDetail?.wards || []).map(w => [w.code, w.name, w.oldDistrict || '—', w.kind]), 'TienThan2025')
      if (tab === 'batch') return exportCurrentTable('xlsx', 'Kết quả Chuẩn hóa Địa chỉ Hàng loạt', ['Địa chỉ gốc', 'Địa chỉ chuẩn VN 2025', 'Mã tỉnh', 'Mã CQT', 'Zone', 'Tin cậy %', 'Ghi chú'], (batchRes?.results || []).map(r => [r.input, r.canonicalAddress || '—', r.provinceCode || '—', r.taxAuthorityCode || '—', r.defaultZoneCode || '—', Math.round((r.confidenceScore || 0) * 100), r.note || '']), 'BatchLookup')
      return exportCurrentTable('xlsx', 'Hàng đợi Ngoại lệ Chuẩn hóa Địa chỉ', ['Địa chỉ gốc', 'Nguyên nhân', 'Mã tỉnh đích', 'Trạng thái', 'Địa chỉ chuẩn hóa'], exceptions.map(ex => [ex.rawAddress, ex.reason, ex.targetCode, ex.status === 'Resolved' ? 'Đã chuẩn hóa' : 'Chờ xử lý', ex.resolvedAddress || '—']), 'NgoaiLeDiaChi')
    },
    onExportPdf: () => {
      if (tab === 'oldToNew') return exportCurrentTable('pdf', 'CHUYỂN ĐỔI 63 TỈNH CŨ ↔ 34 TỈNH MỚI (2025)', ['Mã cũ', 'Tỉnh cũ', 'Mã 2025', 'Tỉnh mới', 'Trung tâm HC', 'Mã CQT', 'Biến đổi'], filteredOld.map(o => [o.oldCode || '—', o.oldName, o.newCode, o.newProvince, o.adminCenter || '—', o.taxAuthorityCode || '—', o.isMerged ? 'Hợp nhất' : 'Giữ nguyên']))
      if (tab === 'newToOld') return exportCurrentTable('pdf', `TRỰC THUỘC ${(newDetail?.name || selectedNewCode).toUpperCase()}`, ['Mã', 'Tên đơn vị', 'Quận/Huyện cũ', 'Loại'], (newDetail?.wards || []).map(w => [w.code, w.name, w.oldDistrict || '—', w.kind]))
      if (tab === 'batch') return exportCurrentTable('pdf', 'CHUẨN HÓA ĐỊA CHỈ HÀNG LOẠT', ['Địa chỉ gốc', 'Địa chỉ chuẩn 2025', 'Mã tỉnh', 'Zone', 'Tin cậy'], (batchRes?.results || []).map(r => [r.input, r.canonicalAddress || '—', r.provinceCode || '—', r.defaultZoneCode || '—', `${Math.round((r.confidenceScore || 0) * 100)}%`]))
      return exportCurrentTable('pdf', 'HÀNG ĐỢI NGOẠI LỆ CHUẨN HÓA ĐỊA CHỈ', ['Địa chỉ gốc', 'Nguyên nhân', 'Tỉnh đích', 'Trạng thái'], exceptions.map(ex => [ex.rawAddress, ex.reason, ex.targetCode, ex.status === 'Resolved' ? 'Đã chuẩn hóa' : 'Chờ xử lý']))
    }
  }, [tab, filteredOld, newDetail, selectedNewCode, batchRes, exceptions])

  return (
    <>
      <div className="toolbar">
        <div>
          <h1>Bộ Chuyển đổi 2 chiều 63 Tỉnh cũ ↔ 34 Tỉnh mới (VN 2025)</h1>
          <div className="muted">Tra cứu mã GSO cũ/mới, mã CQT TT78, danh sách tỉnh tiền thân và chuẩn hóa địa chỉ hàng loạt kèm điểm tin cậy.</div>
        </div>
        <div className="sp" />
      </div>

      {err && <Flash msg={{ ok: false, text: err }} onDismiss={() => setErr(null)} />}

      <div className="tab-strip">
        <button type="button" className={`tab-btn ${tab === 'oldToNew' ? 'active' : ''}`} onClick={() => setTab('oldToNew')}>
          63 Tỉnh cũ → 34 Tỉnh mới (2025)
        </button>
        <button type="button" className={`tab-btn ${tab === 'newToOld' ? 'active' : ''}`} onClick={() => setTab('newToOld')}>
          34 Tỉnh mới → Tiền thân & Phường/Xã
        </button>
        <button type="button" className={`tab-btn ${tab === 'batch' ? 'active' : ''}`} onClick={() => setTab('batch')}>
          Chuẩn hóa Hàng loạt (Batch)
        </button>
        <button type="button" className={`tab-btn ${tab === 'exceptions' ? 'active' : ''}`} onClick={() => setTab('exceptions')}>
          Hàng đợi Ngoại lệ ({exceptions.filter(x => x.status === 'Pending').length})
        </button>
      </div>

      {tab === 'oldToNew' && (
        <>
          <div className="card">
            <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap', alignItems: 'flex-end' }}>
              <div style={{ flex: 1, minWidth: 250 }}>
                <label>Tìm theo Mã GSO cũ (VD: 26, 74, 49) hoặc Tên tỉnh/thành cũ</label>
                <input value={oldQuery} onChange={e => setOldQuery(e.target.value)}
                  placeholder="VD: Vĩnh Phúc, 26, Hải Dương, Bình Dương, Quảng Nam…"
                  onKeyDown={e => e.key === 'Enter' && doConvert()} />
              </div>
              <button type="button" className="btn" onClick={() => doConvert()}>Chuyển đổi ngay</button>
              <button type="button" className="btn ghost" onClick={() => setOldQuery('')}>Xem cả 63 tỉnh</button>
            </div>
            <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginTop: 12 }}>
              {['Vĩnh Phúc', '26', 'Hải Dương', 'Quảng Nam', 'Bình Dương', 'Bình Định', 'Kiên Giang', 'Hà Giang'].map(ex => (
                <button key={ex} type="button" className="btn xs ghost" onClick={() => { setOldQuery(ex); doConvert(ex) }}>{ex}</button>
              ))}
            </div>
          </div>

          {selectedConvert && (
            <div className="card" style={{ borderLeft: '5px solid var(--ok)' }}>
              <div className="muted">Kết quả ánh xạ hành chính 2025</div>
              <h2 style={{ fontSize: 19, margin: '6px 0 10px' }}>
                <span className="mono">[{selectedConvert.oldCode || '—'}]</span> {selectedConvert.oldName} → <span style={{ color: 'var(--brand)' }}>[{selectedConvert.newCode}] {selectedConvert.newProvince}</span>
              </h2>
              <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginBottom: 10 }}>
                <span className="badge primary">{selectedConvert.kind}</span>
                <span className="badge info">Vùng {selectedConvert.region}</span>
                {selectedConvert.taxAuthorityCode && <span className="badge secondary mono">CQT: {selectedConvert.taxAuthorityCode}</span>}
                {selectedConvert.defaultZoneCode && <span className="badge secondary mono">Zone: {selectedConvert.defaultZoneCode}</span>}
                {selectedConvert.adminCenter && <span className="badge success">Trung tâm HC: {selectedConvert.adminCenter}</span>}
              </div>
              {selectedOldDetail && (
                <div className="muted">
                  <b>Hợp nhất từ:</b> {(selectedOldDetail.siblings || []).map(s => `${s.oldName} (${s.oldCode})`).join(' + ')} · <b>Phường/Xã mẫu:</b> {(selectedOldDetail.wards || []).slice(0, 6).map(w => w.name).join(', ')}
                </div>
              )}
            </div>
          )}

          <div className="card" style={{ padding: 0 }}>
            <div className="table-wrap" style={{ border: 'none' }}>
              <table>
                <thead><tr><th>Mã GSO cũ</th><th>Tỉnh / Thành cũ</th><th>Mã 2025</th><th>Tỉnh / TP Mới 2025</th><th>Trung tâm HC</th><th>Mã CQT</th><th>Loại biến đổi</th><th>Hợp nhất cùng</th></tr></thead>
                <tbody>
                  {pagedOld.map(o => (
                    <tr key={o.id} className="clickable" onClick={() => { setOldQuery(o.oldName); doConvert(o.oldName) }}>
                      <td className="mono"><b>{o.oldCode || '—'}</b></td>
                      <td><b>{o.oldName}</b></td>
                      <td className="mono">{o.newCode}</td>
                      <td><b style={{ color: 'var(--brand)' }}>{o.newProvince}</b> <span className="muted">({o.region})</span></td>
                      <td>{o.adminCenter || '—'}</td>
                      <td className="mono">{o.taxAuthorityCode || '—'}</td>
                      <td><span className={`badge ${o.isMerged ? 'warning' : 'success'}`}>{o.isMerged ? 'Hợp nhất' : 'Giữ nguyên'}</span></td>
                      <td className="muted">{o.mergedFrom || '—'}</td>
                    </tr>
                  ))}
                  {pagedOld.length === 0 && <tr><td colSpan={8} className="muted center" style={{ padding: 24 }}>Không có tỉnh cũ phù hợp.</td></tr>}
                </tbody>
              </table>
            </div>
            <Pagination page={page} pageSize={pageSize} total={filteredOld.length} onPageChange={setPage} onPageSizeChange={setPageSize} />
          </div>
        </>
      )}

      {tab === 'newToOld' && (
        <>
          <div className="card">
            <div className="form-grid" style={{ alignItems: 'end' }}>
              <div>
                <label>Chọn Tỉnh / TP mới 2025 (34 đơn vị)</label>
                <select value={selectedNewCode} onChange={e => { setSelectedNewCode(e.target.value); loadNewDetail(e.target.value) }}>
                  {provs.length === 0 && <option value="">— Đang tải Tỉnh/TP —</option>}
                  {provs.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name} ({p.region})</option>)}
                </select>
              </div>
              <div>
                <button type="button" className="btn" onClick={() => loadNewDetail(selectedNewCode)}>Tra cứu tiền thân</button>
              </div>
            </div>
          </div>
          {newDetail && (
            <div className="split-grid">
              <div className="card">
                <div className="card-header"><h2 className="card-title">[{newDetail.code}] {newDetail.name}</h2><span className="badge primary">{newDetail.kind}</span></div>
                <div className="detail-kv-grid" style={{ border: '1px solid var(--border)', borderRadius: 8, overflow: 'hidden', marginBottom: 14 }}>
                  <div className="detail-kv"><div className="detail-kv-label">Trung tâm HC</div><div className="detail-kv-val">{newDetail.adminCenter || '—'}</div></div>
                  <div className="detail-kv"><div className="detail-kv-label">Mã CQT (TT78)</div><div className="detail-kv-val mono">{newDetail.taxAuthorityCode || '—'}</div></div>
                  <div className="detail-kv"><div className="detail-kv-label">Diện tích</div><div className="detail-kv-val tnum">{newDetail.areaKm2?.toLocaleString('vi-VN')} km²</div></div>
                  <div className="detail-kv"><div className="detail-kv-label">Phân vùng cước</div><div className="detail-kv-val mono">{newDetail.defaultZoneCode || '—'}</div></div>
                </div>
                <h3 style={{ fontSize: 13.5, margin: '0 0 8px' }}>Các Tỉnh/Thành cũ hợp nhất ({(newDetail.predecessors || []).length}):</h3>
                <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8 }}>
                  {(newDetail.predecessors || []).map((pr, idx) => (
                    <span key={idx} className={`badge ${pr.isSameName ? 'success' : 'warning'}`}>
                      <span className="mono">{pr.oldCode}</span> {pr.oldName}
                    </span>
                  ))}
                </div>
              </div>

              <div className="card" style={{ padding: 0 }}>
                <div className="card-header" style={{ padding: '14px 18px', marginBottom: 0 }}>
                  <h2 className="card-title">Phường / Xã / Đặc khu trực thuộc ({(newDetail.wards || []).length})</h2>
                </div>
                <div className="table-wrap" style={{ border: 'none', maxHeight: 360 }}>
                  <table>
                    <thead><tr><th>Mã</th><th>Tên đơn vị</th><th>Quận/Huyện cũ</th><th>Loại</th></tr></thead>
                    <tbody>
                      {(newDetail.wards || []).map(w => (
                        <tr key={w.code}>
                          <td className="mono">{w.code}</td>
                          <td><b>{w.name}</b></td>
                          <td className="muted">{w.oldDistrict || '—'}</td>
                          <td><span className="badge info">{w.kind}</span></td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>
            </div>
          )}
        </>
      )}

      {tab === 'batch' && (
        <>
          <div className="card">
            <div className="card-header">
              <h2 className="card-title">Chuẩn hóa Địa chỉ Hàng loạt (Mỗi dòng 1 địa chỉ, tối đa 500 dòng)</h2>
              <button type="button" className="btn" onClick={runBatch}>Chuẩn hóa danh sách</button>
            </div>
            <textarea rows={6} value={batchText} onChange={e => setBatchText(e.target.value)}
              placeholder="Nhập mỗi dòng 1 địa chỉ cũ hoặc không dấu..." />
          </div>
          {batchRes && (
            <>
              <div className="kpi-grid">
                <div className="kpi"><div className="kpi-label">Tổng số dòng</div><div className="kpi-val">{batchRes.total}</div></div>
                <div className="kpi"><div className="kpi-label">Khớp thành công</div><div className="kpi-val" style={{ color: 'var(--ok)' }}>{batchRes.matchedCount} / {batchRes.total}</div></div>
                <div className="kpi"><div className="kpi-label">Độ tin cậy TB</div><div className="kpi-val" style={{ color: 'var(--brand)' }}>{Math.round((batchRes.avgConfidence || 0) * 100)}%</div></div>
              </div>
              <div className="card" style={{ padding: 0 }}>
                <div className="table-wrap" style={{ border: 'none' }}>
                  <table>
                    <thead><tr><th>Địa chỉ gốc</th><th>Địa chỉ chuẩn VN 2025</th><th>Mã tỉnh / CQT</th><th>Zone</th><th>Tin cậy</th><th>Ghi chú</th></tr></thead>
                    <tbody>
                      {(batchRes.results || []).map((r, i) => (
                        <tr key={i}>
                          <td>{r.input}</td>
                          <td>{r.ok ? <b>{r.canonicalAddress}</b> : <span className="muted">—</span>}</td>
                          <td className="mono">{r.provinceCode ? `${r.provinceCode} · ${r.taxAuthorityCode || ''}` : '—'}</td>
                          <td className="mono">{r.defaultZoneCode || '—'}</td>
                          <td>
                            <span className={`badge ${r.confidenceScore >= 0.85 ? 'success' : r.confidenceScore >= 0.65 ? 'warning' : 'danger'}`}>
                              {Math.round((r.confidenceScore || 0) * 100)}%
                            </span>
                          </td>
                          <td className="muted">{r.note}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>
            </>
          )}
        </>
      )}
      {tab === 'exceptions' && (
        <div className="card">
          <div className="card-header">
            <div>
              <h2 className="card-title">Hàng đợi Ngoại lệ Chuẩn hóa Địa chỉ (63 Tỉnh cũ → 34 Tỉnh 2025)</h2>
              <div className="muted">Rà soát các địa chỉ thiếu quận/huyện, độ tin cậy &lt;85% hoặc địa bàn vùng sâu ODA để chốt chuẩn hóa 2 cấp</div>
            </div>
            <button type="button" className="btn ghost sm" onClick={() => setExceptions(prev => prev.map(x => ({ ...x, status: 'Resolved' })))}>
              Xác nhận tất cả
            </button>
          </div>
          <div className="table-wrap">
            <table>
              <thead><tr><th>Địa chỉ gốc ngoại lệ</th><th>Nguyên nhân</th><th>Ánh xạ Tỉnh/TP 2025</th><th>Trạng thái</th><th className="right">Xử lý</th></tr></thead>
              <tbody>
                {exceptions.map(ex => (
                  <tr key={ex.id}>
                    <td><strong>{ex.rawAddress}</strong>{ex.resolvedAddress && <div className="muted" style={{ fontSize: 11.5 }}>{ex.resolvedAddress}</div>}</td>
                    <td className="muted">{ex.reason}</td>
                    <td>
                      <select value={ex.targetCode} onChange={e => setExceptions(prev => prev.map(it => it.id === ex.id ? { ...it, targetCode: e.target.value } : it))}>
                        {provs.length === 0 && <option value="">— Đang tải Tỉnh/TP —</option>}
                        {provs.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}
                      </select>
                    </td>
                    <td><span className={`badge ${ex.status === 'Resolved' ? 'success' : 'warning'}`}>{ex.status === 'Resolved' ? 'Đã chuẩn hóa' : 'Chờ xử lý'}</span></td>
                    <td className="right">
                      <button type="button" className="btn xs" onClick={() => resolveException(ex)}>
                        {ex.status === 'Resolved' ? 'Kiểm tra lại' : 'Chuẩn hóa'}
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </>
  )
}

// Distance is a reference read, not a road route or delivery promise.
function distanceCatalogRows(data) {
  if (!Array.isArray(data)) throw new Error('Danh mục tỉnh không hợp lệ.')
  const seen = new Set()
  return data.map(row => {
    if (typeof row?.code !== 'string' || !row.code || row.code !== row.code.trim() ||
        typeof row.name !== 'string' || !row.name.trim() || seen.has(row.code))
      throw new Error('Danh mục tỉnh chưa xác minh được mã duy nhất.')
    seen.add(row.code)
    return { code: row.code, name: row.name }
  })
}

function distancePrefill(search, rows) {
  const params = new URLSearchParams(search)
  const exact = key => {
    const values = params.getAll(key)
    return values.length === 1 && rows.some(row => row.code === values[0]) ? values[0] : ''
  }
  const from = exact('from'), to = exact('to')
  return { from, to, invalid: (params.has('from') && !from) || (params.has('to') && !to) }
}

function distancePayload(data, pair) {
  const finite = x => typeof x === 'number' && Number.isFinite(x)
  const lat = x => finite(x) && x >= -90 && x <= 90
  const lng = x => finite(x) && x >= -180 && x <= 180
  if (!data || data.ok !== true || data.fromCode !== pair.from || data.toCode !== pair.to ||
      data.fromName !== pair.fromName || data.toName !== pair.toName ||
      !lat(data.fromLat) || !lng(data.fromLng) || !lat(data.toLat) || !lng(data.toLng) ||
      !finite(data.distanceKm) || data.distanceKm < 0 || !finite(data.estimatedHours) || data.estimatedHours < 0 ||
      typeof data.bearing !== 'string' || !data.bearing.trim()) return null
  if (pair.from === pair.to && (data.distanceKm !== 0 || data.estimatedHours !== 0 ||
      data.fromLat !== data.toLat || data.fromLng !== data.toLng)) return null
  return data
}

function distanceOwnerCurrent(snapshot, page, generation, selection, liveUrl, visible) {
  return Boolean(snapshot?.page && snapshot.page === page && snapshot.generation === generation &&
    page.url === liveUrl && visible && snapshot.pair.from === selection.from && snapshot.pair.to === selection.to)
}

export function Distance() {
  const [catalog, setCatalog] = useState({ status: 'loading', rows: [] })
  const [selection, setSelection] = useState({ from: '', to: '' })
  const [accepted, setAccepted] = useState(null)
  const [busy, setBusy] = useState(false)
  const [err, setErr] = useState(null)
  const [urlWarning, setUrlWarning] = useState(false)
  const loc = useLocation()
  const routeKey = loc.key + '|' + loc.pathname + loc.search + loc.hash
  const pageRef = useRef(null)
  const generation = useRef(0)
  const selectionRef = useRef({ from: '', to: '' })
  const requestRef = useRef(null)
  const acceptedRef = useRef(null)
  // HashRouter route plus the outer URL prevents an old closure acting before React commits.
  const liveUrl = () => window.location.pathname + window.location.search + window.location.hash
  const isCurrent = snapshot => distanceOwnerCurrent(snapshot, pageRef.current, generation.current,
    selectionRef.current, liveUrl(), document.visibilityState !== 'hidden')
  const invalidate = () => {
    generation.current++
    requestRef.current?.abort()
    requestRef.current = null
    acceptedRef.current = null
    setAccepted(null)
    setBusy(false)
    setErr(null)
  }

  useEffect(() => {
    let alive = true
    api.provinces().then(r => {
      if (!alive) return
      setCatalog({ status: 'ready', rows: distanceCatalogRows(r.data) })
    }).catch(() => {
      if (alive) setCatalog({ status: 'error', rows: [] })
    })
    return () => { alive = false }
  }, [])

  useLayoutEffect(() => {
    pageRef.current = { key: routeKey, url: liveUrl() }
    invalidate()
    const pref = catalog.status === 'ready' ? distancePrefill(loc.search, catalog.rows) : { from: '', to: '', invalid: false }
    selectionRef.current = { from: pref.from, to: pref.to }
    setSelection(selectionRef.current)
    setUrlWarning(pref.invalid)
    return () => {
      pageRef.current = null
      generation.current++
      requestRef.current?.abort()
      requestRef.current = null
      acceptedRef.current = null
    }
  }, [routeKey, catalog])

  useEffect(() => {
    const clear = () => invalidate()
    const hidden = () => { if (document.visibilityState === 'hidden') clear() }
    window.addEventListener('pagehide', clear)
    document.addEventListener('visibilitychange', hidden)
    return () => {
      window.removeEventListener('pagehide', clear)
      document.removeEventListener('visibilitychange', hidden)
    }
  }, [])

  const editSelection = (key, value) => {
    invalidate()
    const code = catalog.rows.some(row => row.code === value) ? value : ''
    selectionRef.current = { ...selectionRef.current, [key]: code }
    setSelection(selectionRef.current)
    setUrlWarning(false)
  }

  const calc = async e => {
    e.preventDefault()
    const page = pageRef.current
    if (!page || page.url !== liveUrl() || document.visibilityState === 'hidden' || catalog.status !== 'ready') return
    const from = catalog.rows.find(row => row.code === selectionRef.current.from)
    const to = catalog.rows.find(row => row.code === selectionRef.current.to)
    if (!from || !to || requestRef.current) return
    invalidate()
    const snapshot = { page, generation: generation.current, pair: { from: from.code, to: to.code, fromName: from.name, toName: to.name } }
    const controller = new AbortController()
    requestRef.current = controller
    setBusy(true)
    try {
      const response = await api.distance(snapshot.pair.from, snapshot.pair.to, { signal: controller.signal })
      if (!isCurrent(snapshot) || requestRef.current !== controller) return
      const data = distancePayload(response.data, snapshot.pair)
      if (!data) throw new Error('Phản hồi không khớp cặp tỉnh đã chọn.')
      const record = { snapshot, data }
      acceptedRef.current = record
      setAccepted(record)
    } catch (e) {
      if (isCurrent(snapshot) && requestRef.current === controller) setErr(e.message || 'Không tính được khoảng cách.')
    } finally {
      if (isCurrent(snapshot) && requestRef.current === controller) {
        requestRef.current = null
        setBusy(false)
      }
    }
  }

  const res = accepted && acceptedRef.current === accepted && isCurrent(accepted.snapshot) ? accepted.data : null
  const exportDistance = kind => {
    if (!accepted || acceptedRef.current !== accepted || !isCurrent(accepted.snapshot))
      throw new Error('Kết quả tuyến này không còn hiện hành. Vui lòng tính lại.')
    const row = accepted.data
    return exportCurrentTable(kind, 'Khoảng cách & phương vị Haversine',
      ['Tỉnh đi', 'Tỉnh đến', 'Khoảng cách chim bay (km)', 'Phương vị', 'Ước tính tham chiếu (giờ; ×1,18 / 62)'],
      [[row.fromName, row.toName, row.distanceKm, row.bearing, row.estimatedHours]], 'KhoangCachHaversine')
  }
  useVinaPageExport(res ? {
    screenKey: 'geo-distance', title: 'Khoảng cách & phương vị Haversine',
    onExportExcel: () => exportDistance('xlsx'), onExportPdf: () => exportDistance('pdf')
  } : null)

  const canCalculate = catalog.status === 'ready' && !!selection.from && !!selection.to && !busy
  return (
    <section className="geo-search-workspace" aria-label="Khoảng cách giữa tỉnh">
      <header className="geo-search-head">
        <h1>Khoảng cách &amp; phương vị</h1>
        <p className="muted">Chọn hai tỉnh hoặc thành phố. Kết quả là khoảng cách đường chim bay giữa tọa độ trung tâm, không phải tuyến đường bộ thực tế.</p>
      </header>
      <div className="card geo-search-card" style={{ background: 'var(--gs-paper)', border: '1px solid var(--gs-line)', borderRadius: 14 }}>
        <form onSubmit={calc} aria-busy={busy}>
          <div className="form-grid" style={{ alignItems: 'end' }}>
            <div><label htmlFor="distance-from">Từ tỉnh / thành phố</label><select id="distance-from" style={{ minHeight: 45, width: '100%' }} value={selection.from} disabled={catalog.status !== 'ready'} onChange={e => editSelection('from', e.target.value)}>
              <option value="">Chọn điểm đi</option>
              {catalog.rows.map(p => <option key={p.code} value={p.code}>{p.code} · {p.name}</option>)}
            </select></div>
            <div><label htmlFor="distance-to">Đến tỉnh / thành phố</label><select id="distance-to" style={{ minHeight: 45, width: '100%' }} value={selection.to} disabled={catalog.status !== 'ready'} onChange={e => editSelection('to', e.target.value)}>
              <option value="">Chọn điểm đến</option>
              {catalog.rows.map(p => <option key={p.code} value={p.code}>{p.code} · {p.name}</option>)}
            </select></div>
            <div><button type="submit" className="btn" style={{ width: '100%' }} disabled={!canCalculate}>Tính khoảng cách</button></div>
          </div>
        </form>
        <div className="muted" role="status" style={{ minHeight: 26, marginTop: 12 }} aria-live="polite">
          {catalog.status === 'loading' ? 'Đang tải danh mục tỉnh…'
            : catalog.status === 'error' ? 'Không xác minh được danh mục tỉnh. Vui lòng tải lại trang.'
            : catalog.rows.length === 0 ? 'Danh mục tỉnh chưa có dữ liệu.'
            : busy ? 'Đang tính khoảng cách cho cặp tỉnh đã chọn…'
            : urlWarning ? 'Mã tỉnh trong đường dẫn chưa xác minh được. Hãy chọn lại.'
            : !selection.from || !selection.to ? 'Chọn đủ điểm đi và điểm đến để tính.'
            : res ? 'Đã tính cho đúng cặp tỉnh đã chọn.' : 'Nhấn Tính khoảng cách để xem kết quả.'}
        </div>
        {err && <Flash msg={{ ok: false, text: err }} onDismiss={() => setErr(null)} />}
      </div>
      {res && (
        <div className="card geo-search-card" style={{ border: '1px solid var(--gs-line)', borderRadius: 14, background: 'var(--gs-paper)' }}>
          <div className="card-header"><h2>{res.fromName} → {res.toName}</h2></div>
          <div className="kpi-grid">
            <div className="kpi"><div className="kpi-label">Khoảng cách chim bay</div><div className="kpi-val" style={{ color: 'var(--gs-primary)' }}>{res.distanceKm.toLocaleString('vi-VN')} km</div><div className="kpi-sub">Giữa hai tọa độ trung tâm</div></div>
            <div className="kpi"><div className="kpi-label">Phương vị</div><div className="kpi-val">{res.bearing}</div><div className="kpi-sub">Hướng tính từ điểm đi</div></div>
            <div className="kpi"><div className="kpi-label">Ước tính tham chiếu</div><div className="kpi-val">{res.estimatedHours} giờ</div><div className="kpi-sub">Chim bay × 1,18 / 62 km/h giả định</div></div>
          </div>
          <p className="muted">Không dùng kết quả này làm thời gian giao hàng thực tế; chưa tính đường đi, giao thông hay thời gian chờ.</p>
          <NavLink to={'/estimator?' + new URLSearchParams({ from: res.fromCode, to: res.toCode }).toString()} className="btn sm">Mở ước tính tuyến này →</NavLink>
        </div>
      )}
    </section>
  )
}
