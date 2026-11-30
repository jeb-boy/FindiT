
import { useCallback, useEffect, useMemo, useState } from "react";
import {
  Search, Plus, LayoutDashboard, PackageSearch, ClipboardList, Bell, MapPin,
  CalendarDays, ArrowUpRight, X, Menu, LogOut, CheckCircle2, XCircle,
  Image as ImageIcon, QrCode, Users, BarChart3, Download, Filter, Pencil, Trash2
} from "lucide-react";
import { api } from "./api";
import type {
  DashboardSummary, Item, ItemType, Category, Claim, Notification,
  CampusLocation, PagedItems, ClaimStatus
} from "./types";

const emptySummary: DashboardSummary = {
  totalItems: 0, lostItems: 0, foundItems: 0, pendingClaims: 0, returnedItems: 0
};

type SessionUser = { id: number; fullName: string; email: string; role: "Student" | "Admin" };

function App() {
  const [user, setUser] = useState<SessionUser | null>(() => {
    try { return JSON.parse(localStorage.getItem("findit_user") || "null"); }
    catch { return null; }
  });

  const logout = () => {
    localStorage.removeItem("findit_token");
    localStorage.removeItem("findit_user");
    setUser(null);
  };

  if (!user) return <LoginPage onLogin={setUser} />;
  if (user.role === "Admin") return <AdminDashboard user={user} onLogout={logout} />;
  return <StudentDashboard user={user} onLogout={logout} />;
}

/* ───────────────── Auth ───────────────── */
function LoginPage({ onLogin }: { onLogin: (u: SessionUser) => void }) {
  const [mode, setMode] = useState<"login" | "register">("login");
  const [role, setRole] = useState<"Student" | "Admin">("Student");
  const [fullName, setFullName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError("");
    try {
      const endpoint = mode === "register" ? "/auth/register" : "/auth/login";
      const body = mode === "register" ? { fullName, email, password } : { email, password };
      const { data } = await api.post(endpoint, body);
      if (role === "Admin" && data.user.role !== "Admin")
        throw new Error("This account does not have administrator access.");
      if (role === "Student" && data.user.role !== "Student")
        throw new Error("Please choose Administrator login for this account.");
      localStorage.setItem("findit_token", data.token);
      localStorage.setItem("findit_user", JSON.stringify(data.user));
      onLogin(data.user);
    } catch (err: any) {
      setError(err.response?.data?.message || err.message || "Unable to sign in.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="auth-page">
      <div className="auth-card">
        <div className="auth-brand">
          <div className="brand-mark"><PackageSearch size={22} /></div>
          <div><b>FindIt</b><small>Campus Lost & Found</small></div>
        </div>
        <div className="eyebrow">CAMPUS COMMUNITY PORTAL</div>
        <h1>{mode === "login" ? "Welcome back." : "Create your account."}</h1>
        <p className="auth-subtitle">Help reunite lost belongings with their owners.</p>
        <div className="role-switch">
          <button type="button" className={role === "Student" ? "selected" : ""} onClick={() => { setRole("Student"); setMode("login"); }}>Student</button>
          <button type="button" className={role === "Admin" ? "selected" : ""} onClick={() => { setRole("Admin"); setMode("login"); }}>Administrator</button>
        </div>
        <form onSubmit={submit}>
          {mode === "register" && (
            <label>Full name<input required value={fullName} onChange={e => setFullName(e.target.value)} placeholder="Your full name" /></label>
          )}
          <label>Email address<input required type="email" value={email} onChange={e => setEmail(e.target.value)} placeholder="name@school.edu" /></label>
          <label>Password<input required type="password" minLength={8} value={password} onChange={e => setPassword(e.target.value)} placeholder="At least 8 characters" /></label>
          {error && <div className="auth-error">{error}</div>}
          <button className="primary-btn auth-submit" disabled={busy}>
            {busy ? "Please wait…" : mode === "login" ? "Sign in" : "Create student account"} <ArrowUpRight size={16} />
          </button>
        </form>
        {role === "Student" && (
          <p className="auth-toggle">
            {mode === "login" ? "New to FindIt?" : "Already have an account?"}{" "}
            <button type="button" onClick={() => { setMode(mode === "login" ? "register" : "login"); setError(""); }}>
              {mode === "login" ? "Create an account" : "Sign in"}
            </button>
          </p>
        )}
        <small className="auth-foot">© 2026 FindIt · Campus Lost & Found</small>
      </div>
    </div>
  );
}

/* ───────────────── Shared UI ───────────────── */
function StatCard({ label, value, accent }: { label: string; value: number | string; accent?: string }) {
  return (
    <div className="stat-card">
      <span className="stat-label">{label}</span>
      <strong style={accent ? { color: accent } : undefined}>{value}</strong>
    </div>
  );
}

function StatusBadge({ status }: { status: string }) {
  const color: Record<string, string> = {
    Pending: "#b45309", Approved: "#047857", Rejected: "#b91c1c",
    Claimed: "#1d4ed8", Returned: "#0f766e", Archived: "#6b7280"
  };
  return <span className="badge" style={{ background: `${color[status] || "#64748b"}18`, color: color[status] || "#64748b" }}>{status}</span>;
}

/* ───────────────── Student Dashboard ───────────────── */
function StudentDashboard({ user, onLogout }: { user: SessionUser; onLogout: () => void }) {
  const [tab, setTab] = useState<"browse" | "report" | "claims" | "map" | "notifications">("browse");
  const [items, setItems] = useState<Item[]>([]);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(1);
  const [categories, setCategories] = useState<Category[]>([]);
  const [summary, setSummary] = useState<DashboardSummary>(emptySummary);
  const [search, setSearch] = useState("");
  const [filter, setFilter] = useState<"All" | ItemType>("All");
  const [notice, setNotice] = useState("");
  const [mobileNav, setMobileNav] = useState(false);
  const [myClaims, setMyClaims] = useState<Claim[]>([]);
  const [notifications, setNotifications] = useState<Notification[]>([]);
  const [unread, setUnread] = useState(0);
  const [locations, setLocations] = useState<CampusLocation[]>([]);
  const [selectedItem, setSelectedItem] = useState<Item | null>(null);
  const [claimForm, setClaimForm] = useState({ proofDescription: "" });
  const [showClaim, setShowClaim] = useState(false);

  const [form, setForm] = useState({
    title: "", description: "", type: "Lost" as ItemType, location: "",
    dateOccurred: new Date().toISOString().slice(0, 10), categoryId: 0,
    contactInfo: "", latitude: null as number | null, longitude: null as number | null
  });
  const [imageFile, setImageFile] = useState<File | null>(null);
  const [imagePreview, setImagePreview] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const loadData = useCallback(async () => {
    try {
      const params: any = { page, pageSize: 12 };
      if (search) params.search = search;
      if (filter !== "All") params.type = filter;
      const [itemRes, catRes, sumRes, notifRes, countRes, locRes] = await Promise.all([
        api.get<PagedItems>("/items", { params }),
        api.get<Category[]>("/categories"),
        api.get<DashboardSummary>("/dashboard/mine"),
        api.get<Notification[]>("/notifications"),
        api.get<{ count: number }>("/notifications/unread-count"),
        api.get<CampusLocation[]>("/locations")
      ]);
      setItems(itemRes.data.items);
      setTotal(itemRes.data.total);
      setCategories(catRes.data);
      setSummary(sumRes.data);
      setNotifications(notifRes.data);
      setUnread(countRes.data.count);
      setLocations(locRes.data);
      if (catRes.data.length && !form.categoryId) setForm(f => ({ ...f, categoryId: catRes.data[0].id }));
      setNotice("");
    } catch {
      setNotice("Can't connect to the FindIt API. Start the backend and check VITE_API_BASE_URL.");
    }
  }, [page, search, filter, form.categoryId]);

  useEffect(() => { void loadData(); }, [loadData]);

  async function loadClaims() {
    try {
      const { data } = await api.get<Claim[]>("/claims/mine");
      setMyClaims(data);
    } catch { /* ignore */ }
  }

  useEffect(() => { if (tab === "claims") void loadClaims(); }, [tab]);

  async function submitItem(e: React.FormEvent) {
    e.preventDefault();
    setSubmitting(true);
    try {
      let imageUrl: string | undefined;
      if (imageFile) {
        const fd = new FormData();
        fd.append("file", imageFile);
        const up = await api.post("/items/upload", fd, { headers: { "Content-Type": "multipart/form-data" } });
        imageUrl = up.data.imageUrl;
      }
      await api.post("/items", {
        ...form,
        dateOccurred: new Date(form.dateOccurred).toISOString(),
        reporterName: user.fullName,
        reporterEmail: user.email,
        imageUrl
      });
      setForm(f => ({ ...f, title: "", description: "", location: "", contactInfo: "" }));
      setImageFile(null);
      setImagePreview(null);
      setNotice("Report submitted successfully.");
      setTab("browse");
      await loadData();
    } catch (err: any) {
      setNotice(err.response?.data?.message || "Unable to submit the report.");
    } finally {
      setSubmitting(false);
    }
  }

  async function submitClaim(e: React.FormEvent) {
    e.preventDefault();
    if (!selectedItem) return;
    try {
      await api.post(`/items/${selectedItem.id}/claims`, {
        claimantName: user.fullName,
        claimantEmail: user.email,
        proofDescription: claimForm.proofDescription
      });
      setShowClaim(false);
      setClaimForm({ proofDescription: "" });
      setNotice("Claim submitted. You will be notified when it is reviewed.");
      await loadData();
    } catch (err: any) {
      setNotice(err.response?.data?.message || "Unable to submit claim.");
    }
  }

  async function markAllRead() {
    await api.post("/notifications/read-all");
    setUnread(0);
    setNotifications(n => n.map(x => ({ ...x, isRead: true })));
  }

  const totalPages = Math.max(1, Math.ceil(total / 12));

  return (
    <div className="app-shell">
      <aside className={`sidebar ${mobileNav ? "open" : ""}`}>
        <div className="brand">
          <div className="brand-mark"><PackageSearch size={20} /></div>
          <div><b>FindIt</b><small>Campus Lost & Found</small></div>
          <button className="mobile-close" onClick={() => setMobileNav(false)}><X size={18} /></button>
        </div>
        <div className="nav-label">MENU</div>
        <button className={`nav-item ${tab === "browse" ? "active" : ""}`} onClick={() => setTab("browse")}><PackageSearch size={18} /> Browse items</button>
        <button className={`nav-item ${tab === "report" ? "active" : ""}`} onClick={() => setTab("report")}><Plus size={18} /> Report item</button>
        <button className={`nav-item ${tab === "claims" ? "active" : ""}`} onClick={() => setTab("claims")}><ClipboardList size={18} /> My claims</button>
        <button className={`nav-item ${tab === "map" ? "active" : ""}`} onClick={() => setTab("map")}><MapPin size={18} /> Campus map</button>
        <button className={`nav-item ${tab === "notifications" ? "active" : ""}`} onClick={() => setTab("notifications")}>
          <Bell size={18} /> Notifications {unread > 0 && <span className="nav-badge">{unread}</span>}
        </button>
        <div className="sidebar-bottom">
          <div className="profile">
            <div className="avatar">{user.fullName.slice(0, 2).toUpperCase()}</div>
            <div><b>{user.fullName}</b><small>{user.email}</small></div>
          </div>
          <button className="nav-item" onClick={onLogout}><LogOut size={18} /> Sign out</button>
        </div>
      </aside>

      <div className="main">
        <header className="topbar">
          <button className="menu-btn" onClick={() => setMobileNav(true)}><Menu size={20} /></button>
          <div className="breadcrumb">Student <span>/</span> {tab}</div>
          <div className="top-actions">
            <span className="today">{new Date().toLocaleDateString(undefined, { weekday: "short", month: "short", day: "numeric" })}</span>
          </div>
        </header>

        <div className="content">
          {notice && <div className="notice">{notice}<button onClick={() => setNotice("")}><X size={14} /></button></div>}

          <div className="welcome-row">
            <div>
              <h1>Hello, {user.fullName.split(" ")[0]}</h1>
              <p>Track lost items, submit claims, and stay notified.</p>
            </div>
          </div>

          <div className="stats-grid">
            <StatCard label="My reports" value={summary.totalItems ?? 0} />
            <StatCard label="Lost" value={summary.lostItems} accent="#b45309" />
            <StatCard label="Found" value={summary.foundItems} accent="#047857" />
            <StatCard label="Pending claims" value={summary.pendingClaims} />
          </div>

          {tab === "browse" && (
            <section className="items-section">
              <div className="section-heading"><h2>Campus items</h2></div>
              <div className="toolbar">
                <div className="search-box"><Search size={16} /><input placeholder="Search items…" value={search} onChange={e => { setSearch(e.target.value); setPage(1); }} /></div>
                <div className="filters">
                  {(["All", "Lost", "Found"] as const).map(f => (
                    <button key={f} className={filter === f ? "filter active" : "filter"} onClick={() => { setFilter(f); setPage(1); }}>{f}</button>
                  ))}
                </div>
              </div>
              <div className="item-grid">
                {items.length === 0 && <div className="empty-state">No items found. Try adjusting filters or report a new item.</div>}
                {items.map(item => (
                  <article key={item.id} className="item-card" onClick={() => { setSelectedItem(item); }}>
                    <div className="item-thumb">
                      {item.imageUrl ? <img src={item.imageUrl} alt="" /> : <ImageIcon size={28} />}
                    </div>
                    <div className="item-body">
                      <div className="item-meta">
                        <span className={`type-pill ${item.type.toLowerCase()}`}>{item.type}</span>
                        <StatusBadge status={item.status} />
                      </div>
                      <h3>{item.title}</h3>
                      <p>{item.description.slice(0, 90)}{item.description.length > 90 ? "…" : ""}</p>
                      <div className="item-foot">
                        <span><MapPin size={12} /> {item.location}</span>
                        <span><CalendarDays size={12} /> {new Date(item.dateOccurred).toLocaleDateString()}</span>
                      </div>
                    </div>
                  </article>
                ))}
              </div>
              {totalPages > 1 && (
                <div className="pagination">
                  <button disabled={page <= 1} onClick={() => setPage(p => p - 1)}>Previous</button>
                  <span>Page {page} of {totalPages}</span>
                  <button disabled={page >= totalPages} onClick={() => setPage(p => p + 1)}>Next</button>
                </div>
              )}
            </section>
          )}

          {tab === "report" && (
            <section className="items-section">
              <div className="section-heading"><h2>Report lost or found item</h2></div>
              <form className="report-form" onSubmit={submitItem}>
                <div className="form-row">
                  <label>Title<input required value={form.title} onChange={e => setForm({ ...form, title: e.target.value })} placeholder="e.g. Blue backpack" /></label>
                  <label>Type
                    <select value={form.type} onChange={e => setForm({ ...form, type: e.target.value as ItemType })}>
                      <option value="Lost">Lost</option>
                      <option value="Found">Found</option>
                    </select>
                  </label>
                </div>
                <label>Description<textarea required rows={3} value={form.description} onChange={e => setForm({ ...form, description: e.target.value })} placeholder="Describe the item, distinctive features…" /></label>
                <div className="form-row">
                  <label>Category
                    <select required value={form.categoryId} onChange={e => setForm({ ...form, categoryId: +e.target.value })}>
                      {categories.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}
                    </select>
                  </label>
                  <label>Date<input required type="date" value={form.dateOccurred} onChange={e => setForm({ ...form, dateOccurred: e.target.value })} /></label>
                </div>
                <div className="form-row">
                  <label>Location
                    <select required value={form.location} onChange={e => {
                      const loc = locations.find(l => l.name === e.target.value);
                      setForm({ ...form, location: e.target.value, latitude: loc?.latitude ?? null, longitude: loc?.longitude ?? null });
                    }}>
                      <option value="">Select campus location…</option>
                      {locations.map(l => <option key={l.id} value={l.name}>{l.name} ({l.building})</option>)}
                    </select>
                  </label>
                  <label>Contact (optional)<input value={form.contactInfo} onChange={e => setForm({ ...form, contactInfo: e.target.value })} placeholder="Phone or alternate email" /></label>
                </div>
                <label>Photo
                  <input type="file" accept="image/jpeg,image/png,image/webp" onChange={e => {
                    const f = e.target.files?.[0] || null;
                    setImageFile(f);
                    setImagePreview(f ? URL.createObjectURL(f) : null);
                  }} />
                </label>
                {imagePreview && <img src={imagePreview} alt="Preview" className="image-preview" />}
                <button className="primary-btn" disabled={submitting}>{submitting ? "Submitting…" : "Submit report"}</button>
              </form>
            </section>
          )}

          {tab === "claims" && (
            <section className="items-section">
              <div className="section-heading"><h2>My claims</h2></div>
              {myClaims.length === 0 ? <div className="empty-state">You have not submitted any claims yet.</div> : (
                <div className="table-wrap">
                  <table>
                    <thead><tr><th>Item</th><th>Status</th><th>Submitted</th><th>Notes</th></tr></thead>
                    <tbody>
                      {myClaims.map(c => (
                        <tr key={c.id}>
                          <td>{c.item?.title || `#${c.itemId}`}</td>
                          <td><StatusBadge status={c.status} /></td>
                          <td>{new Date(c.createdAt).toLocaleDateString()}</td>
                          <td>{c.adminNotes || "—"}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </section>
          )}

          {tab === "map" && (
            <section className="items-section">
              <div className="section-heading"><h2>Campus locations</h2></div>
              <p className="muted">Select a location when reporting. Items with coordinates appear on the map after configuration.</p>
              <div className="location-list">
                {locations.map(l => (
                  <div key={l.id} className="location-card">
                    <MapPin size={16} />
                    <div>
                      <b>{l.name}</b>
                      <small>{l.building} · {l.latitude.toFixed(4)}, {l.longitude.toFixed(4)}</small>
                      {l.description && <p>{l.description}</p>}
                    </div>
                  </div>
                ))}
              </div>
              <div className="map-fallback">
                Interactive Leaflet map requires network access to OpenStreetMap tiles. Location list above is always available.
              </div>
            </section>
          )}

          {tab === "notifications" && (
            <section className="items-section">
              <div className="section-heading">
                <h2>Notifications</h2>
                {unread > 0 && <button className="text-btn" onClick={markAllRead}>Mark all read</button>}
              </div>
              {notifications.length === 0 ? <div className="empty-state">No notifications yet.</div> : (
                <ul className="notif-list">
                  {notifications.map(n => (
                    <li key={n.id} className={n.isRead ? "" : "unread"}>
                      <b>{n.title}</b>
                      <p>{n.message}</p>
                      <small>{new Date(n.createdAt).toLocaleString()}</small>
                    </li>
                  ))}
                </ul>
              )}
            </section>
          )}
        </div>
      </div>

      {selectedItem && (
        <div className="modal-backdrop" onClick={() => { setSelectedItem(null); setShowClaim(false); }}>
          <div className="modal" onClick={e => e.stopPropagation()}>
            <button className="modal-close" onClick={() => setSelectedItem(null)}><X size={18} /></button>
            {selectedItem.imageUrl && <img src={selectedItem.imageUrl} alt="" className="modal-image" />}
            <div className="item-meta"><span className={`type-pill ${selectedItem.type.toLowerCase()}`}>{selectedItem.type}</span><StatusBadge status={selectedItem.status} /></div>
            <h2>{selectedItem.title}</h2>
            <p>{selectedItem.description}</p>
            <div className="detail-grid">
              <div><MapPin size={14} /> {selectedItem.location}</div>
              <div><CalendarDays size={14} /> {new Date(selectedItem.dateOccurred).toLocaleDateString()}</div>
              <div>Category: {selectedItem.category?.name || "—"}</div>
              <div>Reporter: {selectedItem.reporterName}</div>
            </div>
            {(selectedItem.type === "Found" && selectedItem.status === "Pending") || selectedItem.status === "Approved" ? (
              !showClaim ? (
                <button className="primary-btn" onClick={() => setShowClaim(true)}>Claim this item</button>
              ) : (
                <form onSubmit={submitClaim}>
                  <label>Why does this item belong to you?
                    <textarea required minLength={10} rows={3} value={claimForm.proofDescription} onChange={e => setClaimForm({ proofDescription: e.target.value })} placeholder="Describe ownership proof…" />
                  </label>
                  <button className="primary-btn">Submit claim</button>
                </form>
              )
            ) : null}
          </div>
        </div>
      )}
    </div>
  );
}

/* ───────────────── Admin Dashboard ───────────────── */
function AdminDashboard({ user, onLogout }: { user: SessionUser; onLogout: () => void }) {
  const [tab, setTab] = useState<"overview" | "claims" | "items" | "users" | "analytics" | "activity">("overview");
  const [claims, setClaims] = useState<Claim[]>([]);
  const [items, setItems] = useState<Item[]>([]);
  const [categories, setCategories] = useState<Category[]>([]);
  const [analytics, setAnalytics] = useState<any>(null);
  const [users, setUsers] = useState<any[]>([]);
  const [activity, setActivity] = useState<any[]>([]);
  const [message, setMessage] = useState("");
  const [mobileNav, setMobileNav] = useState(false);
  const [qrCode, setQrCode] = useState("");

  const [showItemForm, setShowItemForm] = useState(false);
  const [editingItem, setEditingItem] = useState<Item | null>(null);
  const [savingItem, setSavingItem] = useState(false);

  const [itemForm, setItemForm] = useState({
    title: "",
    description: "",
    type: "Lost" as ItemType,
    location: "",
    dateOccurred: new Date().toISOString().slice(0, 10),
    categoryId: 0,
    contactInfo: ""
  });

  const load = useCallback(async () => {
    try {
      const [c, i, a, cat] = await Promise.all([
        api.get<Claim[]>("/admin/claims"),
        api.get<PagedItems>("/items", { params: { pageSize: 50 } }),
        api.get("/admin/analytics"),
        api.get<Category[]>("/categories")
      ]);
      setClaims(c.data);
      setItems(i.data.items);
      setAnalytics(a.data);
      setCategories(cat.data);
      setMessage("");
    } catch {
      setMessage("Unable to load admin data.");
    }
  }, []);

  useEffect(() => { void load(); }, [load]);

  async function loadUsers() {
    const { data } = await api.get("/admin/users");
    setUsers(data);
  }

  async function loadActivity() {
    const { data } = await api.get("/admin/activity");
    setActivity(data.items);
  }

  useEffect(() => {
    if (tab === "users") void loadUsers();
    if (tab === "activity") void loadActivity();
  }, [tab]);

  function openNewItemForm() {
    setEditingItem(null);
    setItemForm({
      title: "",
      description: "",
      type: "Lost",
      location: "",
      dateOccurred: new Date().toISOString().slice(0, 10),
      categoryId: categories[0]?.id ?? 0,
      contactInfo: ""
    });
    setShowItemForm(true);
    setMessage("");
  }

  function openEditItemForm(item: Item) {
    setEditingItem(item);
    setItemForm({
      title: item.title,
      description: item.description,
      type: item.type,
      location: item.location,
      dateOccurred: new Date(item.dateOccurred).toISOString().slice(0, 10),
      categoryId: item.categoryId,
      contactInfo: item.contactInfo || ""
    });
    setShowItemForm(true);
    setMessage("");
  }

  async function saveItem(e: React.FormEvent) {
    e.preventDefault();

    if (!itemForm.categoryId) {
      setMessage("Please select a category.");
      return;
    }

    setSavingItem(true);
    setMessage("");

    try {
      const payload = {
        ...itemForm,
        dateOccurred: new Date(itemForm.dateOccurred).toISOString(),
        reporterName: user.fullName,
        reporterEmail: user.email
      };

      if (editingItem) {
        await api.put(`/items/${editingItem.id}`, payload);
        setMessage("Item updated successfully.");
      } else {
        await api.post("/items", payload);
        setMessage("Item added successfully.");
      }

      setShowItemForm(false);
      setEditingItem(null);
      await load();
    } catch (err: any) {
      setMessage(err.response?.data?.message || "Unable to save item. Please check the form and try again.");
    } finally {
      setSavingItem(false);
    }
  }

  async function deleteItem(item: Item) {
    const confirmed = window.confirm(`Are you sure you want to delete "${item.title}"?`);
    if (!confirmed) return;

    try {
      await api.delete(`/items/${item.id}`);
      setMessage("Item deleted successfully.");
      await load();
    } catch (err: any) {
      setMessage(err.response?.data?.message || "Unable to delete item.");
    }
  }

  async function updateClaim(id: number, status: ClaimStatus) {
    try {
      await api.patch(`/admin/claims/${id}/status`, { status });
      setMessage(`Claim ${status.toLowerCase()}.`);
      await load();
    } catch (err: any) {
      setMessage(err.response?.data?.message || "Failed to update claim.");
    }
  }

  async function verifyQr(e: React.FormEvent) {
    e.preventDefault();
    try {
      const { data } = await api.post("/qr/verify", { code: qrCode });
      setMessage(data.message);
      setQrCode("");
      await load();
    } catch (err: any) {
      setMessage(err.response?.data?.message || "Invalid QR code.");
    }
  }

  async function exportCsv() {
    try {
      const res = await api.get("/admin/export/csv", { responseType: "blob" });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement("a");
      a.href = url;
      a.download = "findit-items.csv";
      a.click();
      URL.revokeObjectURL(url);
    } catch {
      setMessage("Unable to export CSV.");
    }
  }

  return (
    <div className="app-shell">
      <aside className={`sidebar ${mobileNav ? "open" : ""}`}>
        <div className="brand">
          <div className="brand-mark"><PackageSearch size={20} /></div>
          <div><b>FindIt</b><small>Admin</small></div>
          <button className="mobile-close" onClick={() => setMobileNav(false)}><X size={18} /></button>
        </div>
        <div className="nav-label">ADMIN</div>
        <button className={`nav-item ${tab === "overview" ? "active" : ""}`} onClick={() => setTab("overview")}><LayoutDashboard size={18} /> Overview</button>
        <button className={`nav-item ${tab === "claims" ? "active" : ""}`} onClick={() => setTab("claims")}><ClipboardList size={18} /> Claims</button>
        <button className={`nav-item ${tab === "items" ? "active" : ""}`} onClick={() => setTab("items")}><PackageSearch size={18} /> Items</button>
        <button className={`nav-item ${tab === "users" ? "active" : ""}`} onClick={() => setTab("users")}><Users size={18} /> Users</button>
        <button className={`nav-item ${tab === "analytics" ? "active" : ""}`} onClick={() => setTab("analytics")}><BarChart3 size={18} /> Analytics</button>
        <button className={`nav-item ${tab === "activity" ? "active" : ""}`} onClick={() => setTab("activity")}><Filter size={18} /> Activity</button>
        <div className="sidebar-bottom">
          <div className="profile">
            <div className="avatar">AD</div>
            <div><b>{user.fullName}</b><small>Administrator</small></div>
          </div>
          <button className="nav-item" onClick={onLogout}><LogOut size={18} /> Sign out</button>
        </div>
      </aside>

      <div className="main">
        <header className="topbar">
          <button className="menu-btn" onClick={() => setMobileNav(true)}><Menu size={20} /></button>
          <div className="breadcrumb">Admin <span>/</span> {tab}</div>
          <div className="top-actions">
            <button className="icon-btn" title="Export CSV" onClick={exportCsv}><Download size={18} /></button>
          </div>
        </header>

        <div className="content">
          {message && <div className="notice">{message}<button onClick={() => setMessage("")}><X size={14} /></button></div>}

          {tab === "overview" && analytics && (
            <>
              <div className="stats-grid">
                <StatCard label="Total items" value={analytics.totalItems} />
                <StatCard label="Lost" value={analytics.lostItems} />
                <StatCard label="Found" value={analytics.foundItems} />
                <StatCard label="Pending claims" value={analytics.pendingClaims} />
                <StatCard label="Approved claims" value={analytics.approvedClaims} />
                <StatCard label="Returned" value={analytics.returnedItems} />
                <StatCard label="Users" value={analytics.registeredUsers} />
                <StatCard label="Approval rate" value={`${Math.round((analytics.claimApprovalRate || 0) * 100)}%`} />
              </div>
              <section className="items-section" style={{ marginTop: 24 }}>
                <div className="section-heading"><h2>QR handover verification</h2></div>
                <form className="qr-form" onSubmit={verifyQr}>
                  <input placeholder="Enter or scan QR code" value={qrCode} onChange={e => setQrCode(e.target.value)} />
                  <button className="primary-btn"><QrCode size={16} /> Verify & mark returned</button>
                </form>
              </section>
            </>
          )}

          {tab === "claims" && (
            <section className="items-section">
              <div className="section-heading"><h2>Claim verification</h2></div>
              <div className="table-wrap">
                <table>
                  <thead><tr><th>Item</th><th>Claimant</th><th>Proof</th><th>Status</th><th>Actions</th></tr></thead>
                  <tbody>
                    {claims.map(c => (
                      <tr key={c.id}>
                        <td>{c.item?.title || c.itemId}</td>
                        <td>{c.claimantName}<br /><small>{c.claimantEmail}</small></td>
                        <td className="proof-cell">{c.proofDescription}</td>
                        <td><StatusBadge status={c.status} /></td>
                        <td className="actions">
                          {c.status === "Pending" && (
                            <>
                              <button className="icon-success" onClick={() => updateClaim(c.id, "Approved")} title="Approve"><CheckCircle2 size={18} /></button>
                              <button className="icon-danger" onClick={() => updateClaim(c.id, "Rejected")} title="Reject"><XCircle size={18} /></button>
                            </>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>
          )}

          {tab === "items" && (
            <section className="items-section">
              <div className="section-heading">
                <h2>All reports</h2>
                <button className="primary-btn" onClick={openNewItemForm}>
                  <Plus size={16} /> Add Item
                </button>
              </div>

              {showItemForm && (
                <form className="report-form" onSubmit={saveItem}>
                  <div className="section-heading">
                    <h2>{editingItem ? "Edit item" : "Add new item"}</h2>
                    <button type="button" className="icon-btn" onClick={() => setShowItemForm(false)}>
                      <X size={18} />
                    </button>
                  </div>

                  <div className="form-row">
                    <label>
                      Title
                      <input
                        required
                        value={itemForm.title}
                        onChange={e => setItemForm({ ...itemForm, title: e.target.value })}
                        placeholder="e.g. Black wallet"
                      />
                    </label>
                    <label>
                      Type
                      <select
                        value={itemForm.type}
                        onChange={e => setItemForm({ ...itemForm, type: e.target.value as ItemType })}
                      >
                        <option value="Lost">Lost</option>
                        <option value="Found">Found</option>
                      </select>
                    </label>
                  </div>

                  <label>
                    Description
                    <textarea
                      required
                      rows={3}
                      value={itemForm.description}
                      onChange={e => setItemForm({ ...itemForm, description: e.target.value })}
                      placeholder="Describe the item..."
                    />
                  </label>

                  <div className="form-row">
                    <label>
                      Category
                      <select
                        required
                        value={itemForm.categoryId}
                        onChange={e => setItemForm({ ...itemForm, categoryId: Number(e.target.value) })}
                      >
                        <option value={0}>Select category</option>
                        {categories.map(c => (
                          <option key={c.id} value={c.id}>{c.name}</option>
                        ))}
                      </select>
                    </label>
                    <label>
                      Date
                      <input
                        required
                        type="date"
                        value={itemForm.dateOccurred}
                        onChange={e => setItemForm({ ...itemForm, dateOccurred: e.target.value })}
                      />
                    </label>
                  </div>

                  <div className="form-row">
                    <label>
                      Location
                      <input
                        required
                        value={itemForm.location}
                        onChange={e => setItemForm({ ...itemForm, location: e.target.value })}
                        placeholder="e.g. Library"
                      />
                    </label>
                    <label>
                      Contact information
                      <input
                        value={itemForm.contactInfo}
                        onChange={e => setItemForm({ ...itemForm, contactInfo: e.target.value })}
                        placeholder="Phone or email (optional)"
                      />
                    </label>
                  </div>

                  <div className="form-row">
                    <button className="primary-btn" type="submit" disabled={savingItem}>
                      {savingItem ? "Saving..." : editingItem ? "Save Changes" : "Add Item"}
                    </button>
                    <button
                      className="text-btn"
                      type="button"
                      onClick={() => { setShowItemForm(false); setEditingItem(null); }}
                    >
                      Cancel
                    </button>
                  </div>
                </form>
              )}

              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Title</th>
                      <th>Type</th>
                      <th>Location</th>
                      <th>Reporter</th>
                      <th>Status</th>
                      <th>Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    {items.map(i => (
                      <tr key={i.id}>
                        <td>{i.title}</td>
                        <td>{i.type}</td>
                        <td>{i.location}</td>
                        <td>{i.reporterName}</td>
                        <td><StatusBadge status={i.status} /></td>
                        <td className="actions">
                          <button className="icon-btn" title="Edit item" onClick={() => openEditItemForm(i)}>
                            <Pencil size={16} />
                          </button>
                          <button className="icon-danger" title="Delete item" onClick={() => void deleteItem(i)}>
                            <Trash2 size={16} />
                          </button>
                        </td>
                      </tr>
                    ))}
                    {items.length === 0 && (
                      <tr><td colSpan={6}>No reports found.</td></tr>
                    )}
                  </tbody>
                </table>
              </div>
            </section>
          )}

          {tab === "users" && (
            <section className="items-section">
              <div className="section-heading"><h2>Registered users</h2></div>
              <div className="table-wrap">
                <table>
                  <thead><tr><th>Name</th><th>Email</th><th>Role</th><th>Active</th><th>Joined</th></tr></thead>
                  <tbody>
                    {users.map(u => (
                      <tr key={u.id}>
                        <td>{u.fullName}</td>
                        <td>{u.email}</td>
                        <td>{u.role}</td>
                        <td>{u.isActive ? "Yes" : "Suspended"}</td>
                        <td>{new Date(u.createdAt).toLocaleDateString()}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>
          )}

          {tab === "analytics" && analytics && (
            <section className="items-section">
              <div className="section-heading"><h2>Analytics</h2></div>
              <div className="stats-grid">
                {(analytics.byCategory || []).map((c: any) => (
                  <StatCard key={c.category} label={c.category} value={c.count} />
                ))}
              </div>
              <h3 style={{ marginTop: 24 }}>Monthly reports</h3>
              <ul className="simple-list">
                {(analytics.monthly || []).map((m: any) => (
                  <li key={`${m.year}-${m.month}`}>{m.year}-{String(m.month).padStart(2, "0")}: {m.count} reports</li>
                ))}
              </ul>
            </section>
          )}

          {tab === "activity" && (
            <section className="items-section">
              <div className="section-heading"><h2>Activity log</h2></div>
              <div className="table-wrap">
                <table>
                  <thead><tr><th>Time</th><th>Actor</th><th>Action</th><th>Entity</th><th>Details</th></tr></thead>
                  <tbody>
                    {activity.map((a: any) => (
                      <tr key={a.id}>
                        <td>{new Date(a.createdAt).toLocaleString()}</td>
                        <td>{a.actorEmail}</td>
                        <td>{a.action}</td>
                        <td>{a.entityType} {a.entityId}</td>
                        <td>{a.details}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>
          )}
        </div>
      </div>
    </div>
  );
}

export default App;
