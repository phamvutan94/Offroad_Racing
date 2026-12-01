# OFFROAD RUSH – Sản phẩm IAP cho Google Play

Package: `com.c2t.offroadrush`. Mã ngắn và giá trong game nằm ở `Assets/RaceUI/Data/ShopConfig.asset`; product ID trên store = `com.c2t.offroadrush.` + mã ngắn (đặt trong `IAPManager` ở scene Boot, ô *Id Prefix*).

Trên Google Play Console: *Monetize → Products → In-app products → Create product*. Gói Gem là **consumable** (mua nhiều lần), Starter Pack là **non-consumable** (mua một lần) — Google Play không hỏi loại; loại do game khai báo, nhưng không được bật "multi-quantity" cho Starter Pack.

| Product ID | Name (≤ 55 ký tự) | Description (≤ 200 ký tự) | Giá gốc (USD) | Loại |
|---|---|---|---|---|
| `com.c2t.offroadrush.gems_80` | Handful of Gems | 80 gems to spend in the shop on coins, rare cars and the premium pass. | 0.99 | Consumable |
| `com.c2t.offroadrush.gems_500` | Pile of Gems | 500 gems (+10% bonus) to spend on coins, rare cars and the premium pass. | 4.99 | Consumable |
| `com.c2t.offroadrush.gems_1200` | Bag of Gems | 1,200 gems (+20% bonus). Our most popular pack. | 9.99 | Consumable |
| `com.c2t.offroadrush.gems_2600` | Chest of Gems | 2,600 gems (+30% bonus) for serious racers. | 19.99 | Consumable |
| `com.c2t.offroadrush.gems_7000` | Vault of Gems | 7,000 gems (+40% bonus). Best value. | 49.99 | Consumable |
| `com.c2t.offroadrush.starter_pack` | Starter Pack | One-time offer: 500 gems, 50,000 coins and 5 rare car shards to kick-start your garage. | 1.99 | Non-consumable |

Sau khi tạo: bật *Active* cho từng sản phẩm, thêm tài khoản tester trong *License testing*, rồi cài bản build từ track Internal testing để thử mua thật (tester không bị trừ tiền).
