import React, { useEffect, useMemo, useRef, useState } from 'react'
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

export function Distance() {
  const [provs, setProvs] = useState([])
  const [from, setFrom] = useState('01')
  const [to, setTo] = useState('79')
  const [res, setRes] = useState(null)
  const [err, setErr] = useState(null)
  const loc = useLocation()

  useEffect(() => {
    const p = new URLSearchParams(loc.search).get('from')
    if (p) setFrom(p)
    api.provinces()
      .then(r => { setProvs(r.data || []); setErr(null) })
      .catch(e => setErr(e.message))
  }, [])

  const calc = () => {
    if (!from || !to) return
    api.distance(from, to)
      .then(r => { setRes(r.data); setErr(null) })
      .catch(e => { setErr(e.message); setRes(null) })
  }

  useEffect(() => { calc() }, [from, to])

  useVinaPageExport({
    title: 'Tính Khoảng cách & Phương vị Haversine',
    onExportExcel: () => exportCurrentTable(
      'xlsx',
      'Tính Khoảng cách và Phương vị Haversine',
      ['Tỉnh đi', 'Tỉnh đến', 'Khoảng cách chim bay (km)', 'Phương vị', 'Ước tính đường bộ (giờ)'],
      res ? [[res.fromName, res.toName, res.distanceKm, res.bearing, res.estimatedHours]] : [[from, to, 0, '—', 0]],
      'KhoangCachHaversine'
    ),
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'TÍNH KHOẢNG CÁCH & PHƯƠNG VỊ HAVERSINE',
      ['Tỉnh đi', 'Tỉnh đến', 'Khoảng cách (km)', 'Phương vị', 'Ước tính (giờ)'],
      res ? [[res.fromName, res.toName, res.distanceKm, res.bearing, res.estimatedHours]] : [[from, to, 0, '—', 0]]
    )
  }, [from, to, res])

  return (
    <>
      <div className="toolbar">
        <div><h1>Tính Khoảng cách & Phương vị (Haversine)</h1><div className="muted">Tính khoảng cách đường chim bay, hướng di chuyển và thời gian ước tính giữa các ĐVHC cấp tỉnh.</div></div>
        <div className="sp" />
        <NavLink to={`/estimator?from=${from}&to=${to}`} className="btn sm">Tính cước & Lead-Time tuyến này →</NavLink>
      </div>
      {err && <Flash msg={{ ok: false, text: err }} onDismiss={() => setErr(null)} />}
      <div className="card">
        <div className="form-grid" style={{ alignItems: 'end' }}>
          <div><label>Từ Tỉnh / Thành phố</label><select value={from} onChange={e => setFrom(e.target.value)}>{provs.length === 0 && <option value="">— Đang tải Tỉnh/TP —</option>}{provs.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}</select></div>
          <div><label>Đến Tỉnh / Thành phố</label><select value={to} onChange={e => setTo(e.target.value)}>{provs.length === 0 && <option value="">— Đang tải Tỉnh/TP —</option>}{provs.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}</select></div>
          <div><button type="button" className="btn" style={{ width: '100%' }} onClick={calc}>Tính khoảng cách</button></div>
        </div>
      </div>
      {res && (
        <div className="kpi-grid">
          <div className="kpi"><div className="kpi-label">Khoảng cách chim bay</div><div className="kpi-val" style={{ color: 'var(--brand)' }}>{res.distanceKm.toLocaleString('vi-VN')} km</div><div className="kpi-sub"><span>{res.fromName} → {res.toName}</span></div></div>
          <div className="kpi"><div className="kpi-label">Phương vị (Bearing)</div><div className="kpi-val">{res.bearing}</div><div className="kpi-sub"><span>Hướng di chuyển chính</span></div></div>
          <div className="kpi"><div className="kpi-label">Ước tính đường bộ cơ sở</div><div className="kpi-val">{res.estimatedHours} giờ</div><div className="kpi-sub"><span>Tốc độ TB 62 km/h (chưa gồm đèo/cửa khẩu)</span></div></div>
        </div>
      )}
    </>
  )
}
