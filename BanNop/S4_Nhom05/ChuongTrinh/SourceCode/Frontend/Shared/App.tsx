import { useEffect, useMemo, useState, type FormEvent, type ReactNode } from 'react';

type Role = 'user' | 'admin';
type Page = 'home' | 'products' | 'search' | 'cart' | 'orders' | 'profile' | 'addresses' | 'login' | 'register' | 'forgot' | 'dashboard' | 'customers' | 'inventory' | 'receipts' | 'adjust' | 'revenue' | 'cost' | 'difference';
type Product = { id: string; name: string; price: number; cost: number; stock: number; cat: string; image: string; desc: string };
type OrderLine = { productId: string; name: string; quantity: number; unitPrice: number };
type Order = { code: string; customer: string; amount: number; status: string; pay: string; date: string; email?: string; phone?: string; address?: string; paymentStatus?: string; paymentReference?: string; refundReference?: string; items?: OrderLine[]; shippingFee?: number; discount?: number; cancellationRequested?: boolean; inventoryDeducted?: boolean };
type Customer = { code: string; name: string; email: string; phone: string; status: string; active: boolean };
type Account = Pick<Customer, 'code' | 'name' | 'email' | 'phone' | 'active'>;
type ReceiptLine = { productId: string; productName: string; quantity: number; unitCost: number; total: number };
type ShippingAddress = { id: number; recipient: string; phone: string; line: string; ward: string; district: string; city: string; isDefault: boolean };
type Receipt = { code: string; supplier: string; date: string; items: ReceiptLine[] };
type CartItem = { product: Product; qty: number };
type Modal = 'product' | 'order' | 'checkout' | 'receipt' | 'address' | null;

function ProductDescription({ description }: { description: string }) {
  const [summary, specs] = description.split(/\nThông số kỹ thuật\n/i, 2);
  return <>
    <p className="product-description">{summary}</p>
    {specs && <section className="product-specs"><h3>Thông số kỹ thuật</h3><dl>{specs.split('\n').filter(Boolean).map((line) => {
      const [label, ...value] = line.split(':');
      return <div key={line}><dt>{label}</dt><dd>{value.join(':').trim()}</dd></div>;
    })}</dl></section>}
  </>;
}

const suppliers = ['Công ty TNHH DigiWorld', 'FPT Synnex Việt Nam', 'Công ty Phân phối CMC', 'An Phát Computer', 'SmartCom Việt Nam'];
function readAccount(): Account | null { try { const value = localStorage.getItem('smartshop.account'); return value ? JSON.parse(value) as Account : null; } catch { return null; } }
const money = (amount: number) => `${new Intl.NumberFormat('vi-VN').format(amount)} ₫`;
const calculateSalePrice = (cost: number, markupPercent: number) => Math.round(cost * (1 + markupPercent / 100) * 100) / 100;
function hydrateProduct(row: { id: string; name: string; desc: string | null; price: number; cost: number; cat: string; stock: number; image?: string | null }): Product {
  return { id: row.id, name: row.name, desc: row.desc ?? '', price: row.price, cost: row.cost, cat: row.cat, stock: row.stock, image: row.image ?? '' };
}
function PromoArtwork({ products }: { products: Product[] }) {
  const laptop = products.find((product) => product.cat === 'Laptop') ?? products[2];
  const phone = products.find((product) => product.cat === 'Điện thoại') ?? products[1];
  const audio = products.find((product) => product.cat === 'Âm thanh') ?? products[0];
  return <div className="promo-artwork" aria-label="Laptop, điện thoại và tai nghe SmartShop">
    <div className="promo-orbit" />
    <div className="promo-device promo-laptop"><img src={laptop?.image} alt="Laptop" /></div>
    <div className="promo-device promo-phone"><img src={phone?.image} alt="Điện thoại" /></div>
    <div className="promo-device promo-audio"><img src={audio?.image} alt="Tai nghe" /></div>
  </div>;
}
const userNav: [Page, string, string][] = [['home', 'Trang chủ', '⌂'], ['products', 'Sản phẩm', '▦'], ['cart', 'Giỏ hàng', '🛒'], ['orders', 'Đơn hàng của tôi', '▤'], ['profile', 'Thông tin cá nhân', '◉'], ['addresses', 'Địa chỉ giao hàng', '⌖']];
const adminNav: [Page, string, string][] = [['dashboard', 'Dashboard', '◫'], ['products', 'Sản phẩm', '▦'], ['customers', 'Khách hàng', '♙'], ['orders', 'Đơn hàng', '▤'], ['inventory', 'Tồn kho', '▥'], ['receipts', 'Nhập hàng', '⇧'], ['adjust', 'Điều chỉnh kho', '⚙'], ['revenue', 'Doanh thu', '↗'], ['cost', 'Chi phí nhập hàng', '↘'], ['difference', 'Chênh lệch thu–nhập', '⇄']];

export default function App({ role }: { role: Role }) {
  const [page, setPage] = useState<Page>(role === 'admin' ? 'dashboard' : 'home');
  const accountScreenOpen = page === 'login' || page === 'register' || page === 'forgot';
  const [account, setAccount] = useState<Account | null>(readAccount);
  const [products, setProducts] = useState<Product[]>([]);
  const [databaseConnected, setDatabaseConnected] = useState(false);
  const [orders, setOrders] = useState<Order[]>([]);
  const [customers, setCustomers] = useState<Customer[]>([]);
  const [receipts, setReceipts] = useState<Receipt[]>([]);
  const [addresses, setAddresses] = useState<ShippingAddress[]>([]);
  const [receiptDraft, setReceiptDraft] = useState<ReceiptLine[]>([]);
  const [cart, setCart] = useState<CartItem[]>([]);
  const [query, setQuery] = useState('');
  const [category, setCategory] = useState('');
  const [priceRange, setPriceRange] = useState('');
  const [stockOnly, setStockOnly] = useState(false);
  const [sortOrder, setSortOrder] = useState('');
  const [modal, setModal] = useState<Modal>(null);
  const [selectedId, setSelectedId] = useState('');
  const [productEditMode, setProductEditMode] = useState(false);
  const [toast, setToast] = useState('');
  const [form, setForm] = useState<Record<string, string>>({});

  useEffect(() => {
    document.body.classList.toggle('account-mode', accountScreenOpen);
    return () => document.body.classList.remove('account-mode');
  }, [accountScreenOpen]);

  useEffect(() => {
    let active = true;
    const ordersUrl = role === 'admin' ? '/api/orders' : `/api/orders?customerCode=${encodeURIComponent(account?.code ?? '__signed_out__')}`;
    const addressesUrl = `/api/addresses?customerCode=${encodeURIComponent(account?.code ?? '__signed_out__')}`;
    Promise.all([fetch('/api/products'), fetch('/api/customers'), fetch(ordersUrl), fetch('/api/receipts'), fetch(addressesUrl)])
      .then(async ([productResponse, customerResponse, orderResponse, receiptResponse, addressResponse]) => {
        if (![productResponse, customerResponse, orderResponse, receiptResponse, addressResponse].every((response) => response.ok)) throw new Error('Database API unavailable');
        return Promise.all([productResponse.json(), customerResponse.json(), orderResponse.json(), receiptResponse.json(), addressResponse.json()]) as Promise<[
          { id: string; name: string; desc: string | null; price: number; cost: number; cat: string; stock: number; image?: string | null }[],
          Customer[],
          { code: string; customer: string; email: string; phone: string; status: string; pay: string; date: string; amount: number; address: string; items: OrderLine[] }[],
          Receipt[],
          ShippingAddress[],
        ]>;
      })
      .then(([productRows, customerRows, orderRows, receiptRows, addressRows]) => {
        if (!active) return;
        setProducts(productRows.map(hydrateProduct));
        setCustomers(customerRows);
        setOrders(orderRows.map((order) => ({ ...order, paymentStatus: 'Chưa thu', shippingFee: 0, discount: 0, inventoryDeducted: order.status === 'Đang giao' || order.status === 'Hoàn thành' })));
        setReceipts(receiptRows);
        setAddresses(addressRows);
        setDatabaseConnected(true);
      })
      .catch(() => { if (active) setDatabaseConnected(false); });
    return () => { active = false; };
  }, [account?.code, role]);

  const notify = (message: string) => {
    setToast(message);
    window.setTimeout(() => setToast(''), 2400);
  };
  const navigate = (next: Page) => setPage(next);
  const addToCart = (product: Product) => {
    setCart((items) => {
      const found = items.find((item) => item.product.id === product.id);
      return found ? items.map((item) => item.product.id === product.id ? { ...item, qty: item.qty + 1 } : item) : [...items, { product, qty: 1 }];
    });
    notify('Đã thêm sản phẩm vào giỏ hàng');
  };
  const changeQuantity = (id: string, delta: number) => setCart((items) => items.map((item) => item.product.id === id ? { ...item, qty: item.qty + delta } : item).filter((item) => item.qty > 0));
  const total = cart.reduce((sum, item) => sum + item.product.price * item.qty, 0);
  const visibleProducts = useMemo(() => products.filter((product) => {
    const matchesQuery = `${product.name} ${product.cat} ${product.id}`.toLowerCase().includes(query.toLowerCase());
    const matchesPrice = !priceRange || (priceRange === 'under5' ? product.price < 5000000 : priceRange === '5to15' ? product.price >= 5000000 && product.price <= 15000000 : product.price > 15000000);
    return matchesQuery && (!category || product.cat === category) && matchesPrice && (!stockOnly || product.stock > 0);
  }).sort((a, b) => sortOrder === 'price-asc' ? a.price - b.price : sortOrder === 'price-desc' ? b.price - a.price : 0), [products, query, category, priceRange, stockOnly, sortOrder]);
  const completedRevenue = orders.filter((order) => order.status === 'Hoàn thành').reduce((sum, order) => sum + order.amount, 0);
  const pendingOrdersCount = orders.filter((order) => order.status === 'Chờ duyệt').length;
  const monthlyRevenue = Array.from({ length: 12 }, (_, index) => orders.filter((order) => order.status === 'Hoàn thành' && Number(order.date.split('/')[1]) === index + 1).reduce((sum, order) => sum + order.amount, 0));
  const maxMonthlyRevenue = Math.max(1, ...monthlyRevenue);
  const orderTotalForChart = Math.max(1, orders.length);
  const completedPercent = Math.round(orders.filter((order) => order.status === 'Hoàn thành').length / orderTotalForChart * 100);
  const shippingPercent = Math.round(orders.filter((order) => order.status === 'Đang giao').length / orderTotalForChart * 100);
  const pendingPercent = Math.round(pendingOrdersCount / orderTotalForChart * 100);
  const otherPercent = Math.max(0, 100 - completedPercent - shippingPercent - pendingPercent);
  const clearProductFilters = () => { setQuery(''); setCategory(''); setPriceRange(''); setStockOnly(false); setSortOrder(''); };
  const openModal = (kind: Modal, id = '') => { if (kind === 'checkout' && !account) { notify('\u0110ăng nhập hoặc tạo tài khoản trước khi đặt hàng.'); navigate('login'); return; } setSelectedId(id); setForm(kind === 'checkout' ? { customerCode: account?.code ?? '' } : {}); setProductEditMode(false); if (kind === 'receipt') setReceiptDraft([]); setModal(kind); };
  const closeModal = () => setModal(null);

  const submitStockAdjustment = async () => {
    const current = products.find((item) => item.id === selectedId);
    const expected = Number(form.expectedStock);
    const counted = Number(form.countedStock);
    if (!current || form.countedStock === undefined || form.countedStock.trim() === '' || !form.reason?.trim() || !Number.isInteger(counted) || counted < 0) { notify('Chọn sản phẩm, số đếm không âm và lý do kiểm kê.'); return; }
    if (current.stock !== expected) { setForm({ expectedStock: String(current.stock), countedStock: '', reason: form.reason }); notify(`Tồn kho đã đổi thành ${current.stock}. Vui lòng kiểm kê lại.`); return; }
    if (counted === current.stock) { setForm({ expectedStock: String(current.stock), countedStock: '', reason: '' }); notify('Số đếm khớp tồn kho; không cần điều chỉnh.'); return; }
    try {
      const response = await fetch('/api/stock-adjustments', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ productCode: current.id, expectedStock: expected, countedStock: counted, reason: form.reason.trim() }) });
      if (!response.ok) { const problem = await response.json(); throw new Error(problem.message ?? 'Không lưu được điều chỉnh kho.'); }
      setProducts((items) => items.map((item) => item.id === current.id ? { ...item, stock: counted } : item));
      setForm({ expectedStock: String(counted), countedStock: '', reason: '' });
      notify(`Đã lưu kiểm kê ${current.id} vào database (${current.stock} → ${counted}).`);
    } catch (error) { notify(error instanceof Error ? error.message : 'Không kết nối được backend.'); }
  };

  const persistOrderStatus = async (order: Order, status: string) => {
    try {
      const response = await fetch('/api/orders/' + encodeURIComponent(order.code) + '/status', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ status }) });
      if (!response.ok) { const problem = await response.json(); throw new Error(problem.message ?? 'Không cập nhật được đơn hàng.'); }
      const result: { stockChanges?: { id: string; stock: number }[] } = await response.json();
      for (const change of result.stockChanges ?? []) setProducts((items) => items.map((item) => item.id === change.id ? { ...item, stock: change.stock } : item));
      return true;
    } catch (error) { notify(error instanceof Error ? error.message : 'Không kết nối được backend.'); return false; }
  };

  const pageTitle: Record<Page, string> = {
    home: 'Khám phá công nghệ mới', products: 'Sản phẩm', search: 'Sản phẩm', cart: 'Giỏ hàng của bạn', orders: role === 'admin' ? 'Quản lý đơn hàng' : 'Đơn hàng của tôi', profile: 'Thông tin cá nhân', addresses: 'Địa chỉ giao hàng', login: 'Đăng nhập', register: 'Tạo tài khoản', forgot: 'Khôi phục mật khẩu', dashboard: 'Chào mừng trở lại, Admin', customers: 'Quản lý khách hàng', inventory: 'Tồn kho', receipts: 'Ghi nhận nhập hàng', adjust: 'Điều chỉnh tồn kho', revenue: 'Thống kê doanh thu', cost: 'Chi phí nhập hàng', difference: 'Chênh lệch thu–nhập',
  };
  const pageSubtitle: Record<Page, string> = {
    home: 'Chọn thiết bị phù hợp với nhu cầu của bạn.', products: 'Khám phá danh mục sản phẩm đang kinh doanh.', search: 'Tìm thiết bị theo tên hoặc danh mục.', cart: 'Kiểm tra sản phẩm trước khi tiến hành đặt hàng.', orders: 'Theo dõi tiến độ và xem chi tiết các đơn hàng.', profile: 'Cập nhật thông tin tài khoản của bạn.', addresses: 'Quản lý địa chỉ nhận hàng của bạn.', login: role === 'admin' ? 'Đăng nhập quản trị' : 'Đăng nhập để tiếp tục mua sắm.', register: 'Tạo tài khoản SmartShop để nhận ưu đãi.', forgot: 'Nhập email để nhận hướng dẫn khôi phục mật khẩu.', dashboard: 'Tổng quan hoạt động kinh doanh SmartShop hôm nay.', customers: 'Tra cứu tài khoản và quản lý trạng thái khách hàng.', inventory: 'Theo dõi số lượng hiện có và cảnh báo hàng sắp hết.', receipts: 'Ghi nhận các lô hàng nhập vào kho.', adjust: 'Điều chỉnh theo kết quả kiểm kê thực tế.', revenue: 'Doanh thu được tính từ các đơn hàng hoàn thành.', cost: 'Tổng hợp giá trị phiếu nhập đã ghi nhận.', difference: 'Chênh lệch thu–nhập không phải là lợi nhuận.',
  };

  const Header = ({ title, subtitle, action }: { title: string; subtitle: ReactNode; action?: ReactNode }) => (
    <div className="welcome"><div><div className="eyebrow">SMARTSHOP {role === 'admin' ? 'ADMIN' : 'STORE'}</div><h1 className="h1">{title}</h1><div className="sub">{subtitle}</div></div>{action}</div>
  );
  const Stat = ({ label, value, icon, trend }: { label: string; value: string; icon: string; trend: string }) => (
    <div className="stat"><div className="stathead"><span>{label}</span><span className="staticon">{icon}</span></div><div className="statvalue">{value}</div><div className="trend">{trend}</div></div>
  );
  const Status = ({ value }: { value: string }) => {
    const cls = value === 'Hoàn thành' || value === 'Hoạt động' ? 's-done' : value === 'Chờ duyệt' ? 's-wait' : value === 'Đã hủy' || value === 'Đang khóa' ? 's-cancel' : 's-ship';
    return <span className={`status ${cls}`}>{value}</span>;
  };
  const ProductCard = ({ product }: { product: Product }) => (
    <article className="product"><div className="productimg">{product.image ? <img src={product.image} alt={product.name} loading="lazy" /> : <span className="muted">Ch&#432;a c&#243; &#7843;nh</span>}</div><div className="productbody"><div className="productname">{product.name}</div><div className="price">{money(product.price)}</div><div className="productmeta">{product.cat} · Còn {product.stock} sản phẩm</div><div className="productactions"><button className="btn secondary small" onClick={() => openModal('product', product.id)}>Chi tiết</button><button className="btn small violet" onClick={() => addToCart(product)}>Thêm giỏ</button></div></div></article>
  );
  const OrderTable = ({ list }: { list: Order[] }) => (
    <div className="tablewrap"><table><thead><tr><th>MÃ ĐƠN</th><th>KHÁCH HÀNG</th><th>NGÀY</th><th>TỔNG TIỀN</th><th>THANH TOÁN</th><th>TRẠNG THÁI</th><th /></tr></thead><tbody>{list.map((order) => <tr key={order.code}><td><b>{order.code}</b></td><td>{order.customer}</td><td>{order.date}</td><td><b>{money(order.amount)}</b></td><td>{order.pay}</td><td><Status value={order.status} /></td><td><button className="btn secondary small" onClick={() => openModal('order', order.code)}>Chi tiết</button></td></tr>)}</tbody></table></div>
  );

  const submitModal = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (modal === 'checkout') {
      if (!cart.length) { notify('Giỏ hàng đang trống'); closeModal(); return; }
      try {
        const response = await fetch('/api/orders', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ customerCode: account?.code, paymentMethod: form.payment === 'COD' ? 'COD' : 'TRANSFER', items: cart.map(({ product, qty }) => ({ productCode: product.id, quantity: qty })) }) });
        if (!response.ok) throw new Error((await response.json()).message ?? 'Không ghi được đơn hàng vào database.');
        const created: { code: string; amount: number; customer: Pick<Customer, 'name' | 'email' | 'phone'> } = await response.json();
        const newOrder: Order = { code: created.code, customer: created.customer.name, email: created.customer.email, phone: created.customer.phone, address: '', amount: created.amount, status: 'Chờ duyệt', pay: form.payment?.includes('COD') ? 'COD' : 'Chuyển khoản', paymentStatus: 'Chưa thu', date: new Date().toLocaleDateString('vi-VN'), items: cart.map(({ product, qty }) => ({ productId: product.id, name: product.name, quantity: qty, unitPrice: product.price })), shippingFee: 0, discount: 0, inventoryDeducted: false };
        setOrders((items) => [newOrder, ...items]); setCart([]); closeModal(); navigate('orders'); notify(`Đặt hàng đã lưu vào database · ${newOrder.code}`);
      } catch (error) { notify(error instanceof Error ? error.message : 'Không kết nối được backend.'); }
      return;
    }
    if (modal === 'product') {
      const previous = products.find((item) => item.id === selectedId);
      const code = previous?.id ?? '';
      const cost = Number(form.cost); const markupPercent = Number(form.markupPercent ?? 30); const price = calculateSalePrice(cost, markupPercent);
      if (!form.name?.trim() || !Number.isFinite(cost) || cost <= 0 || !Number.isFinite(markupPercent) || markupPercent < 0 || markupPercent > 1000 || !form.cat?.trim()) { notify('Kiểm tra tên, danh mục, thương hiệu và các trường giá/mô tả bắt buộc'); return; }
      const product: Product = { id: code, name: form.name.trim(), price, cost, cat: form.cat.trim(), stock: previous?.stock ?? 0, image: form.image?.trim() || previous?.image || '', desc: form.desc.trim() };
      try {
        const response = await fetch(productEditMode && previous ? '/api/products/' + encodeURIComponent(previous.id) : '/api/products', { method: productEditMode && previous ? 'PUT' : 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ name: product.name, description: product.desc, price: product.price, cost: product.cost, markupPercent, category: product.cat, imageUrl: product.image }) });
        if (!response.ok) throw new Error('Không lưu được sản phẩm vào database.');
        const saved: { id?: string } = await response.json();
        product.id = saved.id ?? code;
        if (productEditMode && previous) { setProducts((items) => items.map((item) => item.id === selectedId ? product : item)); closeModal(); notify(`Đã cập nhật ${product.id} · ${product.name} trong database`); return; }
        setProducts((items) => [...items, { ...product, stock: 0 }]); closeModal(); notify(`Đã tạo ${product.id} trong database`);
      } catch (error) { notify(error instanceof Error ? error.message : 'Không kết nối được backend.'); }
      return;
    }
    if (modal === 'receipt') {
      if (!receiptDraft.length) { notify('Thêm ít nhất một dòng sản phẩm vào phiếu nhập'); return; }
      let code: string;
      try {
        const response = await fetch('/api/receipts', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ supplierName: form.supplier || suppliers[0], items: receiptDraft.map((line) => ({ productCode: line.productId, quantity: line.quantity, unitCost: line.unitCost })) }) });
        if (!response.ok) throw new Error((await response.json()).message ?? 'Không ghi được phiếu nhập vào database.');
        code = (await response.json()).code;
      } catch (error) { notify(error instanceof Error ? error.message : 'Không kết nối được backend.'); return; }
      const receipt: Receipt = { code, supplier: form.supplier || suppliers[0], date: new Date().toLocaleDateString('vi-VN'), items: receiptDraft };
      setReceipts((items) => [receipt, ...items]);
      setProducts((items) => items.map((product) => {
        const incoming = receiptDraft.filter((line) => line.productId === product.id);
        if (!incoming.length) return product;
        return { ...product, stock: product.stock + incoming.reduce((sum, line) => sum + line.quantity, 0), cost: incoming[incoming.length - 1].unitCost };
      }));
      setReceiptDraft([]); closeModal(); notify(`Đã lưu phiếu nhập ${code} vào database`); return;
    }
    if (modal === 'address') {
      if (!account) { notify('Sign in before adding an address.'); closeModal(); navigate('login'); return; }
      try {
        const response = await fetch('/api/addresses', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ customerCode: account.code, recipient: form.recipient, phone: form.phone, line: form.line, ward: form.ward, district: form.district, city: form.city, isDefault: form.isDefault === 'yes' || addresses.length === 0 }) });
        const result = await response.json();
        if (!response.ok) throw new Error(result.message ?? result.detail ?? 'Could not save the address.');
        const address: ShippingAddress = { id: result.id, recipient: form.recipient ?? '', phone: form.phone ?? '', line: form.line ?? '', ward: form.ward ?? '', district: form.district ?? '', city: form.city ?? '', isDefault: form.isDefault === 'yes' || addresses.length === 0 };
        setAddresses((rows) => address.isDefault ? [address, ...rows.map((row) => ({ ...row, isDefault: false }))] : [address, ...rows]);
        closeModal(); setForm({}); notify('Address saved to the database.');
      } catch (error) { notify(error instanceof Error ? error.message : 'Could not connect to the backend.'); }
      return;
    }
    if (modal === 'order') {
      const order = orders.find((item) => item.code === selectedId);
      if (!order) return;
      const action = form.orderAction;
      const lines = order.items ?? [];
      if (!action) { notify('Chọn thao tác cần thực hiện cho đơn hàng.'); return; }
      if (action === 'approve') {
        if (order.pay !== 'COD' && (form.paymentConfirmed !== 'yes' || Number(form.confirmedAmount) !== order.amount || !form.paymentReference?.trim())) { notify('Cần đối chiếu đúng tổng tiền đơn, xác nhận sao kê và nhập mã giao dịch.'); return; }
        setOrders((items) => items.map((item) => item.code === order.code ? { ...item, status: 'Đã duyệt', paymentStatus: order.pay === 'COD' ? 'Chưa thu' : 'Đã thu', paymentReference: order.pay === 'COD' ? undefined : form.paymentReference?.trim() } : item));
        closeModal(); notify(order.pay === 'COD' ? 'Đã duyệt đơn COD; tiền vẫn ở trạng thái chưa thu.' : 'Đã đối chiếu khoản chuyển và duyệt đơn.'); return;
      }
      if (action === 'reject' || action === 'cancel') {
        if (order.inventoryDeducted) { notify('Đơn đã xuất giao; cần nhận hàng hoàn về đạt điều kiện trước khi hủy.'); return; }
        if (order.pay !== 'COD' && form.statementChecked !== 'yes') { notify('Cần kiểm tra sao kê ngân hàng trước khi xử lý đơn chuyển khoản.'); return; }
        const transferReceived = order.paymentStatus === 'Đã thu' || (order.pay !== 'COD' && form.paymentFound === 'yes');
        if (order.pay !== 'COD' && form.paymentFound === 'yes' && (Number(form.confirmedAmount) !== order.amount || !form.paymentReference?.trim())) { notify('Khoản chuyển tìm thấy phải khớp tổng tiền đơn và có mã giao dịch ngân hàng.'); return; }
        if (transferReceived && (form.refundConfirmed !== 'yes' || !form.refundReference?.trim())) { notify('Hãy xác nhận đã hoàn tiền ngoài hệ thống và nhập mã tham chiếu hoàn.'); return; }
        if (!(await persistOrderStatus(order, 'Đã hủy'))) return;
        setOrders((items) => items.map((item) => item.code === order.code ? { ...item, status: 'Đã hủy', paymentStatus: transferReceived ? 'Đã thu' : item.paymentStatus, paymentReference: order.pay !== 'COD' && form.paymentFound === 'yes' ? form.paymentReference?.trim() : item.paymentReference, cancellationRequested: false, refundReference: transferReceived ? form.refundReference?.trim() : undefined } : item));
        closeModal(); notify('Đơn hàng đã được hủy và ghi nhận.'); return;
      }
      if (action === 'reject_cancel') { setOrders((items) => items.map((item) => item.code === order.code ? { ...item, cancellationRequested: false } : item)); closeModal(); notify('Đã từ chối yêu cầu hủy; đơn hàng tiếp tục xử lý.'); return; }
      if (action === 'dispatch') {
        if (order.pay !== 'COD' && order.paymentStatus !== 'Đã thu') { notify('Đơn chuyển khoản phải được xác nhận đã thu trước khi xuất giao.'); return; }
        if (!lines.length || lines.some((line) => (products.find((product) => product.id === line.productId)?.stock ?? -1) < line.quantity)) { notify('Tồn kho không đủ cho đơn này; chưa xuất giao.'); return; }
        if (!(await persistOrderStatus(order, 'Đang giao'))) return;
        setOrders((items) => items.map((item) => item.code === order.code ? { ...item, status: 'Đang giao', inventoryDeducted: true } : item)); closeModal(); notify('Đã xuất giao và trừ tồn trong cùng thao tác demo.'); return;
      }
      if (action === 'delivered') {
        if (order.pay === 'COD' && !form.cashReceived) { notify('Xác nhận đã nhận đủ tiền COD trước khi hoàn tất đơn.'); return; }
        if (!(await persistOrderStatus(order, 'Hoàn thành'))) return;
        setOrders((items) => items.map((item) => item.code === order.code ? { ...item, status: 'Hoàn thành', paymentStatus: order.pay === 'COD' ? 'Đã thu' : item.paymentStatus } : item)); closeModal(); notify('Đã ghi nhận giao hàng thành công.'); return;
      }
      if (action === 'failed') { if (!(await persistOrderStatus(order, 'Giao thất bại'))) return;
        setOrders((items) => items.map((item) => item.code === order.code ? { ...item, status: 'Giao thất bại' } : item)); closeModal(); notify('Đã ghi nhận giao thất bại; tồn chỉ tăng khi nhận lại hàng đạt điều kiện.'); return; }
      if (action === 'return') {
        if (!form.returnSaleable) { notify('Chỉ nhận lại tồn khi đã nhận đủ hàng và xác nhận còn bán được.'); return; }
        if (order.inventoryDeducted) setProducts((items) => items.map((product) => { const line = lines.find((entry) => entry.productId === product.id); return line ? { ...product, stock: product.stock + line.quantity } : product; }));
        setOrders((items) => items.map((item) => item.code === order.code ? { ...item, inventoryDeducted: false } : item)); closeModal(); notify('Đã nhận lại hàng đủ điều kiện và cộng tồn kho.'); return;
      }
      return;
    }
    closeModal(); notify('Đã lưu thông tin demo');
  };

  const renderHome = () => <div className="store-home">
    <Header title="Khám phá công nghệ mới ✨" subtitle="Chọn thiết bị phù hợp với nhu cầu của bạn." />
    <section className="banner"><div className="banner-copy"><span className="pill">SMARTSHOP SELECTION</span><h2>Công nghệ dẫn đầu xu hướng</h2><p>Ưu đãi lên đến 50% cho laptop, điện thoại và thiết bị âm thanh.</p><button className="btn violet" onClick={() => navigate('products')}>Mua ngay →</button></div><PromoArtwork products={products} /></section>
    <div className="panelhead"><div className="paneltitle">Sản phẩm nổi bật</div><button className="btn secondary small" onClick={() => navigate('products')}>Xem tất cả</button></div><div className="products">{products.slice(0, 3).map((product) => <ProductCard key={product.id} product={product} />)}</div>
    <section className="panel section-gap"><div className="panelhead"><div className="paneltitle">Đơn hàng gần đây</div><button className="btn secondary small" onClick={() => navigate('orders')}>Lịch sử đơn</button></div><OrderTable list={orders.slice(0, 2)} /></section>
  </div>;

  const renderProducts = () => <><Header title={pageTitle[page]} subtitle={pageSubtitle[page]} /><section className="catalog-filters" aria-label="Bộ lọc sản phẩm"><div className="catalog-search"><input value={query} onChange={(event) => setQuery(event.target.value)} placeholder="Nhập tên hoặc mã sản phẩm..." aria-label="Tìm sản phẩm" /></div><div className="catalog-filter-row"><select value={category} onChange={(event) => setCategory(event.target.value)} aria-label="Lọc theo danh mục"><option value="">Tất cả danh mục</option>{Array.from(new Set(products.map((product) => product.cat)).values()).map((item) => <option key={item}>{item}</option>)}</select><select value={priceRange} onChange={(event) => setPriceRange(event.target.value)} aria-label="Lọc theo giá"><option value="">Mọi mức giá</option><option value="under5">Dưới 5 triệu</option><option value="5to15">5 đến 15 triệu</option><option value="over15">Trên 15 triệu</option></select><select value={sortOrder} onChange={(event) => setSortOrder(event.target.value)} aria-label="Sắp xếp sản phẩm"><option value="">Sắp xếp: Mặc định</option><option value="price-asc">Giá: thấp đến cao</option><option value="price-desc">Giá: cao đến thấp</option></select><label className="stock-filter"><input type="checkbox" checked={stockOnly} onChange={(event) => setStockOnly(event.target.checked)} /> Còn hàng</label><button className="clear-filters" onClick={clearProductFilters}>Xóa bộ lọc</button></div></section><div className="catalog-summary">Hiển thị <b>{visibleProducts.length}</b> / {products.length} sản phẩm</div><div className="products">{visibleProducts.length ? visibleProducts.map((product) => <ProductCard key={product.id} product={product} />) : <div className="empty">Không tìm thấy sản phẩm phù hợp.</div>}</div></>;

  const renderCart = () => <><Header title={pageTitle.cart} subtitle={pageSubtitle.cart} /><div className="layout2"><section className="panel"><div className="paneltitle">Sản phẩm ({cart.length})</div>{cart.length ? cart.map(({ product, qty }) => <div className="cart-row" key={product.id}><img src={product.image} alt="" /><div className="cart-info"><b>{product.name}</b><div className="productmeta">{money(product.price)}</div><button className="text-button" onClick={() => setCart((items) => items.filter((item) => item.product.id !== product.id))}>Xóa</button></div><div className="quantity"><button className="btn secondary small" onClick={() => changeQuantity(product.id, -1)}>−</button><b>{qty}</b><button className="btn secondary small" onClick={() => changeQuantity(product.id, 1)}>+</button></div></div>) : <div className="empty">Giỏ hàng trống. <button className="btn small violet" onClick={() => navigate('products')}>Mua sắm ngay</button></div>}</section><section className="panel"><div className="paneltitle">Tóm tắt đơn hàng</div><div className="summary-row"><span>Tạm tính</span><b>{money(total)}</b></div><div className="summary-row summary-total"><b>Tổng thanh toán</b><b className="price">{money(total)}</b></div><button className="btn violet full-width" onClick={() => openModal('checkout')}>Tiến hành đặt hàng</button><p className="muted">Đơn hàng được lưu vào database; thanh toán xác nhận ngoài hệ thống.</p></section></div></>;

  const renderOrders = () => <><Header title={pageTitle.orders} subtitle={pageSubtitle.orders} />{role === 'user' && !account ? <section className="panel empty">&#272;&#259;ng nh&#7853;p &#273;&#7875; xem &#273;&#417;n h&#224;ng c&#7911;a b&#7841;n. <button className="btn violet" onClick={() => navigate('login')}>&#272;&#259;ng nh&#7853;p</button></section> : <section className="panel"><div className="toolbar"><input value={query} onChange={(event) => setQuery(event.target.value)} placeholder="Tìm mã đơn hoặc tên khách hàng..." /><select value={category} onChange={(event) => setCategory(event.target.value)}><option value="">Tất cả trạng thái</option>{['Chờ duyệt', 'Đang giao', 'Hoàn thành', 'Đã hủy'].map((status) => <option key={status}>{status}</option>)}</select></div><OrderTable list={orders.filter((order) => `${order.code} ${order.customer}`.toLowerCase().includes(query.toLowerCase()) && (!category || order.status === category))} /></section>}</>;

  const renderAdminDashboard = () => <><Header title="Chào mừng trở lại, Admin 👋" subtitle={pageSubtitle.dashboard} /><div className="cards"><Stat label="Doanh thu hoàn thành" value={money(completedRevenue)} icon="↗" trend="Tổng đơn hàng hoàn thành từ database" /><Stat label="Tổng đơn hàng" value={`${orders.length}`} icon="▤" trend={`${pendingOrdersCount} đơn chờ duyệt trong database`} /><Stat label="Chờ duyệt" value={`${pendingOrdersCount}`} icon="◷" trend="Cần xử lý sớm" /><Stat label="Sản phẩm" value={`${products.length}`} icon="▦" trend={`${products.filter((product) => product.stock < 10).length} sản phẩm sắp hết hàng`} /></div><div className="dashboardgrid"><section className="panel"><div className="panelhead"><div><div className="paneltitle">Tổng quan doanh thu</div><div className="panelnote">Doanh thu đơn hoàn thành theo tháng</div></div><span className="pill">Năm 2026</span></div><div className="chart">{monthlyRevenue.map((amount, index) => <div className="barwrap" key={index}><div className={`bar ${index % 3 === 0 ? 'alt' : ''}`} style={{ height: `${amount === 0 ? 2 : Math.max(8, amount / maxMonthlyRevenue * 100)}%` }} /><div className="barlabel">T{index + 1}</div></div>)}</div><div className="legend chart-legend"><span>Doanh thu</span></div></section><section className="panel"><div className="panelhead"><div><div className="paneltitle">Phân loại đơn hàng</div><div className="panelnote">Tổng quan trạng thái</div></div></div><div className="donutbox"><div className="donut" style={{ background: `conic-gradient(#766de1 0 ${completedPercent}%, #9c95fa ${completedPercent}% ${completedPercent + shippingPercent}%, #d9d7fa ${completedPercent + shippingPercent}% ${completedPercent + shippingPercent + pendingPercent}%, #e8e8f3 ${completedPercent + shippingPercent + pendingPercent}%)` }} /><div className="legendlist"><div><i className="dot dot-purple" />Hoàn thành <b>{completedPercent}%</b></div><div><i className="dot dot-lilac" />Đang giao <b>{shippingPercent}%</b></div><div><i className="dot dot-pale" />Chờ duyệt <b>{pendingPercent}%</b></div><div><i className="dot dot-gray" />Khác <b>{otherPercent}%</b></div></div></div></section><section className="panel dashboard-orders"><div className="panelhead"><div><div className="paneltitle">Đơn hàng gần đây</div><div className="panelnote">Theo dõi đơn mới nhất trong hệ thống</div></div><button className="btn secondary small" onClick={() => navigate('orders')}>Xem tất cả</button></div><OrderTable list={orders.slice(0, 4)} /></section></div></>;

  const renderAdminProducts = () => <><Header title="Quản lý sản phẩm" subtitle="Theo dõi và cập nhật danh sách sản phẩm." action={<button className="btn violet" onClick={() => openModal('product')}>+ Thêm sản phẩm</button>} /><section className="panel"><div className="toolbar"><input value={query} onChange={(event) => setQuery(event.target.value)} placeholder="Tìm sản phẩm, mã..." /></div><div className="tablewrap"><table><thead><tr><th>SẢN PHẨM</th><th>MÃ</th><th>GIÁ</th><th>TỒN KHO</th><th>TRẠNG THÁI</th><th>THAO T&#193;C</th></tr></thead><tbody>{visibleProducts.map((product) => <tr key={product.id}><td><div className="table-product">{product.image && <img src={product.image} alt="" />}<b>{product.name}</b></div></td><td>{product.id}</td><td>{money(product.price)}</td><td>{product.stock}</td><td><Status value="Hoạt động" /></td><td><button className="btn secondary small" onClick={() => openModal('product', product.id)}>Chi ti&#7871;t / s&#7917;a</button></td></tr>)}</tbody></table></div></section></>;

  const renderCustomers = () => <><Header title={pageTitle.customers} subtitle={pageSubtitle.customers} /><section className="panel"><div className="toolbar"><input value={query} onChange={(event) => setQuery(event.target.value)} placeholder="Tìm tên, email, số điện thoại..." /></div><div className="tablewrap"><table><thead><tr><th>KHÁCH HÀNG</th><th>EMAIL</th><th>SỐ ĐIỆN THOẠI</th><th>TRẠNG THÁI</th><th>THAO TÁC</th></tr></thead><tbody>{customers.filter((customer) => `${customer.name} ${customer.email} ${customer.phone}`.toLowerCase().includes(query.toLowerCase())).map((customer) => <tr key={customer.email}><td><b>{customer.name}</b></td><td>{customer.email}</td><td>{customer.phone}</td><td><Status value={customer.status} /></td><td><button className="btn secondary small" onClick={async () => { const status = customer.status === 'Hoạt động' ? 'Đang khóa' : 'Hoạt động'; try { const response = await fetch('/api/customers/' + encodeURIComponent(customer.email) + '/status', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ status }) }); if (!response.ok) throw new Error('Không cập nhật được khách hàng trong database.'); setCustomers((items) => items.map((item) => item.email === customer.email ? { ...item, status } : item)); } catch (error) { notify(error instanceof Error ? error.message : 'Không kết nối được backend.'); } }}>{customer.status === 'Hoạt động' ? 'Khóa' : 'Mở khóa'}</button></td></tr>)}</tbody></table></div></section></>;

  const renderInventory = () => <><Header title={pageTitle.inventory} subtitle={pageSubtitle.inventory} /><div className="cards"><Stat label="Tổng mã sản phẩm" value={`${products.length}`} icon="▦" trend="Danh sách đang quản lý" /><Stat label="Tổng số lượng" value={`${products.reduce((sum, product) => sum + product.stock, 0)}`} icon="▥" trend="Đơn vị sản phẩm" /><Stat label="Sắp hết hàng" value={`${products.filter((product) => product.stock < 10).length}`} icon="⚠" trend="Ngưỡng cảnh báo: dưới 10" /><Stat label="Cần kiểm tra" value="3" icon="⌕" trend="Theo dõi nhập hàng" /></div><section className="panel"><div className="tablewrap"><table><thead><tr><th>SẢN PHẨM</th><th>MÃ</th><th>TỒN KHO</th><th>TRẠNG THÁI</th></tr></thead><tbody>{products.map((product) => <tr key={product.id}><td>{product.name}</td><td>{product.id}</td><td><b>{product.stock}</b></td><td><Status value={product.stock < 10 ? 'Chờ duyệt' : 'Hoạt động'} /></td></tr>)}</tbody></table></div></section></>;

  const renderProfile = () => <><Header title={pageTitle.profile} subtitle={pageSubtitle.profile} /><section className="profile-layout"><div className="profile-intro"><div className="profile-avatar">{account?.name.split(/\s+/).slice(-2).map((part) => part[0]).join('').toUpperCase() ?? 'U'}</div><div><span className="profile-kicker">T&#192;I KHO&#7842;N KH&#193;CH H&#192;NG</span><h2>{account?.name ?? 'Ch\u01b0a đăng nhập'}</h2><p>{account ? `M\u00e3 kh\u00e1ch h\u00e0ng ${account.code} \u00b7 T\u00e0i kho\u1ea3n SmartShop` : '\u0110ăng nhập để xem hồ sơ và đơn hàng.'}</p></div></div><section className="panel form-panel profile-form"><div className="paneltitle">Th&#244;ng tin t&#224;i kho&#7843;n</div>{account ? <><div className="summary-row"><span>Email</span><b>{account.email}</b></div><div className="summary-row"><span>&#272;i&#7879;n tho&#7841;i</span><b>{account.phone}</b></div><div className="summary-row"><span>Tr&#7841;ng th&#225;i</span><b>{account.active ? '\u0110ang hoạt động' : '\u0110ã khóa'}</b></div><button className="btn secondary" onClick={() => { localStorage.removeItem('smartshop.account'); setAccount(null); setOrders([]); notify('\u0110ã đăng xuất.'); }}>\u0110ăng xuất</button></> : <button className="btn violet" onClick={() => navigate('login')}>\u0110ăng nhập</button>}</section></section></>;


  const renderAddresses = () => <><Header title={pageTitle.addresses} subtitle={pageSubtitle.addresses} action={account ? <button className="btn violet" onClick={() => openModal('address')}>+ Th&#234;m &#273;&#7883;a ch&#7881;</button> : undefined} />{!account ? <section className="panel empty">&#272;&#259;ng nh&#7853;p &#273;&#7875; xem v&#224; l&#432;u &#273;&#7883;a ch&#7881; giao h&#224;ng. <button className="btn violet" onClick={() => navigate('login')}>&#272;&#259;ng nh&#7853;p</button></section> : addresses.length ? <div className="address-grid">{addresses.map((address) => <section className="address-card" key={address.id}><div className="address-card-top"><div className="address-icon">&#8962;</div>{address.isDefault && <span className="address-default">&#10003; M&#7862;C &#272;&#7882;NH</span>}</div><div className="address-recipient"><h3>{address.recipient}</h3><span>{address.phone}</span></div><p className="address-text">{address.line}<br />{[address.ward, address.district, address.city].filter(Boolean).join(', ')}</p><div className="address-card-bottom"><span>&#272;&#7883;a ch&#7881; giao h&#224;ng</span></div></section>)}</div> : <section className="panel empty">Ch&#432;a c&#243; &#273;&#7883;a ch&#7881; giao h&#224;ng trong database. <button className="btn violet" onClick={() => openModal('address')}>Th&#234;m &#273;&#7883;a ch&#7881;</button></section>}</>;


  const handleAccountSubmit = async (event: FormEvent<HTMLFormElement>, mode: 'login' | 'register') => {
    event.preventDefault();
    try {
      const response = await fetch(`/api/auth/${mode}`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(mode === 'login' ? { email: form.email, password: form.password } : { name: form.name, email: form.email, phone: form.phone, password: form.password }) });
      const result = await response.json().catch(() => ({}));
      if (!response.ok) throw new Error(result.message ?? result.detail ?? (response.status === 401 ? 'Email ho\u1eb7c m\u1eadt kh\u1ea9u kh\u00f4ng \u0111\u00fang.' : 'Kh\u00f4ng th\u1ec3 x\u00e1c th\u1ef1c t\u00e0i kho\u1ea3n.'));
      const signedIn = result as Account;
      localStorage.setItem('smartshop.account', JSON.stringify(signedIn));
      setAccount(signedIn);
      setForm({});
      navigate('home');
      notify(mode === 'login' ? 'Đăng nhập thành công.' : 'Tài khoản đã được tạo và lưu vào database.');
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Kh\u00f4ng k\u1ebft n\u1ed1i \u0111\u01b0\u1ee3c backend.');
    }
  };

  const renderAccountPage = () => {
    const isCustomer = role === 'user';
    const accountMode = isCustomer ? page : 'login';
    const title = accountMode === 'register' ? 'Tạo tài khoản' : accountMode === 'forgot' ? 'Quên mật khẩu?' : isCustomer ? 'Chào mừng bạn trở lại' : 'Đăng nhập quản trị';
    const subtitle = accountMode === 'register' ? 'Đăng ký để theo dõi đơn hàng và nhận ưu đãi.' : accountMode === 'forgot' ? 'Nhập email để nhận hướng dẫn khôi phục mật khẩu.' : isCustomer ? 'Đăng nhập để tiếp tục khám phá SmartShop.' : 'Đăng nhập khu vực quản trị SmartShop.';
    return <div className={`account-screen account-${role}`}>
      <section className="account-promo">
        <div className="account-brand"><span className="brandmark">S</span><span>SmartShop</span><span className="brand-context">{isCustomer ? 'STORE' : 'ADMIN'}</span></div>
        <div className="account-message"><span className="pill">{isCustomer ? 'SMARTSHOP STORE' : 'SMARTSHOP MANAGEMENT'}</span><h1>{isCustomer ? 'Công nghệ dẫn đầu xu hướng' : 'Quản trị cửa hàng thông minh'}</h1><p>{isCustomer ? 'Ưu đãi đến 50% cho những thiết bị bạn yêu thích.' : 'Theo dõi đơn hàng, kho hàng và hoạt động kinh doanh.'}</p></div>
        <PromoArtwork products={products} />
        <div className="account-promo-foot">{isCustomer ? 'Thiết bị chính hãng · Ưu đãi mỗi ngày' : 'Khu vực dành riêng cho quản trị viên'}</div>
      </section>
      <section className="account-form-side">
        <button className="account-close" onClick={() => navigate(role === 'admin' ? 'dashboard' : 'home')} aria-label="Đóng">×</button>
        <div className="account-form-card">
          <div className="account-form-brand"><span className="brandmark">S</span><b>SmartShop</b></div>
          <h2>{title}</h2><p className="muted">{subtitle}</p>
          {accountMode === 'register' && isCustomer && <form className="account-form" onSubmit={(event) => handleAccountSubmit(event, 'register')}>
            <label className="field"><span>Họ và tên</span><input required autoComplete="name" placeholder="Nguyễn Văn A" value={form.name ?? ''} onChange={(event) => setForm({ ...form, name: event.target.value })} /></label>
            <label className="field"><span>Email</span><input required type="email" autoComplete="email" placeholder="name@example.com" value={form.email ?? ''} onChange={(event) => setForm({ ...form, email: event.target.value })} /></label>
            <label className="field"><span>Số điện thoại</span><input required type="tel" autoComplete="tel" placeholder="09xxxxxxxx" value={form.phone ?? ''} onChange={(event) => setForm({ ...form, phone: event.target.value })} /></label>
            <label className="field"><span>Mật khẩu</span><input required type="password" autoComplete="new-password" placeholder="Tạo mật khẩu" value={form.password ?? ''} onChange={(event) => setForm({ ...form, password: event.target.value })} /></label>
            <button className="btn violet full-width" type="submit">Tạo tài khoản</button>
          </form>}
          {accountMode === 'forgot' && isCustomer && <form className="account-form" onSubmit={(event) => { event.preventDefault(); notify('Kh\u00f4i ph\u1ee5c m\u1eadt kh\u1ea9u ch\u01b0a \u0111\u01b0\u1ee3c c\u1ea5u h\u00ecnh trong database.'); }}>
            <label className="field"><span>Email</span><input required type="email" autoComplete="email" placeholder="name@example.com" value={form.email ?? ''} onChange={(event) => setForm({ ...form, email: event.target.value })} /></label>
            <button className="btn violet full-width" type="submit">Gửi hướng dẫn</button>
          </form>}
          {accountMode === 'login' && <form className="account-form" onSubmit={(event) => handleAccountSubmit(event, 'login')}>
            <label className="field"><span>Email</span><input required type="email" autoComplete="username" placeholder="name@example.com" value={form.email ?? ''} onChange={(event) => setForm({ ...form, email: event.target.value })} /></label>
            <label className="field"><span>Mật khẩu</span><input required type="password" autoComplete="current-password" placeholder="Nhập mật khẩu" value={form.password ?? ''} onChange={(event) => setForm({ ...form, password: event.target.value })} /></label>
            {isCustomer && <div className="account-form-options"><label><input type="checkbox" /> Ghi nhớ đăng nhập</label><button type="button" className="link-button" onClick={() => { setForm({}); navigate('forgot'); }}>Quên mật khẩu?</button></div>}
            <button className="btn violet full-width" type="submit">Đăng nhập</button>
          </form>}
          {isCustomer && <div className="account-form-switch">{accountMode === 'register' ? <>Đã có tài khoản? <button className="link-button" onClick={() => { setForm({}); navigate('login'); }}>Đăng nhập</button></> : accountMode === 'forgot' ? <button className="link-button" onClick={() => { setForm({}); navigate('login'); }}>Quay lại đăng nhập</button> : <>Chưa có tài khoản? <button className="link-button" onClick={() => { setForm({}); navigate('register'); }}>Đăng ký</button></>}</div>}
        </div>
      </section>
    </div>;
  };

  const renderFinance = () => {
    const isRevenue = page === 'revenue'; const isCost = page === 'cost';
    const completedOrders = orders.filter((order) => order.status === 'Hoàn thành');
    const revenue = completedOrders.reduce((sum, order) => sum + order.amount, 0);
    const cost = receipts.reduce((sum, receipt) => sum + receipt.items.reduce((lineSum, line) => lineSum + line.total, 0), 0);
    const amount = isRevenue ? revenue : isCost ? cost : revenue - cost;
    const series = isRevenue ? completedOrders.slice(0, 8).map((item) => ({ label: item.code, amount: item.amount })) : receipts.slice(0, 8).map((item) => ({ label: item.code, amount: item.items.reduce((sum, line) => sum + line.total, 0) }));
    const maxValue = Math.max(1, ...series.map((item) => item.amount));
    return <div className="finance-page"><Header title={pageTitle[page]} subtitle={pageSubtitle[page]} /><section className={`finance-hero ${isCost ? 'finance-cost' : page === 'difference' ? 'finance-difference' : ''}`}><div><span className="finance-kicker">BÁO CÁO · THÁNG 11/2026</span><h2>{isRevenue ? 'Doanh thu đã ghi nhận' : isCost ? 'Chi phí nhập hàng' : 'Đối chiếu thu và nhập'}</h2><p>{isRevenue ? 'Tổng tiền từ các đơn hàng đã hoàn thành.' : isCost ? 'Tổng giá trị các phiếu nhập hàng mẫu.' : 'So sánh tổng doanh thu đơn hoàn thành với chi phí nhập kho.'}</p></div><div className="finance-total">{money(amount)}</div><span className="finance-hero-icon">{isRevenue ? '↗' : isCost ? '↘' : '⇄'}</span></section><div className="finance-kpis"><article><span>{isRevenue ? 'Đơn hoàn thành' : isCost ? 'Phiếu nhập' : 'Giao dịch bán'}</span><b>{isRevenue ? completedOrders.length : isCost ? receipts.length : completedOrders.length}</b><small>Dữ liệu tháng 11/2026</small></article><article><span>{isRevenue ? 'Giá trị đơn trung bình' : isCost ? 'Sản phẩm đã nhập' : 'Tổng chi phí nhập'}</span><b>{isRevenue ? money(completedOrders.length ? Math.round(revenue / completedOrders.length) : 0) : isCost ? receipts.reduce((sum, item) => sum + item.items.reduce((lineSum, line) => lineSum + line.quantity, 0), 0).toLocaleString('vi-VN') + ' sản phẩm' : money(cost)}</b><small>{isRevenue ? 'Trên đơn hoàn thành' : isCost ? 'Cộng gộp các phiếu' : 'Để đối chiếu kỳ này'}</small></article><article><span>{page === 'difference' ? 'Chênh lệch' : 'Kỳ đang xem'}</span><b>{page === 'difference' ? money(amount) : '11/2026'}</b><small>{page === 'difference' ? 'Không đồng nghĩa với lợi nhuận' : 'Bản ghi dữ liệu mẫu'}</small></article></div><div className="finance-columns"><section className="panel finance-chart-panel"><div className="panelhead"><div><div className="paneltitle">{isRevenue ? 'Đơn hàng có doanh thu cao nhất' : 'Các phiếu nhập gần đây'}</div><div className="panelnote">Giá trị theo từng giao dịch</div></div><span className="pill">{series.length} giao dịch</span></div><div className="finance-bars">{series.map((item, index) => <div className="finance-bar-row" key={item.label}><span>{item.label}</span><div className="finance-track"><i className={index === 0 ? 'finance-bar-highlight' : ''} style={{ width: `${Math.max(5, item.amount / maxValue * 100)}%` }} /></div><b>{money(item.amount)}</b></div>)}</div></section><section className="panel finance-note-panel"><div className="finance-note-icon">{page === 'difference' ? '⇄' : isRevenue ? '✓' : '▣'}</div><div className="paneltitle">{page === 'difference' ? 'Cách đọc báo cáo' : 'Phạm vi số liệu'}</div><p>{page === 'difference' ? 'Chênh lệch thu–nhập = doanh thu đơn hoàn thành trừ chi phí nhập hàng. Chỉ số này chưa trừ các chi phí vận hành nên không phải lợi nhuận.' : isRevenue ? 'Chỉ tính những đơn đang ở trạng thái Hoàn thành. Đơn chờ duyệt, đang giao hoặc đã hủy chưa được cộng vào doanh thu.' : 'Tổng chi phí được tính bằng số lượng nhập nhân với giá nhập trên từng phiếu.'}</p><div className="finance-note-footer"><span>Kỳ báo cáo</span><b>Tháng 11/2026</b></div></section></div><section className="panel finance-transactions"><div className="panelhead"><div><div className="paneltitle">{isRevenue ? 'Chi tiết đơn hàng hoàn thành' : 'Chi tiết phiếu nhập hàng'}</div><div className="panelnote">Các giao dịch được dùng để tính tổng phía trên</div></div></div>{isRevenue ? <OrderTable list={completedOrders} /> : <div className="tablewrap"><table><thead><tr><th>MÃ PHIẾU</th><th>SẢN PHẨM</th><th>NHÀ CUNG CẤP</th><th>NGÀY NHẬP</th><th>SỐ LƯỢNG</th><th>THÀNH TIỀN</th></tr></thead><tbody>{receipts.slice(0, 12).flatMap((receipt) => receipt.items.map((line) => <tr key={`${receipt.code}-${line.productId}`}><td><b>{receipt.code}</b></td><td>{line.productName}</td><td>{receipt.supplier}</td><td>{receipt.date}</td><td>{line.quantity}</td><td><b>{money(line.total)}</b></td></tr>))}</tbody></table></div>}</section></div>;
  };

  const addReceiptDraftLine = () => {
    const product = products.find((item) => item.id === selectedId);
    const quantity = Number(form.qty); const unitCost = Number(form.cost);
    if (!product || !Number.isInteger(quantity) || quantity <= 0 || !Number.isFinite(unitCost) || unitCost < 0) { notify('Chọn sản phẩm, số lượng và giá nhập hợp lệ'); return; }
    if (receiptDraft.some((line) => line.productId === product.id)) { notify('Sản phẩm này đã có trong phiếu; mỗi sản phẩm chỉ thêm một dòng'); return; }
    setReceiptDraft((items) => [...items, { productId: product.id, productName: product.name, quantity, unitCost, total: quantity * unitCost }]);
    setSelectedId(''); setForm((current) => ({ ...current, qty: '', cost: '' }));
  };

  const renderContent = () => {
    if (page === 'login' || page === 'register' || page === 'forgot') return renderAccountPage();
    if (role === 'user') {
      if (page === 'home') return renderHome();
      if (page === 'products' || page === 'search') return renderProducts();
      if (page === 'cart') return renderCart();
      if (page === 'orders') return renderOrders();
      if (page === 'profile') return renderProfile();
      if (page === 'addresses') return renderAddresses();
      return renderHome();
    }
    if (page === 'dashboard') return renderAdminDashboard();
    if (page === 'products') return renderAdminProducts();
    if (page === 'customers') return renderCustomers();
    if (page === 'orders') return renderOrders();
    if (page === 'inventory') return renderInventory();
    if (page === 'receipts') return <><Header title={pageTitle.receipts} subtitle={pageSubtitle.receipts} action={<button className="btn violet" onClick={() => openModal('receipt')}>+ {'Phi\u1ebfu nh\u1eadp h\u00e0ng'}</button>} /><div className="receipt-summary"><div><span>{'T\u1ed5ng phi\u1ebfu nh\u1eadp'}</span><b>{receipts.length}</b></div><div><span>{'T\u1ed5ng s\u1ed1 l\u01b0\u1ee3ng nh\u1eadp'}</span><b>{receipts.reduce((sum, item) => sum + item.items.reduce((lineSum, line) => lineSum + line.quantity, 0), 0).toLocaleString('vi-VN')}</b></div><div><span>{'Gi\u00e1 tr\u1ecb nh\u1eadp kho'}</span><b>{money(receipts.reduce((sum, item) => sum + item.items.reduce((lineSum, line) => lineSum + line.total, 0), 0))}</b></div></div><section className="panel"><div className="panelhead"><div><div className="paneltitle">{'L\u1ecbch s\u1eed nh\u1eadp h\u00e0ng'}</div><div className="panelnote">{'M\u1ed7i phi\u1ebfu c\u00f3 th\u1ec3 g\u1ed3m nhi\u1ec1u s\u1ea3n ph\u1ea9m'}</div></div></div><div className="tablewrap"><table><thead><tr><th>{'M\u00c3 PHI\u1ebeU'}</th><th>{'S\u1ea2N PH\u1ea8M'}</th><th>{'NH\u00c0 CUNG C\u1ea4P'}</th><th>{'NG\u00c0Y NH\u1eacP'}</th><th>{'S\u1ed0 L\u01af\u1ee2NG'}</th><th>{'GI\u00c1 NH\u1eacP'}</th><th>{'TH\u00c0NH TI\u1ec0N'}</th></tr></thead><tbody>{receipts.flatMap((receipt) => receipt.items.map((line) => <tr key={`${receipt.code}-${line.productId}`}><td><b>{receipt.code}</b></td><td>{line.productName}<div className="panelnote">{line.productId}</div></td><td>{receipt.supplier}</td><td>{receipt.date}</td><td>{line.quantity}</td><td>{money(line.unitCost)}</td><td><b>{money(line.total)}</b></td></tr>))}</tbody></table></div></section></>;
    if (page === 'adjust') { const product = products.find((item) => item.id === selectedId); return <><Header title={pageTitle.adjust} subtitle={<span>Ch&#7889;t s&#7889; ki&#7875;m k&#234; th&#7921;c t&#7871;; n&#7871;u t&#7891;n kho &#273;&#227; thay &#273;&#7893;i trong l&#250;c &#273;&#7871;m, h&#227;y ki&#7875;m k&#234; l&#7841;i.</span>} /><section className="panel form-panel"><label className="field"><span>S&#7843;n ph&#7849;m c&#7847;n ki&#7875;m k&#234;</span><select value={selectedId} onChange={(event) => { const id = event.target.value; const item = products.find((product) => product.id === id); setSelectedId(id); setForm({ expectedStock: item ? String(item.stock) : '', countedStock: '', reason: '' }); }}><option value="">Ch&#7885;n s&#7843;n ph&#7849;m</option>{products.map((item) => <option value={item.id} key={item.id}>{item.name} - t&#7891;n {item.stock}</option>)}</select></label>{product && <div className="receipt-select-hint">T&#7891;n kho khi b&#7855;t &#273;&#7847;u ki&#7875;m k&#234;: <b>{form.expectedStock ?? product.stock}</b>. N&#7871;u t&#7891;n &#273;&#227; thay &#273;&#7893;i trong l&#250;c &#273;&#7871;m, h&#7879; th&#7889;ng y&#234;u c&#7847;u ki&#7875;m k&#234; l&#7841;i.</div>}<label className="field"><span>S&#7889; l&#432;&#7907;ng th&#7921;c t&#7871; &#273;&#227; ki&#7875;m k&#234;</span><input type="number" min="0" step="1" disabled={!product} value={form.countedStock ?? ''} onChange={(event) => setForm({ ...form, countedStock: event.target.value })} placeholder="Nhập số đếm thực tế, có thể là 0" /></label><label className="field"><span>L&#253; do ki&#7875;m k&#234; / &#273;i&#7873;u ch&#7881;nh</span><textarea disabled={!product} value={form.reason ?? ''} onChange={(event) => setForm({ ...form, reason: event.target.value })} placeholder="Ví dụ: Kiểm kê định kỳ cuối tháng" /></label><button className="btn violet" disabled={!product} onClick={submitStockAdjustment}>X&#225;c nh&#7853;n k&#7871;t qu&#7843; ki&#7875;m k&#234;</button></section></>; }
    return renderFinance();
  };

  const renderModal = () => {
    if (!modal) return null;
    const product = products.find((item) => item.id === selectedId);
    const receiptProduct = modal === 'receipt' ? products.find((item) => item.id === selectedId) : undefined;
    const receiptTotal = receiptDraft.reduce((sum, line) => sum + line.total, 0);
    const order = orders.find((item) => item.code === selectedId);
    const orderLines: OrderLine[] = order?.items ?? [];
    const orderSubtotal = orderLines.reduce((sum, line) => sum + line.unitPrice * line.quantity, 0);
    const orderDiscount = order?.discount ?? 0;
    const orderShipping = order?.shippingFee ?? 0;
    const orderStatusKey = order?.status.normalize('NFD').replace(/\p{Diacritic}/gu, '').replace(/đ/g, 'd').toLowerCase() ?? '';
    const paymentStatusKey = order?.paymentStatus?.normalize('NFD').replace(/\p{Diacritic}/gu, '').replace(/đ/g, 'd').toLowerCase() ?? '';
    const orderActions: string[] = !order ? [] : orderStatusKey === 'cho duyet' ? ['approve', 'reject'] : orderStatusKey === 'da duyet' ? ['dispatch', 'cancel'] : orderStatusKey === 'dang giao' ? ['delivered', 'failed'] : orderStatusKey === 'giao that bai' && order.inventoryDeducted ? ['return'] : [];
    if (order?.cancellationRequested) { orderActions.length = 0; orderActions.push('cancel', 'reject_cancel'); }
    const actionLabel = (action: string) => action === 'approve' ? (order?.pay === 'COD' ? <>Duy&#7879;t &#273;&#417;n COD</> : <>&#272;&#7889;i chi&#7871;u chuy&#7875;n kho&#7843;n v&#224; duy&#7879;t</>) : action === 'reject' ? <>T&#7915; ch&#7889;i &#273;&#417;n</> : action === 'dispatch' ? <>Xu&#7845;t giao v&#224; tr&#7915; t&#7891;n</> : action === 'delivered' ? <>X&#225;c nh&#7853;n giao th&#224;nh c&#244;ng</> : action === 'failed' ? <>Ghi nh&#7853;n giao th&#7845;t b&#7841;i</> : action === 'return' ? <>Nh&#7853;n l&#7841;i h&#224;ng c&#242;n b&#225;n &#273;&#432;&#7907;c</> : action === 'cancel' ? <>Ch&#7889;t h&#7911;y &#273;&#417;n</> : <>T&#7915; ch&#7889;i y&#234;u c&#7847;u h&#7911;y</>;

    return <div className="modalback" onMouseDown={(event) => { if (event.target === event.currentTarget) closeModal(); }}><section className={`modal ${modal === 'address' ? 'modal-address' : ''} ${modal === 'product' && (!product || productEditMode) ? 'modal-product-form' : ''} ${modal === 'product' && product && !productEditMode ? 'modal-product-view' : ''} ${modal === 'receipt' ? 'modal-receipt' : ''} ${modal === 'order' ? 'modal-order' : ''}`}><div className="modalhead"><h3>{modal === 'checkout' ? 'Đặt hàng' : modal === 'product' ? product ? (productEditMode ? 'Sửa sản phẩm' : product.name) : 'Thêm sản phẩm' : modal === 'order' ? `Đơn hàng ${order?.code ?? ''}` : modal === 'receipt' ? 'Phiếu nhập hàng' : 'Địa chỉ nhận hàng'}</h3><button className="close" onClick={closeModal} aria-label="Đóng">×</button></div>
      {modal === 'product' && (product && !productEditMode ? <div className="product-showcase"><div className="product-showcase-image">{product.image ? <img className="modal-product-image" src={product.image} alt={product.name} /> : <div className="product-image-empty">Ch&#432;a c&#243; &#7843;nh trong database</div>}<span>{product.cat}</span></div><div className="product-brandline">{product.cat} <i /> &#272;&#7885;c t&#7915; database</div>{product.desc ? <ProductDescription description={product.desc} /> : <p className="product-description muted">Database ch&#432;a c&#243; m&#244; t&#7843; cho s&#7843;n ph&#7849;m n&#224;y.</p>}<section className="product-detail-grid"><div><span>M&#227; s&#7843;n ph&#7849;m</span><b>{product.id}</b></div><div><span>T&#236;nh tr&#7841;ng</span><b className={product.stock > 0 ? 'stock-available' : 'stock-unavailable'}>{product.stock > 0 ? `Còn ${product.stock} sản phẩm` : "Tạm hết hàng"}</b></div></section><div className="product-purchase"><div><span>Gi&#225; b&#225;n</span><b className="price">{money(product.price)}</b></div>{role === 'user' && <button className="btn violet" disabled={product.stock <= 0} onClick={() => { addToCart(product); closeModal(); }}>{product.stock > 0 ? "Thêm vào giỏ hàng" : "Tạm hết hàng"}</button>}{role === 'admin' && <button className="btn secondary" onClick={() => { setProductEditMode(true); setForm({ id: product.id, name: product.name, cat: product.cat, cost: String(product.cost), markupPercent: product.cost > 0 ? String(Math.max(0, ((product.price / product.cost) - 1) * 100).toFixed(2)) : '30', image: product.image, desc: product.desc }); }}>S&#7917;a th&#244;ng tin</button>}</div></div> : <form className="product-form" onSubmit={submitModal}><div className="form-section-title">{productEditMode ? "Sửa sản phẩm" : "Thông tin cơ bản"}</div>{productEditMode && product && <div className="form-hint">M&#227; s&#7843;n ph&#7849;m: <b>{product.id}</b></div>}{!productEditMode && <div className="form-hint">S&#7843;n ph&#7849;m m&#7899;i c&#243; t&#7891;n kho b&#7857;ng 0; nh&#7853;p h&#224;ng sau b&#7857;ng phi&#7871;u nh&#7853;p.</div>}<label className="field"><span>T&#234;n s&#7843;n ph&#7849;m *</span><input required maxLength={160} value={form.name ?? ''} onChange={(event) => setForm({ ...form, name: event.target.value })} /></label><label className="field"><span>Danh m&#7909;c *</span><input required list="product-categories" value={form.cat ?? ''} onChange={(event) => setForm({ ...form, cat: event.target.value })} /><datalist id="product-categories">{Array.from(new Set(products.map((item) => item.cat))).map((cat) => <option key={cat} value={cat} />)}</datalist></label><div className="product-form-grid"><label className="field"><span>Gi&#225; v&#7889;n (&#8363;) *</span><input required type="number" min="1" step="1000" value={form.cost ?? ''} onChange={(event) => setForm({ ...form, cost: event.target.value })} /></label><label className="field"><span>T&#7927; l&#7879; l&#227;i tr&#234;n gi&#225; v&#7889;n (%) *</span><input required type="number" min="0" max="1000" step="0.1" value={form.markupPercent ?? '30'} onChange={(event) => setForm({ ...form, markupPercent: event.target.value })} /></label></div><label className="field"><span>Gi&#225; b&#225;n t&#7921; t&#237;nh (&#8363;)</span><input type="number" value={calculateSalePrice(Number(form.cost || 0), Number(form.markupPercent ?? 30))} readOnly /></label><div className="form-hint">Gi&#225; b&#225;n = gi&#225; v&#7889;n &#215; (1 + t&#7927; l&#7879; l&#227;i / 100). V&#237; d&#7909;: gi&#225; v&#7889;n 100.000 &#273; v&#224; l&#227;i 30% th&#236; gi&#225; b&#225;n l&#224; 130.000 &#273;.</div><label className="field"><span>Link &#7843;nh s&#7843;n ph&#7849;m</span><input type="url" value={form.image ?? ''} onChange={(event) => setForm({ ...form, image: event.target.value })} /></label><label className="field"><span>M&#244; t&#7843;</span><textarea rows={4} maxLength={1000} value={form.desc ?? ''} onChange={(event) => setForm({ ...form, desc: event.target.value })} /></label><button className="btn violet" type="submit">{productEditMode ? "Lưu thay đổi" : "Tạo sản phẩm"}</button></form>)}
      {modal === 'checkout' && account && <form className="product-form" onSubmit={submitModal}><div className="form-section-title">Th&#244;ng tin &#273;&#7863;t h&#224;ng</div><div className="checkout-account"><b>{account.name}</b><span>{account.email}</span><span>{account.phone}</span><small>M&#227; kh&#225;ch h&#224;ng {account.code}</small></div><label className="field"><span>Ph&#432;&#417;ng th&#7913;c thanh to&#225;n</span><select value={form.payment ?? 'COD'} onChange={(event) => setForm({ ...form, payment: event.target.value })}><option value="COD">Thanh to&#225;n COD</option><option value="TRANSFER">Chuy&#7875;n kho&#7843;n</option></select></label><div className="form-hint">&#272;&#417;n h&#224;ng s&#7869; g&#7855;n v&#7899;i t&#224;i kho&#7843;n &#273;ang &#273;&#259;ng nh&#7853;p v&#224; l&#432;u v&#224;o database.</div><button className="btn violet" type="submit">X&#225;c nh&#7853;n &#273;&#7863;t h&#224;ng</button></form>}
       {modal === 'order' && order && <div className="order-details">
        <div className="order-detail-hero"><div><span className="order-kicker">CHI TI&#7870;T GIAO D&#7882;CH</span><h4>{order.code}</h4><p>Ng&#224;y &#273;&#7863;t {order.date} <i /> {orderLines.length} s&#7843;n ph&#7849;m</p></div><Status value={order.status} /></div>
        <div className="order-progress">{['Chờ duyệt', 'Đã duyệt', 'Đang giao', 'Hoàn thành'].map((step, index) => { const steps = ['cho duyet', 'da duyet', 'dang giao', 'hoan thanh']; const rank = steps.indexOf(orderStatusKey); const activeRank = orderStatusKey === 'giao that bai' ? 2 : orderStatusKey === 'da huy' ? 0 : rank; const state = index < activeRank ? 'done' : index === activeRank ? 'current' : ''; return <div className={state} key={step}><b>{index < activeRank ? '✓' : String(index + 1)}</b><small>{step}</small></div>; })}</div>
        {order.cancellationRequested && <div className="order-alert"><b>Kh&#225;ch &#273;&#227; g&#7917;i y&#234;u c&#7847;u h&#7911;y</b><span>Vui l&#242;ng ki&#7875;m tra tr&#7841;ng th&#225;i giao h&#224;ng v&#224; thanh to&#225;n tr&#432;&#7899;c khi ch&#7889;t.</span></div>}
        <div className="order-info-grid"><section className="order-info-card"><div className="order-card-heading"><span className="order-card-icon">&#9786;</span><div><b>Kh&#225;ch h&#224;ng</b><small>Th&#244;ng tin ng&#432;&#7901;i nh&#7853;n</small></div></div><strong>{order.customer}</strong><a href={`mailto:${order.email ?? ''}`}>{order.email ?? "Chưa có email"}</a><a href={`tel:${order.phone ?? ''}`}>{order.phone ?? "Chưa có số điện thoại"}</a></section>
           <section className="order-info-card"><div className="order-card-heading"><span className="order-card-icon">&#10148;</span><div><b>Giao h&#224;ng</b><small>&#272;&#7883;a ch&#7881; &#273;&#227; ch&#7885;n khi &#273;&#7863;t</small></div></div><strong>{order.address ?? 'Chưa có địa chỉ'}</strong><span>Ghi ch&#250;: Giao trong gi&#7901; h&#224;nh ch&#237;nh</span></section>
           <section className="order-info-card"><div className="order-card-heading"><span className="order-card-icon">&#8377;</span><div><b>Thanh to&#225;n</b><small>Ph&#432;&#417;ng th&#7913;c v&#224; t&#236;nh tr&#7841;ng thu</small></div></div><strong>{order.pay}</strong><span className={paymentStatusKey === 'da thu' ? 'payment-paid' : 'payment-unpaid'}>{order.paymentStatus ?? 'Chưa thu'}</span>{order.paymentReference && <small>M&#227; giao d&#7883;ch: {order.paymentReference}</small>}{order.refundReference && <small>M&#227; ho&#224;n ti&#7873;n: {order.refundReference}</small>}</section></div>
         <section className="order-items-panel"><div className="order-section-heading"><div><span>N&#7896;I DUNG &#272;&#416;N H&#192;NG</span><h5>S&#7843;n ph&#7849;m &#273;&#227; &#273;&#7863;t</h5></div><span className="order-item-count">{orderLines.length} m&#7909;c</span></div><div className="order-lines">{orderLines.map((line) => { const item = products.find((product) => product.id === line.productId); return <div className="order-line" key={line.productId}><img src={item?.image ?? ''} alt=""/><div className="order-line-main"><b>{line.name}</b><small>M&#227; {line.productId} <i /> {item?.cat ?? 'Thiết bị điện tử'}</small></div><div className="order-line-qty">x {line.quantity}</div><div className="order-line-price"><b>{money(line.unitPrice * line.quantity)}</b><small>{money(line.unitPrice)} / s&#7843;n ph&#7849;m</small></div></div>; })}</div></section>
        <div className="order-detail-bottom"><section className="order-history"><h5>Ti&#7871;n tr&#236;nh x&#7917; l&#253;</h5><div className="history-row"><span className="history-dot done"/><div><b>&#272;&#417;n h&#224;ng &#273;&#227; t&#7841;o</b><small>{order.date} <i /> Kh&#225;ch h&#224;ng g&#7917;i y&#234;u c&#7847;u &#273;&#7863;t h&#224;ng</small></div></div><div className="history-row"><span className={`history-dot ${orderStatusKey !== 'cho duyet' ? 'done' : ''}`}/><div><b>{orderStatusKey === 'cho duyet' ? 'Đang chờ Admin duyệt' : orderStatusKey === 'da huy' ? 'Đơn hàng đã hủy' : order.status}</b><small>{orderStatusKey === 'cho duyet' ? 'Chưa có thao tác xử lý' : 'Trạng thái hiện tại của đơn hàng'}</small></div></div>{order.inventoryDeducted && <div className="history-row"><span className="history-dot done"/><div><b>&#272;&#227; ghi nh&#7853;n xu&#7845;t kho</b><small>S&#7889; l&#432;&#7907;ng &#273;&#227; tr&#7915; theo chi ti&#7871;t &#273;&#417;n</small></div></div>}</section>
          <aside className="order-total-card"><h5>T&#7893;ng thanh to&#225;n</h5><div><span>T&#7841;m t&#237;nh</span><b>{money(orderSubtotal)}</b></div>{orderDiscount > 0 && <div className="discount-row"><span>&#431;u &#273;&#227;i</span><b>- {money(orderDiscount)}</b></div>}<div><span>Ph&#237; giao h&#224;ng</span><b>{orderShipping ? money(orderShipping) : 'Miễn phí'}</b></div><div className="order-grand-total"><span>Kh&#225;ch c&#7847;n thanh to&#225;n</span><b>{money(order.amount)}</b></div><small>Gi&#225; &#273;&#227; bao g&#7891;m c&#225;c &#432;u &#273;&#227;i &#273;&#432;&#7907;c &#225;p d&#7909;ng.</small></aside></div>
         {role === 'admin' ? <section className="order-actions-panel"><div className="order-section-heading"><div><span>THAO T&#193;C QU&#7842;N TR&#7882;</span><h5>X&#7917; l&#253; &#273;&#417;n h&#224;ng</h5></div></div>{orderActions.length ? <form onSubmit={submitModal}><label className="field"><span>Thao t&#225;c</span><select required value={form.orderAction ?? ''} onChange={(event) => setForm({ ...form, orderAction: event.target.value, paymentConfirmed: '', statementChecked: '', paymentFound: order.paymentStatus === 'Đã thu' ? 'yes' : 'no', confirmedAmount: order.paymentStatus === 'Đã thu' ? String(order.amount) : '', paymentReference: order.paymentReference ?? '', cashReceived: '', refundConfirmed: '', refundReference: '', returnSaleable: '' })}><option value="">Ch&#7885;n thao t&#225;c</option>{orderActions.map((action) => <option key={action} value={action}>{actionLabel(action)}</option>)}</select></label>{form.orderAction === 'approve' && order.pay !== 'COD' && <><label className="field"><span>S&#7889; ti&#7873;n &#273;&#7889;i chi&#7871;u (&#273;)</span><input required type="number" min="0" value={form.confirmedAmount ?? ''} onChange={(event) => setForm({ ...form, confirmedAmount: event.target.value })}/></label><label className="field"><span>M&#227; giao d&#7883;ch tr&#234;n sao k&#234;</span><input required value={form.paymentReference ?? ''} onChange={(event) => setForm({ ...form, paymentReference: event.target.value })} placeholder="Ví dụ: VCB-291126-10241" /></label><label className="order-confirm"><input type="checkbox" checked={form.paymentConfirmed === 'yes'} onChange={(event) => setForm({ ...form, paymentConfirmed: event.target.checked ? 'yes' : '' })}/><span>&#272;&#227; &#273;&#7889;i chi&#7871;u &#273;&#250;ng t&#224;i kho&#7843;n nh&#7853;n, n&#7897;i dung v&#224; s&#7889; ti&#7873;n {money(order.amount)}</span></label></>}
{(form.orderAction === 'reject' || form.orderAction === 'cancel') && order.pay !== 'COD' && <><label className="order-confirm"><input type="checkbox" checked={form.statementChecked === 'yes'} onChange={(event) => setForm({ ...form, statementChecked: event.target.checked ? 'yes' : '' })}/><span>&#272;&#227; ki&#7875;m tra sao k&#234; ng&#226;n h&#224;ng theo &#273;&#250;ng t&#224;i kho&#7843;n v&#224; n&#7897;i dung &#273;&#417;n</span></label><label className="field"><span>K&#7871;t qu&#7843; tra so&#225;t</span><select value={form.paymentFound ?? (paymentStatusKey === 'da thu' ? 'yes' : 'no')} onChange={(event) => setForm({ ...form, paymentFound: event.target.value })}><option value="no">Ch&#432;a t&#236;m th&#7845;y ti&#7873;n v&#224;o</option><option value="yes">&#272;&#227; nh&#7853;n chuy&#7875;n kho&#7843;n</option></select></label>{(form.paymentFound === 'yes' || (!form.paymentFound && paymentStatusKey === 'da thu')) && <><label className="field"><span>S&#7889; ti&#7873;n tr&#234;n sao k&#234; (&#273;)</span><input required type="number" min="0" value={form.confirmedAmount ?? (order.paymentStatus === 'Đã thu' ? String(order.amount) : '')} onChange={(event) => setForm({ ...form, confirmedAmount: event.target.value })}/></label><label className="field"><span>M&#227; giao d&#7883;ch tr&#234;n sao k&#234;</span><input required value={form.paymentReference ?? order.paymentReference ?? ''} onChange={(event) => setForm({ ...form, paymentReference: event.target.value })} placeholder="Mã giao dịch ngân hàng"/></label></>}</>}{form.orderAction === 'delivered' && order.pay === 'COD' && <label className="order-confirm"><input type="checkbox" checked={form.cashReceived === 'yes'} onChange={(event) => setForm({ ...form, cashReceived: event.target.checked ? 'yes' : '' })}/><span>Admin x&#225;c nh&#7853;n &#273;&#227; thu &#273;&#7911; ti&#7873;n COD</span></label>}{form.orderAction === 'return' && <label className="order-confirm"><input type="checkbox" checked={form.returnSaleable === 'yes'} onChange={(event) => setForm({ ...form, returnSaleable: event.target.checked ? 'yes' : '' })}/><span>&#272;&#227; nh&#7853;n &#273;&#7911; h&#224;ng v&#224; ki&#7875;m tra c&#242;n b&#225;n &#273;&#432;&#7907;c</span></label>}{(form.orderAction === 'cancel' || form.orderAction === 'reject') && (paymentStatusKey === 'da thu' || form.paymentFound === 'yes') && <><label className="field"><span>M&#227; tham chi&#7871;u ho&#224;n ti&#7873;n</span><input required value={form.refundReference ?? ''} onChange={(event) => setForm({ ...form, refundReference: event.target.value })} placeholder="Nhập mã giao dịch hoàn tiền" /></label><label className="order-confirm"><input type="checkbox" checked={form.refundConfirmed === 'yes'} onChange={(event) => setForm({ ...form, refundConfirmed: event.target.checked ? 'yes' : '' })}/><span>&#272;&#227; ho&#224;n ti&#7873;n ngo&#224;i h&#7879; th&#7889;ng</span></label></>}<button className="btn violet" type="submit">X&#225;c nh&#7853;n thao t&#225;c</button></form> : <div className="order-empty-actions">Kh&#244;ng c&#242;n thao t&#225;c c&#243; th&#7875; th&#7921;c hi&#7879;n cho tr&#7841;ng th&#225;i n&#224;y.</div>}</section> : orderStatusKey === 'cho duyet' && paymentStatusKey === 'chua thu' && !order.cancellationRequested ? <div className="order-customer-action"><div><b>C&#7847;n h&#7911;y &#273;&#417;n h&#224;ng n&#224;y?</b><span>G&#7917;i y&#234;u c&#7847;u &#273;&#7875; Admin ki&#7875;m tra. &#272;&#417;n ch&#432;a t&#7921; &#273;&#7897;ng h&#7911;y.</span></div><button className="btn secondary" onClick={() => { setOrders((items) => items.map((item) => item.code === order.code ? (item.pay === 'COD' ? { ...item, status: 'Đã hủy', cancellationRequested: false } : { ...item, cancellationRequested: true }) : item)); closeModal(); notify(order.pay === 'COD' ? 'Đơn COD đã được hủy.' : 'Đã gửi yêu cầu hủy cho Admin xem xét.'); }}>G&#7917;i y&#234;u c&#7847;u h&#7911;y</button></div> : order.cancellationRequested ? <div className="order-alert">Y&#234;u c&#7847;u h&#7911;y &#273;ang ch&#7901; Admin x&#7917; l&#253;.</div> : null}
      </div>}
      {modal === 'receipt' && <form className="product-form" onSubmit={submitModal}><div className="form-section-title">{'Th\u00f4ng tin phi\u1ebfu nh\u1eadp'}</div><label className="field"><span>{'Ch\u1ecdn s\u1ea3n ph\u1ea9m'}</span><select value={selectedId} onChange={(event) => { const id = event.target.value; const item = products.find((product) => product.id === id); setSelectedId(id); setForm((current) => ({ ...current, qty: '', cost: item ? String(item.cost) : '' })); }}><option value="">{'Ch\u1ecdn s\u1ea3n ph\u1ea9m \u0111\u1ec3 th\u00eam v\u00e0o phi\u1ebfu'}</option>{products.filter((item) => !receiptDraft.some((line) => line.productId === item.id)).map((item) => <option key={item.id} value={item.id}>{item.id} - {item.name} - {'t\u1ed3n'} {item.stock}</option>)}</select></label>{receiptProduct ? <div className="receipt-product-preview"><img src={receiptProduct.image} alt="" /><div><b>{receiptProduct.name}</b><span>{'M\u00e3'} {receiptProduct.id} - {receiptProduct.cat}</span><span>{'T\u1ed3n hi\u1ec7n t\u1ea1i:'} <strong>{receiptProduct.stock}</strong> {'s\u1ea3n ph\u1ea9m'}</span></div></div> : <div className="receipt-select-hint">{'Ch\u1ecdn t\u1eebng s\u1ea3n ph\u1ea9m, nh\u1eadp s\u1ed1 l\u01b0\u1ee3ng v\u00e0 \u0111\u01a1n gi\u00e1 r\u1ed3i th\u00eam th\u00e0nh m\u1ed9t d\u00f2ng. C\u00f3 th\u1ec3 th\u00eam nhi\u1ec1u s\u1ea3n ph\u1ea9m v\u00e0o c\u00f9ng phi\u1ebfu.'}</div>}<div className="product-form-grid"><label className="field"><span>{'S\u1ed1 l\u01b0\u1ee3ng nh\u1eadp'}</span><input disabled={!receiptProduct} type="number" min="1" step="1" placeholder={receiptProduct ? '1' : 'Ch\u1ecdn s\u1ea3n ph\u1ea9m tr\u01b0\u1edbc'} value={form.qty ?? ''} onChange={(event) => setForm({ ...form, qty: event.target.value })} /></label><label className="field"><span>{'\u0110\u01a1n gi\u00e1 nh\u1eadp (\u0111)'}</span><input disabled={!receiptProduct} type="number" min="0" step="1000" placeholder={receiptProduct ? 'Gi\u00e1 nh\u1eadp' : 'T\u1ef1 \u0111\u1ed9ng theo s\u1ea3n ph\u1ea9m'} value={form.cost ?? ''} onChange={(event) => setForm({ ...form, cost: event.target.value })} /></label></div>{receiptProduct && <button className="btn secondary add-receipt-line" type="button" onClick={addReceiptDraftLine}>+ {'Th\u00eam d\u00f2ng s\u1ea3n ph\u1ea9m v\u00e0o phi\u1ebfu'}</button>}{receiptDraft.length > 0 && <section className="receipt-draft"><div className="receipt-draft-title">{'C\u00e1c d\u00f2ng trong phi\u1ebfu'} <span>{receiptDraft.length}</span></div><div className="tablewrap"><table><thead><tr><th>{'S\u1ea2N PH\u1ea8M'}</th><th>{'SL'}</th><th>{'\u0110\u01a0N GI\u00c1'}</th><th>{'TH\u00c0NH TI\u1ec0N'}</th><th /></tr></thead><tbody>{receiptDraft.map((line) => <tr key={line.productId}><td><b>{line.productName}</b><div className="panelnote">{line.productId}</div></td><td>{line.quantity}</td><td>{money(line.unitCost)}</td><td><b>{money(line.total)}</b></td><td><button className="text-button" type="button" onClick={() => setReceiptDraft((items) => items.filter((item) => item.productId !== line.productId))}>{'X\u00f3a'}</button></td></tr>)}</tbody></table></div></section>}<label className="field"><span>{'Nh\u00e0 cung c\u1ea5p'}</span><input required value={form.supplier ?? ''} onChange={(event) => setForm({ ...form, supplier: event.target.value })} placeholder="Nh\u1eadp nh\u00e0 cung c\u1ea5p" /></label><div className="receipt-total"><span>{'T\u1ed5ng gi\u00e1 tr\u1ecb phi\u1ebfu'}</span><b>{money(receiptTotal)}</b></div><div className="form-hint">{'Khi ghi nh\u1eadn, phi\u1ebfu, c\u00e1c d\u00f2ng chi ti\u1ebft v\u00e0 t\u0103ng t\u1ed3n kho s\u1ebd \u0111\u01b0\u1ee3c x\u1eed l\u00fd c\u00f9ng m\u1ed9t l\u01b0\u1ee3t.'}</div><button className="btn violet" type="submit" disabled={!receiptDraft.length}>{'Ghi nh\u1eadn phi\u1ebfu nh\u1eadp'}</button></form>}
      {modal === 'address' && <form className="product-form" onSubmit={submitModal}><label className="field"><span>Ng&#432;&#7901;i nh&#7853;n</span><input required value={form.recipient ?? account?.name ?? ''} onChange={(event) => setForm({ ...form, recipient: event.target.value })} /></label><label className="field"><span>S&#7889; &#273;i&#7879;n tho&#7841;i</span><input required value={form.phone ?? account?.phone ?? ''} onChange={(event) => setForm({ ...form, phone: event.target.value })} /></label><label className="field"><span>S&#7889; nh&#224;, &#273;&#432;&#7901;ng</span><input required value={form.line ?? ''} onChange={(event) => setForm({ ...form, line: event.target.value })} /></label><div className="product-form-grid"><label className="field"><span>Ph&#432;&#7901;ng / x&#227;</span><input value={form.ward ?? ''} onChange={(event) => setForm({ ...form, ward: event.target.value })} /></label><label className="field"><span>Qu&#7853;n / huy&#7879;n</span><input required value={form.district ?? ''} onChange={(event) => setForm({ ...form, district: event.target.value })} /></label></div><label className="field"><span>T&#7881;nh / th&#224;nh ph&#7889;</span><input required value={form.city ?? ''} onChange={(event) => setForm({ ...form, city: event.target.value })} /></label><label className="order-confirm"><input type="checkbox" checked={form.isDefault === 'yes' || addresses.length === 0} onChange={(event) => setForm({ ...form, isDefault: event.target.checked ? 'yes' : '' })} /><span>&#272;&#7863;t l&#224;m &#273;&#7883;a ch&#7881; m&#7863;c &#273;&#7883;nh</span></label><button className="btn violet" type="submit">L&#432;u &#273;&#7883;a ch&#7881; v&#224;o database</button></form>}
    </section></div>;
  };

  const nav = role === 'admin' ? adminNav : userNav;
  if (page === 'login' || page === 'register' || page === 'forgot') return <>{renderAccountPage()}{toast && <div className="toast" role="status">{toast}</div>}</>;
  return <div className={`shell shell-${role}`}><aside className="sidebar"><button className="brand brand-button" onClick={() => navigate(role === 'admin' ? 'dashboard' : 'home')}><span className="brandmark">S</span>SmartShop<span className="brand-context">{role === 'admin' ? 'ADMIN' : 'STORE'}</span></button><div className="navlabel">{role === 'admin' ? 'Khu vực quản trị' : 'Mua sắm'}</div>{nav.map(([key, label, icon]) => <button key={key} className={`navitem ${page === key ? 'active' : ''}`} onClick={() => navigate(key)}><span className="ico">{icon}</span><span className="label">{label}</span></button>)}<div className="sidebottom">{role === 'admin' ? 'Khu vực quản trị SmartShop' : 'Cửa hàng SmartShop'}<br />{databaseConnected ? 'Đang dùng dữ liệu SQL Server' : 'Chưa kết nối database'}</div></aside><main className="workspace"><header className="topbar"><div className="crumb">SmartShop / <strong>{role === 'admin' ? 'Quản trị' : 'Cửa hàng'}</strong></div><div className="topright">{role === 'user' && <input className="searchtop" value={query} onChange={(event) => setQuery(event.target.value)} onKeyDown={(event) => { if (event.key === 'Enter') navigate('search'); }} placeholder="Tìm nhanh..." aria-label="Tìm nhanh" />}<button className="icon-button" onClick={() => notify('Không có thông báo mới')}>♧</button><button className="avatar avatar-button" aria-label={role === 'admin' ? 'Đăng nhập quản trị' : 'Tài khoản khách hàng'} title={role === 'admin' ? 'Đăng nhập quản trị' : 'Tài khoản'} onClick={() => { if (role === 'user' && account) navigate('profile'); else { setForm({}); navigate('login'); } }}>{role === 'admin' ? 'AD' : account?.name.split(/\s+/).slice(-1)[0]?.slice(0, 2).toUpperCase() ?? 'U'}</button></div></header><div className="content">{page === 'home' && role === 'user' ? renderHome() : renderContent()}</div><div className="footer">{role === 'admin' ? 'SmartShop Admin · Khu vực quản trị' : 'SmartShop Store · Mua sắm trực tuyến'} · {databaseConnected ? 'đồng bộ database' : 'Chưa kết nối database'}</div></main>{toast && <div className="toast" role="status">{toast}</div>}{renderModal()}</div>;
}
