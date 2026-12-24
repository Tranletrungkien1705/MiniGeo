using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MiniGeo.Models;

namespace MiniGeo.Data;

public static class Seeder
{
    // 34 đơn vị hành chính cấp tỉnh sau sáp nhập 2025 (6 TP TW + 28 tỉnh) kèm tọa độ trung tâm, diện tích, dân số.
    private static readonly (string code, string name, string kind, string region, string? merged, double lat, double lng, double areaKm2, long pop, string center, string taxCode, string zoneCode)[] P =
    {
        ("01","Hà Nội","Thành phố Trung ương","Bắc",null,21.0285,105.8542,3359.8,8500000,"Hoàn Kiếm","CQT-HN-01","Z1"),
        ("31","Hải Phòng","Thành phố Trung ương","Bắc","Hải Phòng, Hải Dương",20.8449,106.6881,3194.7,4100000,"Hồng Bàng","CQT-HP-31","Z2"),
        ("46","Huế","Thành phố Trung ương","Trung",null,16.4637,107.5909,4947.1,1230000,"Thuận Hóa","CQT-HUE-46","Z3"),
        ("48","Đà Nẵng","Thành phố Trung ương","Trung","Đà Nẵng, Quảng Nam",16.0544,108.2022,11859.6,2750000,"Hải Châu","CQT-DN-48","Z3"),
        ("79","TP. Hồ Chí Minh","Thành phố Trung ương","Nam","TP.HCM, Bình Dương, Bà Rịa - Vũng Tàu",10.7769,106.7009,6772.6,13600000,"Sài Gòn","CQT-HCM-79","Z1"),
        ("92","Cần Thơ","Thành phố Trung ương","Nam","Cần Thơ, Sóc Trăng, Hậu Giang",10.0452,105.7469,6360.8,3250000,"Ninh Kiều","CQT-CT-92","Z3"),
        ("04","Cao Bằng","Tỉnh","Bắc",null,22.6663,106.2522,6700.4,550000,"Thục Phán","CQT-CB-04","Z5"),
        ("08","Tuyên Quang","Tỉnh","Bắc","Tuyên Quang, Hà Giang",21.8236,105.2142,13795.5,1740000,"Minh Xuân","CQT-TQ-08","Z6"),
        ("10","Lào Cai","Tỉnh","Bắc","Lào Cai, Yên Bái",22.4809,103.9755,13257.0,1660000,"Lào Cai","CQT-LC-10","Z5"),
        ("11","Điện Biên","Tỉnh","Bắc",null,21.3860,103.0230,9539.9,650000,"Điện Biên Phủ","CQT-DB-11","Z6"),
        ("12","Lai Châu","Tỉnh","Bắc",null,22.3862,103.4703,9068.7,490000,"Tân Phong","CQT-LCH-12","Z6"),
        ("14","Sơn La","Tỉnh","Bắc",null,21.3256,103.9188,14109.8,1320000,"Chiềng Cơi","CQT-SL-14","Z6"),
        ("19","Thái Nguyên","Tỉnh","Bắc","Thái Nguyên, Bắc Kạn",21.5942,105.8482,8375.3,1670000,"Phan Đình Phùng","CQT-TN-19","Z2"),
        ("20","Lạng Sơn","Tỉnh","Bắc",null,21.8537,106.7615,8310.2,810000,"Lương Văn Tri","CQT-LS-20","Z5"),
        ("22","Quảng Ninh","Tỉnh","Bắc",null,20.9599,107.0425,6207.9,1380000,"Hạ Long","CQT-QN-22","Z5"),
        ("25","Phú Thọ","Tỉnh","Bắc","Phú Thọ, Vĩnh Phúc, Hòa Bình",21.3227,105.4020,9361.4,3660000,"Việt Trì","CQT-PT-25","Z2"),
        ("27","Bắc Ninh","Tỉnh","Bắc","Bắc Ninh, Bắc Giang",21.1861,106.0763,4718.6,3500000,"Kinh Bắc","CQT-BN-27","Z2"),
        ("33","Hưng Yên","Tỉnh","Bắc","Hưng Yên, Thái Bình",20.6464,106.0511,2514.8,3200000,"Phố Hiến","CQT-HY-33","Z2"),
        ("37","Ninh Bình","Tỉnh","Bắc","Ninh Bình, Hà Nam, Nam Định",20.2506,105.9745,3942.6,3820000,"Hoa Lư","CQT-NB-37","Z2"),
        ("38","Thanh Hóa","Tỉnh","Trung",null,19.8067,105.7852,11114.7,3740000,"Hạc Thành","CQT-TH-38","Z3"),
        ("40","Nghệ An","Tỉnh","Trung",null,18.6796,105.6813,16486.5,3470000,"Thành Vinh","CQT-NA-40","Z3"),
        ("42","Hà Tĩnh","Tỉnh","Trung",null,18.3428,105.9057,5994.4,1320000,"Thành Sen","CQT-HT-42","Z3"),
        ("45","Quảng Trị","Tỉnh","Trung","Quảng Trị, Quảng Bình",16.8163,107.1003,12700.0,1580000,"Đông Hà","CQT-QT-45","Z5"),
        ("51","Quảng Ngãi","Tỉnh","Trung","Quảng Ngãi, Kon Tum",15.1214,108.8044,14832.6,1860000,"Cẩm Thành","CQT-QNG-51","Z3"),
        ("52","Gia Lai","Tỉnh","Trung","Gia Lai, Bình Định",13.9833,108.0000,21576.5,3150000,"Quy Nhơn","CQT-GL-52","Z4"),
        ("56","Khánh Hòa","Tỉnh","Trung","Khánh Hòa, Ninh Thuận",12.2388,109.1967,8555.9,1880000,"Nha Trang","CQT-KH-56","Z3"),
        ("66","Đắk Lắk","Tỉnh","Trung","Đắk Lắk, Phú Yên",12.6662,108.0378,18096.4,2830000,"Buôn Ma Thuột","CQT-DL-66","Z4"),
        ("68","Lâm Đồng","Tỉnh","Trung","Lâm Đồng, Đắk Nông, Bình Thuận",11.9404,108.4583,24233.1,3320000,"Xuân Hương - Đà Lạt","CQT-LD-68","Z4"),
        ("70","Đồng Nai","Tỉnh","Nam","Đồng Nai, Bình Phước",10.9453,106.8243,12737.2,4420000,"Trấn Biên","CQT-DNA-70","Z2"),
        ("72","Tây Ninh","Tỉnh","Nam","Tây Ninh, Long An",11.3352,106.1099,8536.4,2950000,"Tân Ninh","CQT-TNI-72","Z5"),
        ("82","Đồng Tháp","Tỉnh","Nam","Đồng Tháp, Tiền Giang",10.4938,105.6882,5938.6,3390000,"Cao Lãnh","CQT-DT-82","Z3"),
        ("86","Vĩnh Long","Tỉnh","Nam","Vĩnh Long, Bến Tre, Trà Vinh",10.2537,105.9722,6296.2,3360000,"Long Châu","CQT-VL-86","Z3"),
        ("89","An Giang","Tỉnh","Nam","An Giang, Kiên Giang",10.5216,105.1259,9888.9,3680000,"Rạch Giá","CQT-AG-89","Z6"),
        ("96","Cà Mau","Tỉnh","Nam","Cà Mau, Bạc Liêu",9.1768,105.1524,7942.4,2140000,"Tân Thành","CQT-CM-96","Z6")
    };

    // Mã tỉnh GSO chuẩn cho toàn bộ 63 tỉnh/thành trước sáp nhập 2025.
    private static readonly Dictionary<string, string> OldGsoCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Hà Nội"] = "01", ["Hà Giang"] = "02", ["Cao Bằng"] = "04", ["Bắc Kạn"] = "06", ["Tuyên Quang"] = "08",
        ["Lào Cai"] = "10", ["Điện Biên"] = "11", ["Lai Châu"] = "12", ["Sơn La"] = "14", ["Yên Bái"] = "15",
        ["Hòa Bình"] = "17", ["Thái Nguyên"] = "19", ["Lạng Sơn"] = "20", ["Quảng Ninh"] = "22", ["Bắc Giang"] = "24",
        ["Phú Thọ"] = "25", ["Vĩnh Phúc"] = "26", ["Bắc Ninh"] = "27", ["Hải Dương"] = "30", ["Hải Phòng"] = "31",
        ["Hưng Yên"] = "33", ["Thái Bình"] = "34", ["Hà Nam"] = "35", ["Nam Định"] = "36", ["Ninh Bình"] = "37",
        ["Thanh Hóa"] = "38", ["Nghệ An"] = "40", ["Hà Tĩnh"] = "42", ["Quảng Bình"] = "44", ["Quảng Trị"] = "45",
        ["Huế"] = "46", ["Thừa Thiên Huế"] = "46", ["Đà Nẵng"] = "48", ["Quảng Nam"] = "49", ["Quảng Ngãi"] = "51",
        ["Bình Định"] = "52", ["Phú Yên"] = "54", ["Khánh Hòa"] = "56", ["Ninh Thuận"] = "58", ["Bình Thuận"] = "60",
        ["Kon Tum"] = "62", ["Gia Lai"] = "64", ["Đắk Lắk"] = "66", ["Đắk Nông"] = "67", ["Lâm Đồng"] = "68",
        ["Bình Phước"] = "70", ["Tây Ninh"] = "72", ["Bình Dương"] = "74", ["Đồng Nai"] = "75", ["Bà Rịa - Vũng Tàu"] = "77",
        ["TP.HCM"] = "79", ["TP. Hồ Chí Minh"] = "79", ["Long An"] = "80", ["Tiền Giang"] = "82", ["Bến Tre"] = "83",
        ["Trà Vinh"] = "84", ["Vĩnh Long"] = "86", ["Đồng Tháp"] = "87", ["An Giang"] = "89", ["Kiên Giang"] = "91",
        ["Cần Thơ"] = "92", ["Hậu Giang"] = "93", ["Sóc Trăng"] = "94", ["Bạc Liêu"] = "95", ["Cà Mau"] = "96"
    };

    private static readonly (string pcode, string name, string kind, string? merged, string oldDist, double lat, double lng)[] W =
    {
        ("01","Phường Hoàn Kiếm","Phường","Hoàn Kiếm (một phần), Hàng Bạc, Hàng Đào","Quận Hoàn Kiếm",21.0288,105.8525),
        ("01","Phường Ba Đình","Phường","Ba Đình, Điện Biên, Quán Thánh","Quận Ba Đình",21.0352,105.8342),
        ("01","Phường Cầu Giấy","Phường","Dịch Vọng, Quan Hoa","Quận Cầu Giấy",21.0333,105.7944),
        ("01","Phường Hà Đông","Phường","Quang Trung, Yết Kiêu, Nguyễn Trãi","Quận Hà Đông",20.9718,105.7785),
        ("79","Phường Sài Gòn","Phường","Bến Nghé, Bến Thành, Đa Kao","Quận 1",10.7798,106.6990),
        ("79","Phường Chợ Lớn","Phường","Phường 11, 12, 13","Quận 5",10.7536,106.6625),
        ("79","Phường Thủ Đức","Phường","Linh Chiểu, Trường Thọ, Bình Thọ","TP. Thủ Đức",10.8494,106.7537),
        ("79","Phường Thủ Dầu Một","Phường","Phú Cường, Hiệp Thành, Chánh Nghĩa","TP. Thủ Dầu Một (Bình Dương)",10.9804,106.6519),
        ("79","Phường Vũng Tàu","Phường","Phường 1, Phường 2, Thắng Tam","TP. Vũng Tàu (BR-VT)",10.3460,107.0843),
        ("48","Phường Hải Châu","Phường","Hải Châu 1, Hải Châu 2, Nam Dương","Quận Hải Châu",16.0678,108.2208),
        ("48","Phường Hội An","Phường","Minh An, Cẩm Phô, Sơn Phong","TP. Hội An (Quảng Nam)",15.8801,108.3380),
        ("31","Phường Hồng Bàng","Phường","Hoàng Văn Thụ, Minh Khai, Quang Trung","Quận Hồng Bàng",20.8588,106.6805),
        ("31","Phường Hải Dương","Phường","Trần Hưng Đạo, Nguyễn Trãi, Trần Phú","TP. Hải Dương (Hải Dương)",20.9373,106.3146),
        ("92","Phường Ninh Kiều","Phường","Tân An, Thới Bình, Xuân Khánh","Quận Ninh Kiều",10.0365,105.7875),
        ("46","Phường Thuận Hóa","Phường","Phú Hội, Phú Nhuận, Vĩnh Ninh","Quận Thuận Hóa",16.4674,107.5955),
        ("22","Đặc khu Vân Đồn","Đặc khu","Thị trấn Cái Rồng và các xã đảo","Huyện Vân Đồn",21.0642,107.4275),
        ("56","Phường Nha Trang","Phường","Lộc Thọ, Tân Tiến, Phước Hòa","TP. Nha Trang",12.2451,109.1943),
        ("68","Phường Xuân Hương - Đà Lạt","Phường","Phường 1, Phường 2, Phường 3, Phường 4","TP. Đà Lạt",11.9465,108.4419)
    };

    // Cửa khẩu, cảng biển, kho fulfillment trọng điểm & phường trung tâm bổ sung (mã định danh cố định, idempotent).
    private static readonly (string pcode, string code, string name, string kind, string? merged, string oldDist, double lat, double lng)[] HubWards =
    {
        ("20","20CK01","Cửa khẩu Quốc tế Hữu Nghị","Cửa khẩu","Thị trấn Đồng Đăng","Huyện Cao Lộc (Lạng Sơn)",21.9708,106.7125),
        ("20","20CK02","Cửa khẩu Tân Thanh","Cửa khẩu","Xã Tân Thanh","Huyện Văn Lãng (Lạng Sơn)",21.9996,106.6472),
        ("22","22CK01","Cửa khẩu Quốc tế Móng Cái","Cửa khẩu","Phường Trần Phú - Hòa Lạc","TP. Móng Cái (Quảng Ninh)",21.5276,107.9718),
        ("10","10CK01","Cửa khẩu Quốc tế Lào Cai","Cửa khẩu","Phường Lào Cai","TP. Lào Cai",22.5056,103.9636),
        ("31","31CB01","Cảng Hải Phòng (Chùa Vẽ - Lạch Huyện)","Cảng biển","Đông Hải 1 - Cát Hải","Quận Hải An / Huyện Cát Hải",20.8502,106.7426),
        ("79","79CB01","Cảng Cát Lái (Tân Cảng Sài Gòn)","Cảng biển","Phường Cát Lái","TP. Thủ Đức (TP.HCM)",10.7574,106.7918),
        ("79","79KH01","Kho Thủ Đức (Fulfillment Hub Miền Nam)","Kho trung chuyển","Phường Linh Trung - Tân Phú","TP. Thủ Đức (TP.HCM)",10.8698,106.7834),
        ("01","01KH01","Kho Long Biên (Fulfillment Hub Miền Bắc)","Kho trung chuyển","Phường Phúc Lợi - Việt Hưng","Quận Long Biên (Hà Nội)",21.0456,105.9182),
        ("48","48KH01","Kho Đà Nẵng (Fulfillment Hub Miền Trung)","Kho trung chuyển","Phường Hòa Khánh Bắc","Quận Liên Chiểu (Đà Nẵng)",16.0775,108.1384),
        ("48","48CB01","Cảng Tiên Sa - Liên Chiểu","Cảng biển","Phường Thọ Quang","Quận Sơn Trà (Đà Nẵng)",16.1228,108.2215),
        ("72","72CK01","Cửa khẩu Quốc tế Mộc Bài","Cửa khẩu","Xã Lợi Thuận","Huyện Bến Cầu (Tây Ninh)",11.0776,106.1742),
        ("45","45CK01","Cửa khẩu Quốc tế Lao Bảo","Cửa khẩu","Thị trấn Lao Bảo","Huyện Hướng Hóa (Quảng Trị)",16.6203,106.5974),
        ("89","89CK01","Cửa khẩu Quốc tế Tịnh Biên","Cửa khẩu","Phường Tịnh Biên","Thị xã Tịnh Biên (An Giang)",10.6063,104.9389),
        ("70","70KH01","Kho vận ICD Sóng Thần - Biên Hòa","Kho trung chuyển","Phường An Bình","TP. Biên Hòa (Đồng Nai)",10.9032,106.7579),
        ("27","27KH01","Kho Công nghiệp Yên Phong - VSIP Bắc Ninh","Kho trung chuyển","Xã Yên Trung","Huyện Yên Phong (Bắc Ninh)",21.1984,105.9776),
        ("92","92KH01","Kho Trung chuyển Cần Thơ (Hub ĐBSCL)","Kho trung chuyển","Phường Hưng Phú","Quận Cái Răng (Cần Thơ)",10.0155,105.7924),
        ("56","56CB01","Cảng Quốc tế Cam Ranh","Cảng biển","Phường Cam Linh","TP. Cam Ranh (Khánh Hòa)",11.8842,109.1678),
        ("01","01KH02","Kho Nội Bài (Air Cargo Hub)","Kho trung chuyển","Xã Phú Minh","Huyện Sóc Sơn (Hà Nội)",21.2187,105.8042),
        ("79","79KH02","Kho Tân Sơn Nhất (Air Express Hub)","Kho trung chuyển","Phường 2","Quận Tân Bình (TP.HCM)",10.8185,106.6588),
        ("38","38W001","Phường Hạc Thành","Phường","Lam Sơn, Ba Đình, Điện Biên","TP. Thanh Hóa",19.8075,105.7764),
        ("40","40W001","Phường Thành Vinh","Phường","Hưng Bình, Lê Mao, Quang Trung","TP. Vinh (Nghệ An)",18.6754,105.6801),
        ("66","66W001","Phường Buôn Ma Thuột","Phường","Thắng Lợi, Tân Lợi, Tự An","TP. Buôn Ma Thuột (Đắk Lắk)",12.6797,108.0447)
    };

    // Phường/Xã/Đặc khu mở rộng phủ thêm nhiều tỉnh & hải đảo ODA.
    private static readonly (string pcode, string code, string name, string kind, string? merged, string oldDist, double lat, double lng, bool isOda, string tier)[] ExtraWards =
    {
        ("89","89DK01","Đặc khu Phú Quốc","Đặc khu","Dương Đông, An Thới và các xã đảo","TP. Phú Quốc (Kiên Giang)",10.2149,103.9612,true,"Hải đảo"),
        ("79","79DK01","Đặc khu Côn Đảo","Đặc khu","Thị trấn Côn Đảo","Huyện Côn Đảo (BR-VT)",8.6869,106.6056,true,"Hải đảo"),
        ("51","51DK01","Đặc khu Lý Sơn","Đặc khu","An Vĩnh, An Hải, An Bình","Huyện Lý Sơn (Quảng Ngãi)",15.3788,109.1155,true,"Hải đảo"),
        ("04","04W001","Phường Thục Phán","Phường","Hợp Giang, Sông Bằng, Tân Giang","TP. Cao Bằng",22.6657,106.2579,false,"Miền núi"),
        ("08","08W001","Phường Minh Xuân","Phường","Minh Xuân, Phan Thiết, Tân Quang","TP. Tuyên Quang",21.8235,105.2140,false,"Miền núi"),
        ("11","11W001","Phường Điện Biên Phủ","Phường","Mường Thanh, Tân Thanh, Him Lam","TP. Điện Biên Phủ",21.3858,103.0219,true,"Miền núi"),
        ("12","12W001","Phường Tân Phong","Phường","Tân Phong, Đoàn Kết, Quyết Thắng","TP. Lai Châu",22.3964,103.4581,true,"Miền núi"),
        ("14","14W001","Phường Chiềng Cơi","Phường","Chiềng Lề, Quyết Thắng, Tô Hiệu","TP. Sơn La",21.3267,103.9144,true,"Miền núi"),
        ("19","19W001","Phường Phan Đình Phùng","Phường","Hoàng Văn Thụ, Phan Đình Phùng, Trưng Vương","TP. Thái Nguyên",21.5928,105.8442,false,"Đô thị"),
        ("20","20W001","Phường Lương Văn Tri","Phường","Chi Lăng, Tam Thanh, Vĩnh Trại","TP. Lạng Sơn",21.8529,106.7610,false,"Biên giới"),
        ("25","25W001","Phường Việt Trì","Phường","Gia Cẩm, Nông Trang, Tiên Cát","TP. Việt Trì",21.3100,105.4018,false,"Đô thị"),
        ("27","27W001","Phường Kinh Bắc","Phường","Suối Hoa, Tiền An, Vũ Ninh","TP. Bắc Ninh",21.1860,106.0762,false,"Đô thị"),
        ("33","33W001","Phường Phố Hiến","Phường","Hiến Nam, Hồng Châu, Lê Lợi","TP. Hưng Yên",20.6462,106.0510,false,"Đô thị"),
        ("37","37W001","Phường Hoa Lư","Phường","Đông Thành, Tân Thành, Vân Giang","TP. Hoa Lư (Ninh Bình)",20.2546,105.9751,false,"Đô thị"),
        ("42","42W001","Phường Thành Sen","Phường","Bắc Hà, Nam Hà, Trần Phú","TP. Hà Tĩnh",18.3429,105.9056,false,"Đô thị"),
        ("45","45W001","Phường Đông Hà","Phường","Phường 1, Phường 3, Đông Lễ","TP. Đông Hà",16.8162,107.1001,false,"Đô thị"),
        ("52","52W001","Phường Quy Nhơn","Phường","Lê Hồng Phong, Lý Thường Kiệt, Trần Phú","TP. Quy Nhơn (Bình Định)",13.7829,109.2197,false,"Đô thị"),
        ("70","70W001","Phường Trấn Biên","Phường","Bửu Long, Quyết Thắng, Quang Vinh","TP. Biên Hòa",10.9465,106.8241,false,"Đô thị"),
        ("72","72W001","Phường Tân Ninh","Phường","Phường 1, Phường 2, Phường 3","TP. Tây Ninh",11.3105,106.0982,false,"Đô thị"),
        ("82","82W001","Phường Cao Lãnh","Phường","Phường 1, Phường 2, Hòa Thuận","TP. Cao Lãnh",10.4602,105.6329,false,"Đô thị"),
        ("86","86W001","Phường Long Châu","Phường","Phường 1, Phường 2, Phường 9","TP. Vĩnh Long",10.2541,105.9721,false,"Đô thị"),
        ("96","96W001","Phường Tân Thành","Phường","Phường 2, Phường 5, Tân Thành","TP. Cà Mau",9.1768,105.1524,true,"Nông thôn")
    };

    private static readonly (string code, string customs, string name, string type, string country, string pcode, double avgH, double delayH, long fee, string state, string? alt)[] Gates =
    {
        ("20CK01","11CC01","Cửa khẩu Quốc tế Hữu Nghị","Biên giới bộ","CN","20",8.0,0.0,350000,"NormalOpen","20CK02"),
        ("20CK02","11CC02","Cửa khẩu Tân Thanh","Biên giới bộ","CN","20",7.5,8.0,320000,"PeakQueue","20CK01"),
        ("22CK01","15CC01","Cửa khẩu Quốc tế Móng Cái","Biên giới bộ","CN","22",6.5,0.0,310000,"NormalOpen","31CB01"),
        ("10CK01","12CC01","Cửa khẩu Quốc tế Lào Cai","Biên giới bộ","CN","10",7.0,0.0,290000,"NormalOpen","20CK01"),
        ("72CK01","45CC01","Cửa khẩu Quốc tế Mộc Bài","Biên giới bộ","KH","72",5.0,0.0,260000,"NormalOpen","89CK01"),
        ("45CK01","32CC01","Cửa khẩu Quốc tế Lao Bảo","Biên giới bộ","LA","45",6.0,0.0,250000,"NormalOpen","48CB01"),
        ("89CK01","51CC01","Cửa khẩu Quốc tế Tịnh Biên","Biên giới bộ","KH","89",6.5,5.0,240000,"PeakQueue","72CK01"),
        ("31CB01","03CC01","Cảng Hải Phòng (Chùa Vẽ - Lạch Huyện)","Cảng biển","INTL","31",14.0,0.0,480000,"NormalOpen","48CB01"),
        ("79CB01","02CC01","Cảng Cát Lái (Tân Cảng Sài Gòn)","Cảng biển","INTL","79",16.0,0.0,520000,"NormalOpen","56CB01"),
        ("48CB01","04CC01","Cảng Tiên Sa - Liên Chiểu","Cảng biển","INTL","48",12.0,0.0,420000,"NormalOpen","31CB01"),
        ("56CB01","37CC01","Cảng Quốc tế Cam Ranh","Cảng biển","INTL","56",11.0,0.0,400000,"NormalOpen","79CB01"),
        ("79KH01","HUB-MN01","Kho Thủ Đức (Fulfillment Hub Miền Nam)","Kho trung chuyển","VN","79",2.5,0.0,45000,"NormalOpen","70KH01"),
        ("01KH01","HUB-MB01","Kho Long Biên (Fulfillment Hub Miền Bắc)","Kho trung chuyển","VN","01",2.5,0.0,45000,"NormalOpen","27KH01"),
        ("48KH01","HUB-MT01","Kho Đà Nẵng (Fulfillment Hub Miền Trung)","Kho trung chuyển","VN","48",2.0,0.0,40000,"NormalOpen","48CB01"),
        ("70KH01","HUB-MN02","Kho vận ICD Sóng Thần - Biên Hòa","Kho trung chuyển","VN","70",3.0,0.0,55000,"NormalOpen","79KH01"),
        ("27KH01","HUB-MB02","Kho Công nghiệp Yên Phong - VSIP Bắc Ninh","Kho trung chuyển","VN","27",2.5,0.0,50000,"NormalOpen","01KH01"),
        ("92KH01","HUB-DB01","Kho Trung chuyển Cần Thơ (Hub ĐBSCL)","Kho trung chuyển","VN","92",3.0,0.0,50000,"NormalOpen","79KH01"),
        ("01KH02","AIR-HAN","Kho Nội Bài (Air Cargo Hub)","Hàng không","INTL","01",4.0,0.0,180000,"NormalOpen","79KH02"),
        ("79KH02","AIR-SGN","Kho Tân Sơn Nhất (Air Express Hub)","Hàng không","INTL","79",4.0,0.0,180000,"NormalOpen","01KH02")
    };

    private static readonly (string code, string name, string originReg, string tier, int dim, long baseFee, long extraKg, double baf, long oda, double cod, long minFee)[] Zones =
    {
        ("Z1","Zone 1 — Nội tỉnh & Nội đô Siêu tốc","Toàn quốc","Nội tỉnh / Đô thị",6000,22000,4500,8.0,0,1.0,22000),
        ("Z2","Zone 2 — Nội miền Đồng bằng & KCN","Bắc","Nội miền",6000,32000,7500,10.0,0,1.2,32000),
        ("Z3","Zone 3 — Cận vùng Bắc–Trung / Nam–Trung","Trung","Cận vùng",6000,45000,11000,12.0,0,1.2,45000),
        ("Z4","Zone 4 — Liên miền Bắc ↔ Nam Trục CT01","Toàn quốc","Liên miền",5000,58000,14500,14.0,0,1.5,58000),
        ("Z5","Zone 5 — Hành lang Cửa khẩu Biên giới CN/LA/KH","Biên giới CN","Miền núi / Biên giới",5000,75000,18000,15.0,25000,1.5,75000),
        ("Z6","Zone 6 — Vùng sâu, Miền núi cao & Hải đảo ODA","Toàn quốc","Hải đảo / ODA",5000,92000,22000,16.0,55000,1.8,95000),
        ("Z1-EXP","Zone 1 Express — Giao hỏa tốc Nội đô","Toàn quốc","Nội tỉnh / Đô thị",5000,34000,6500,8.0,0,1.0,34000),
        ("Z2-EXP","Zone 2 Express — Tuyến nhanh Nội miền","Bắc","Nội miền",5000,48000,10500,10.0,0,1.2,48000),
        ("Z3-EXP","Zone 3 Express — Bay / Cao tốc Cận vùng","Trung","Cận vùng",5000,68000,15500,12.0,0,1.2,68000),
        ("Z4-EXP","Zone 4 Express — Air Cargo Bắc ↔ Nam","Toàn quốc","Liên miền",5000,95000,22500,14.0,0,1.5,95000),
        ("Z5-EXP","Zone 5 Express — Thông quan ưu tiên Biên giới","Biên giới CN","Miền núi / Biên giới",5000,115000,26000,15.0,25000,1.5,115000),
        ("Z6-EXP","Zone 6 Express — Bay / Tàu cao tốc Hải đảo","Toàn quốc","Hải đảo / ODA",5000,140000,32000,16.0,65000,1.8,140000),
        ("Z1-COLD","Zone 1 Cold — Chuỗi lạnh Nội tỉnh (2–8°C)","Toàn quốc","Nội tỉnh / Đô thị",5000,42000,8000,12.0,0,1.0,42000),
        ("Z2-COLD","Zone 2 Cold — Xe lạnh Nội miền","Nam","Nội miền",5000,62000,13000,14.0,0,1.2,62000),
        ("Z4-COLD","Zone 4 Cold — Container lạnh Bắc ↔ Nam","Toàn quốc","Liên miền",5000,125000,24000,18.0,0,1.5,125000),
        ("Z5-COLD","Zone 5 Cold — Nông sản lạnh Cửa khẩu","Biên giới CN","Miền núi / Biên giới",5000,145000,28000,18.0,30000,1.5,145000)
    };

    private static readonly (string from, string to, string svc, string? gate, double km, double terrain, string cutoff, double minH, double maxH, int days, double penalty)[] LeadTimes =
    {
        ("20","01","Standard","20CK01",168,1.15,"16:30",4.5,7.0,1,5.0),
        ("20","01","Express","20CK01",168,1.15,"17:30",3.0,5.0,1,8.0),
        ("20","01","Cold","20CK01",168,1.18,"15:00",5.0,8.0,1,10.0),
        ("20","79","Standard","20CK01",1690,1.08,"15:30",52.0,66.0,3,5.0),
        ("20","79","Express","20CK01",1690,1.08,"16:30",24.0,32.0,2,8.0),
        ("20","79","Cold","20CK01",1690,1.10,"14:30",56.0,70.0,3,10.0),
        ("22","01","Standard","22CK01",295,1.08,"16:00",6.0,9.0,1,5.0),
        ("22","01","Express","22CK01",295,1.08,"17:00",4.5,6.5,1,8.0),
        ("10","01","Standard","10CK01",305,1.18,"16:00",6.5,10.0,1,5.0),
        ("10","01","Express","10CK01",305,1.18,"17:00",4.5,7.0,1,8.0),
        ("01","79","Standard",null,1620,1.05,"17:00",46.0,58.0,3,5.0),
        ("01","79","Express",null,1620,1.05,"18:00",18.0,26.0,1,10.0),
        ("01","79","Cold",null,1620,1.08,"15:30",48.0,60.0,3,10.0),
        ("79","01","Standard",null,1620,1.05,"17:00",46.0,58.0,3,5.0),
        ("79","01","Express",null,1620,1.05,"18:00",18.0,26.0,1,10.0),
        ("01","48","Standard",null,765,1.08,"16:30",18.0,24.0,2,5.0),
        ("01","48","Express",null,765,1.08,"17:30",10.0,14.0,1,8.0),
        ("79","48","Standard",null,855,1.08,"16:30",20.0,28.0,2,5.0),
        ("79","48","Express",null,855,1.08,"17:30",10.0,15.0,1,8.0),
        ("01","11","Standard",null,455,1.42,"14:30",11.0,15.0,2,5.0),
        ("79","92","Standard",null,175,1.02,"17:30",4.0,6.0,1,5.0),
        ("79","92","Express",null,175,1.02,"18:30",2.5,4.0,1,8.0),
        ("79","89","Standard",null,265,1.28,"14:00",14.0,24.0,2,6.0),
        ("79","72","Standard","72CK01",75,1.05,"16:30",2.5,4.0,1,5.0),
        ("48","45","Standard","45CK01",245,1.22,"15:30",6.0,9.0,1,5.0),
        ("31","79","Standard","31CB01",1580,1.10,"15:00",72.0,96.0,4,5.0),
        ("01","31","Standard","31CB01",115,1.00,"17:30",2.5,4.0,1,4.0),
        ("79","70","Standard",null,42,1.00,"18:00",1.5,3.0,1,4.0),
        ("01","27","Standard",null,40,1.00,"18:00",1.5,3.0,1,4.0),
        ("79","68","Standard",null,305,1.26,"16:00",7.5,10.0,1,5.0),
        ("79","96","Standard",null,310,1.12,"15:30",8.0,11.0,1,5.0)
    };

    private static readonly (string code, string name, string tier, string brand, string pcode, string pname, string dist, string addr, double lat, double lng, string services, string hours, string hotline, string email, double radiusKm)[] Dealers =
    {
        ("DL-HN-01", "Hyundai Đông Đô 3S (Cầu Giấy)", "3S", "Hyundai", "01", "Hà Nội", "Cầu Giấy", "Số 11 Hoàng Quốc Việt, Nghĩa Đô, Hà Nội", 21.0468, 105.7995, "Sales, Service, SpareParts, BodyPaint, EV Charging", "07:30 - 18:30", "1900-636-001", "cskh@hyundaidongdo.vn", 18),
        ("DL-HN-02", "Hyundai Giải Phóng 3S (Hoàng Mai)", "3S", "Hyundai", "01", "Hà Nội", "Hoàng Mai", "510 Ngọc Hồi, Thanh Trì, Hà Nội", 20.9465, 105.8442, "Sales, Service, SpareParts, BodyPaint, Warranty", "08:00 - 18:00", "1900-636-002", "sales@hyundaigiaiphong.vn", 20),
        ("DL-HN-03", "Hyundai Long Biên 3S", "3S", "Hyundai", "01", "Hà Nội", "Long Biên", "Số 3+5 Nguyễn Văn Linh, Long Biên, Hà Nội", 21.0502, 105.9082, "Sales, Service, SpareParts, BodyPaint", "08:00 - 18:00", "1900-636-003", "cskh@hyundailongbien.vn", 18),
        ("DL-HN-04", "VinaCore Express Hub Mỹ Đình 1S", "1S", "VinaCore", "01", "Hà Nội", "Nam Từ Liêm", "18 Phạm Hùng, Mỹ Đình, Hà Nội", 21.0280, 105.7780, "Sales, Showroom, Finance, TestDrive", "08:30 - 19:00", "1900-686-011", "mydinh@vinacore.vn", 12),
        ("DL-HP-01", "Hyundai Hải Phòng 3S (Hồng Bàng)", "3S", "Hyundai", "31", "Hải Phòng", "Hồng Bàng", "742 Nguyễn Văn Linh, Lê Chân, Hải Phòng", 20.8405, 106.6632, "Sales, Service, SpareParts, BodyPaint", "08:00 - 17:30", "1900-636-031", "info@hyundaihaiphong.vn", 22),
        ("DL-QN-01", "Hyundai Quảng Ninh 3S (Hạ Long)", "3S", "Hyundai", "22", "Quảng Ninh", "Hạ Long", "Km 105 QL18A, Hà Khẩu, Hạ Long, Quảng Ninh", 20.9688, 107.0185, "Sales, Service, SpareParts, BodyPaint, Fleet", "08:00 - 17:30", "1900-636-022", "cskh@hyundaiquangninh.vn", 25),
        ("DL-BN-01", "Hyundai Bắc Ninh 3S (VSIP)", "3S", "Hyundai", "27", "Bắc Ninh", "Kinh Bắc", "Lê Thái Tổ, Võ Cường, TP. Bắc Ninh", 21.1742, 106.0650, "Sales, Service, SpareParts", "08:00 - 17:30", "1900-636-027", "info@hyundaibacninh.vn", 20),
        ("DL-TN-01", "Hyundai Thái Nguyên 3S", "3S", "Hyundai", "19", "Thái Nguyên", "Phan Đình Phùng", "Đường Bắc Sơn, Hoàng Văn Thụ, Thái Nguyên", 21.5880, 105.8402, "Sales, Service, SpareParts", "08:00 - 17:30", "1900-636-019", "cskh@hyundaithainguyen.vn", 28),
        ("DL-PT-01", "Hyundai Việt Trì 3S (Phú Thọ)", "3S", "Hyundai", "25", "Phú Thọ", "Việt Trì", "ĐL Hùng Vương, Khu 4, Vân Phú, Việt Trì", 21.3391, 105.3822, "Sales, Service, SpareParts", "08:00 - 17:30", "1900-636-025", "info@hyundaiviettri.vn", 28),
        ("DL-TH-01", "Hyundai Thanh Hóa 3S", "3S", "Hyundai", "38", "Thanh Hóa", "Hạc Thành", "174 ĐL Lê Lợi, Đông Hương, Thanh Hóa", 19.8058, 105.7924, "Sales, Service, SpareParts, BodyPaint", "08:00 - 17:30", "1900-636-038", "cskh@hyundaithanhhoa.vn", 30),
        ("DL-NA-01", "Hyundai Vinh 3S (Nghệ An)", "3S", "Hyundai", "40", "Nghệ An", "Thành Vinh", "Km3+500 ĐL V.I. Lê Nin, TP. Vinh, Nghệ An", 18.6982, 105.6895, "Sales, Service, SpareParts, BodyPaint, Rescue24/7", "07:30 - 18:00", "1900-636-040", "cskh@hyundaivinh.vn", 35),
        ("DL-HUE-01", "Hyundai Huế 3S (Thuận Hóa)", "3S", "Hyundai", "46", "Huế", "Thuận Hóa", "97 An Dương Vương, An Đông, TP. Huế", 16.4495, 107.6020, "Sales, Service, SpareParts", "08:00 - 17:30", "1900-636-046", "cskh@hyundaihue.vn", 24),
        ("DL-DN-01", "Hyundai Sông Hàn 3S (Đà Nẵng)", "3S", "Hyundai", "48", "Đà Nẵng", "Hải Châu", "86 Duy Tân, Hòa Thuận Đông, Hải Châu, Đà Nẵng", 16.0508, 108.2106, "Sales, Service, SpareParts, BodyPaint, EV Charging", "07:30 - 18:00", "1900-636-048", "cskh@hyundaisonghan.vn", 22),
        ("DL-DN-02", "VinaCore Service Center Liên Chiểu", "ServiceCenter", "VinaCore", "48", "Đà Nẵng", "Liên Chiểu", "210 Tôn Đức Thắng, Liên Chiểu, Đà Nẵng", 16.0685, 108.1528, "Service, SpareParts, BodyPaint, Warranty", "08:00 - 17:30", "1900-686-048", "service-dn@vinacore.vn", 18),
        ("DL-KH-01", "Hyundai Nha Trang 3S (Khánh Hòa)", "3S", "Hyundai", "56", "Khánh Hòa", "Nha Trang", "118 Đường 23/10, Phương Sơn, Nha Trang, Khánh Hòa", 12.2488, 109.1745, "Sales, Service, SpareParts, BodyPaint", "08:00 - 17:30", "1900-636-056", "cskh@hyundainhatrang.vn", 26),
        ("DL-DL-01", "Hyundai Đắk Lắk 3S (Buôn Ma Thuột)", "3S", "Hyundai", "66", "Đắk Lắk", "Buôn Ma Thuột", "15A Nguyễn Chí Thanh, Tân An, Buôn Ma Thuột", 12.6945, 108.0715, "Sales, Service, SpareParts", "08:00 - 17:30", "1900-636-066", "cskh@hyundaidaklak.vn", 35),
        ("DL-LD-01", "Hyundai Đà Lạt 1S & Xưởng Dịch vụ", "1S", "Hyundai", "68", "Lâm Đồng", "Xuân Hương - Đà Lạt", "12 Đường 3/4, Phường 3, TP. Đà Lạt", 11.9265, 108.4480, "Sales, Showroom, TestDrive, QuickService", "08:00 - 17:30", "1900-636-068", "cskh@hyundaidalat.vn", 22),
        ("DL-HCM-01", "Hyundai Ngọc An 3S (Thủ Đức)", "3S", "Hyundai", "79", "TP. Hồ Chí Minh", "Thủ Đức", "327 Quốc lộ 13, Hiệp Bình Phước, Thủ Đức, TP.HCM", 10.8355, 106.7165, "Sales, Service, SpareParts, BodyPaint, EV Charging", "07:30 - 18:30", "1900-636-079", "cskh@hyundaingocan.vn", 18),
        ("DL-HCM-02", "Hyundai Gia Định 3S (Tân Bình)", "3S", "Hyundai", "79", "TP. Hồ Chí Minh", "Tân Bình", "94-96 Phạm Đình Hổ / Cộng Hòa, TP.HCM", 10.8012, 106.6485, "Sales, Service, SpareParts, BodyPaint", "08:00 - 18:00", "1900-636-080", "cskh@hyundaigiadinh.vn", 16),
        ("DL-HCM-03", "Hyundai Sài Gòn Showroom Quận 1", "1S", "Hyundai", "79", "TP. Hồ Chí Minh", "Sài Gòn", "66 Phổ Quang / Lê Lợi, Quận 1, TP.HCM", 10.7745, 106.7010, "Sales, Showroom, Finance, Fleet", "08:30 - 19:30", "1900-636-081", "q1@hyundaisaigon.vn", 12),
        ("DL-BD-01", "Hyundai Bình Dương 3S (Thủ Dầu Một)", "3S", "Hyundai", "79", "TP. Hồ Chí Minh", "Thủ Dầu Một - Bình Dương", "538 Đại lộ Bình Dương, Hiệp Thành, Thủ Dầu Một, Bình Dương", 10.9804, 106.6519, "Sales, Service, SpareParts, BodyPaint, EV Charging", "07:30 - 18:00", "1900-636-074", "cskh@hyundaibinhduong.vn", 22),
        ("DL-DNA-01", "Hyundai Biên Hòa 3S (Đồng Nai)", "3S", "Hyundai", "70", "Đồng Nai", "Trấn Biên", "210 Xa lộ Hà Nội, Tam Hòa, Biên Hòa, Đồng Nai", 10.9412, 106.8742, "Sales, Service, SpareParts, BodyPaint, EV Charging", "08:00 - 18:00", "1900-636-070", "cskh@hyundaibienhoa.vn", 24),
        ("DL-CT-01", "Hyundai Tây Đô 3S (Cần Thơ)", "3S", "Hyundai", "92", "Cần Thơ", "Ninh Kiều", "91 Cách Mạng Tháng 8, An Thới, Cần Thơ", 10.0568, 105.7642, "Sales, Service, SpareParts, BodyPaint, Rescue24/7", "07:30 - 18:00", "1900-636-092", "cskh@hyundaitaydo.vn", 30),
        ("DL-AG-01", "Hyundai An Giang 3S (Long Xuyên)", "3S", "Hyundai", "89", "An Giang", "Long Xuyên", "26/2A Trần Hưng Đạo, Mỹ Thới, An Giang", 10.3542, 105.4585, "Sales, Service, SpareParts", "08:00 - 17:30", "1900-636-089", "cskh@hyundaiangiang.vn", 32),
        ("DL-CM-01", "VinaCore Service Cà Mau", "ServiceCenter", "VinaCore", "96", "Cà Mau", "Tân Thành", "QL1A Lý Văn Lâm, TP. Cà Mau", 9.1524, 105.1402, "Service, SpareParts, Warranty", "08:00 - 17:30", "1900-686-096", "service-cm@vinacore.vn", 35)
    };

    private static string BuildBoundaryGeoJson(string code, string name, double lat, double lng, double areaKm2)
    {
        var halfSide = Math.Clamp(Math.Sqrt(Math.Max(200, areaKm2)) / 220.0, 0.14, 0.75);
        var f = CultureInfo.InvariantCulture;
        string Pt(double x, double y) => $"[{x.ToString("0.0000", f)},{y.ToString("0.0000", f)}]";
        var ring = string.Join(",",
            Pt(lng - halfSide * 0.9, lat + halfSide * 0.7),
            Pt(lng + halfSide * 0.95, lat + halfSide * 0.65),
            Pt(lng + halfSide * 1.05, lat - halfSide * 0.2),
            Pt(lng + halfSide * 0.55, lat - halfSide * 0.8),
            Pt(lng - halfSide * 0.85, lat - halfSide * 0.65),
            Pt(lng - halfSide * 1.0, lat + halfSide * 0.1),
            Pt(lng - halfSide * 0.9, lat + halfSide * 0.7));
        return $"{{\"type\":\"Feature\",\"properties\":{{\"code\":\"{code}\",\"name\":\"{name}\"}},\"geometry\":{{\"type\":\"Polygon\",\"coordinates\":[[{ring}]]}}}}";
    }

    public static async Task SeedAsync(AppDbContext db)
    {
        // Hai tiến trình khởi động cùng lúc (rolling deploy) phải lần lượt tạo bảng và nạp dữ liệu
        await using var startupLock = await VinaCore.Core.Data.VinaSafeMigrator.LockStartupAsync(Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.GetConnectionString(db.Database) ?? "", "minigeo");
        await db.Database.EnsureCreatedAsync();
        await VinaCore.Data.VinaEfSchemaHealer.EnsureSchemaAsync(db);
        await MigrateSchemaAsync(db);
        await SeedRichEnterpriseDataAsync(db);
    }

    /// <summary>Backfill đầy đủ 34 tỉnh/TP, 63 đơn vị cũ (kèm OldCode GSO), phường trọng điểm, cửa khẩu/cảng, vùng cước &amp; ma trận lead-time — 100% idempotent.</summary>
    public static async Task SeedRichEnterpriseDataAsync(AppDbContext db)
    {
        // 1. Đảm bảo đủ 34 tỉnh/TP sau sáp nhập 2025 + backfill tọa độ/GeoJSON/TaxAuthorityCode/DefaultZoneCode
        var existingProvinces = await db.Provinces.IgnoreQueryFilters().ToListAsync();
        var provByCode = existingProvinces.ToDictionary(p => p.Code, StringComparer.OrdinalIgnoreCase);
        bool provDirty = false;

        foreach (var x in P)
        {
            if (!provByCode.TryGetValue(x.code, out var pv))
            {
                pv = new Province
                {
                    Code = x.code,
                    Name = x.name,
                    Kind = x.kind,
                    Region = x.region,
                    MergedFrom = x.merged,
                    Latitude = x.lat,
                    Longitude = x.lng,
                    AreaKm2 = x.areaKm2,
                    Population = x.pop,
                    AdminCenter = x.center,
                    TaxAuthorityCode = x.taxCode,
                    DefaultZoneCode = x.zoneCode,
                    BoundaryGeoJson = BuildBoundaryGeoJson(x.code, x.name, x.lat, x.lng, x.areaKm2)
                };
                db.Provinces.Add(pv);
                provByCode[x.code] = pv;
                provDirty = true;
            }
            else
            {
                if (pv.Latitude == null || pv.BoundaryGeoJson == null)
                {
                    pv.Latitude = x.lat;
                    pv.Longitude = x.lng;
                    pv.AreaKm2 = x.areaKm2;
                    pv.Population = x.pop;
                    pv.AdminCenter = x.center;
                    pv.BoundaryGeoJson = BuildBoundaryGeoJson(x.code, x.name, x.lat, x.lng, x.areaKm2);
                    provDirty = true;
                }
                if (string.IsNullOrWhiteSpace(pv.TaxAuthorityCode) || string.IsNullOrWhiteSpace(pv.DefaultZoneCode))
                {
                    pv.TaxAuthorityCode ??= x.taxCode;
                    pv.DefaultZoneCode ??= x.zoneCode;
                    provDirty = true;
                }
            }
        }
        if (provDirty) await db.SaveChangesAsync();

        // 2. Đảm bảo đủ ánh xạ 63 tỉnh cũ (kèm OldCode GSO chuẩn) → 34 tỉnh mới
        var existingOldList = await db.OldProvinces.IgnoreQueryFilters().ToListAsync();
        var existingOldKeys = existingOldList
            .Select(o => $"{o.NewProvinceId}::{o.OldName}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        bool oldDirty = false;
        foreach (var o in existingOldList)
        {
            if (string.IsNullOrWhiteSpace(o.OldCode) && OldGsoCodes.TryGetValue(o.OldName.Trim(), out var gso))
            {
                o.OldCode = gso;
                oldDirty = true;
            }
        }

        foreach (var p in provByCode.Values)
        {
            var names = string.IsNullOrWhiteSpace(p.MergedFrom)
                ? new[] { p.Name.Replace("TP. ", "").Replace("Thành phố ", "") }
                : p.MergedFrom.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var nm in names)
            {
                var key = $"{p.Id}::{nm}";
                if (existingOldKeys.Contains(key)) continue;
                OldGsoCodes.TryGetValue(nm, out var oldCode);
                db.OldProvinces.Add(new OldProvince { OldName = nm, OldCode = oldCode ?? "", NewProvinceId = p.Id });
                existingOldKeys.Add(key);
                oldDirty = true;
            }
        }
        if (oldDirty) await db.SaveChangesAsync();

        // 3. Đảm bảo các phường trọng điểm ban đầu + HubWards + ExtraWards (giữ nguyên tương thích test 20CK01, 79CB01, 01KH01)
        var existingWardCodes = (await db.Wards.IgnoreQueryFilters().Select(w => w.Code).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingWardNames = (await db.Wards.IgnoreQueryFilters().Select(w => new { w.ProvinceId, w.Name }).ToListAsync())
            .Select(w => $"{w.ProvinceId}::{w.Name}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        bool wardDirty = false;
        int wc = 1;
        foreach (var w in W)
        {
            var seq = wc++;
            if (!provByCode.TryGetValue(w.pcode, out var pv)) continue;
            var nameKey = $"{pv.Id}::{w.name}";
            if (existingWardNames.Contains(nameKey)) continue;

            var code = pv.Code + seq.ToString("D3");
            if (existingWardCodes.Contains(code))
                code = $"{pv.Code}A{seq:D2}";
            if (existingWardCodes.Contains(code)) continue;

            db.Wards.Add(new Ward
            {
                Code = code,
                Name = w.name,
                Kind = w.kind,
                ProvinceId = pv.Id,
                MergedFrom = w.merged,
                OldDistrict = w.oldDist,
                Latitude = w.lat,
                Longitude = w.lng,
                IsRemoteOda = w.kind == "Đặc khu",
                GeographyTier = w.kind == "Đặc khu" ? "Hải đảo" : "Đô thị"
            });
            existingWardCodes.Add(code);
            existingWardNames.Add(nameKey);
            wardDirty = true;
        }

        foreach (var hw in HubWards)
        {
            if (!provByCode.TryGetValue(hw.pcode, out var pv)) continue;
            var nameKey = $"{pv.Id}::{hw.name}";
            if (existingWardCodes.Contains(hw.code) || existingWardNames.Contains(nameKey)) continue;

            db.Wards.Add(new Ward
            {
                Code = hw.code,
                Name = hw.name,
                Kind = hw.kind,
                ProvinceId = pv.Id,
                MergedFrom = hw.merged,
                OldDistrict = hw.oldDist,
                Latitude = hw.lat,
                Longitude = hw.lng,
                IsRemoteOda = false,
                GeographyTier = hw.kind is "Cửa khẩu" or "Cảng biển" or "Kho trung chuyển" ? "Hạ tầng Hub" : "Đô thị"
            });
            existingWardCodes.Add(hw.code);
            existingWardNames.Add(nameKey);
            wardDirty = true;
        }

        foreach (var ew in ExtraWards)
        {
            if (!provByCode.TryGetValue(ew.pcode, out var pv)) continue;
            var nameKey = $"{pv.Id}::{ew.name}";
            if (existingWardCodes.Contains(ew.code) || existingWardNames.Contains(nameKey)) continue;

            db.Wards.Add(new Ward
            {
                Code = ew.code,
                Name = ew.name,
                Kind = ew.kind,
                ProvinceId = pv.Id,
                MergedFrom = ew.merged,
                OldDistrict = ew.oldDist,
                Latitude = ew.lat,
                Longitude = ew.lng,
                IsRemoteOda = ew.isOda,
                GeographyTier = ew.tier
            });
            existingWardCodes.Add(ew.code);
            existingWardNames.Add(nameKey);
            wardDirty = true;
        }
        if (wardDirty) await db.SaveChangesAsync();

        // 4. Seed BorderGatePorts
        var existingGates = (await db.BorderGatePorts.IgnoreQueryFilters().Select(g => g.Code).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool gateDirty = false;
        foreach (var g in Gates)
        {
            if (existingGates.Contains(g.code)) continue;
            db.BorderGatePorts.Add(new BorderGatePort
            {
                Code = g.code,
                CustomsCode = g.customs,
                Name = g.name,
                GateType = g.type,
                BorderCountry = g.country,
                ProvinceCode = g.pcode,
                AvgClearanceHours = g.avgH,
                CongestionDelayHours = g.delayH,
                ClearanceFeeVnd = g.fee,
                OperationalState = g.state,
                AlternativeGateCode = g.alt,
                IsActive = true
            });
            existingGates.Add(g.code);
            gateDirty = true;
        }
        if (gateDirty) await db.SaveChangesAsync();

        // 5. Seed FreightRateZones
        var existingZones = (await db.FreightRateZones.IgnoreQueryFilters().Select(z => z.ZoneCode).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool zoneDirty = false;
        foreach (var z in Zones)
        {
            if (existingZones.Contains(z.code)) continue;
            db.FreightRateZones.Add(new FreightRateZone
            {
                ZoneCode = z.code,
                Name = z.name,
                OriginRegion = z.originReg,
                DestTier = z.tier,
                VolumetricDivisor = z.dim,
                BaseRateVnd = z.baseFee,
                PerExtraKgVnd = z.extraKg,
                FuelSurchargePct = z.baf,
                OdaSurchargeVnd = z.oda,
                CodFeePct = z.cod,
                MinFeeVnd = z.minFee,
                IsActive = true
            });
            existingZones.Add(z.code);
            zoneDirty = true;
        }
        if (zoneDirty) await db.SaveChangesAsync();

        // 6. Seed LeadTimeMatrices
        var existingMatrix = (await db.LeadTimeMatrices.IgnoreQueryFilters()
            .Select(m => new { m.OriginProvinceCode, m.DestProvinceCode, m.ServiceLevel, m.BorderGateCode })
            .ToListAsync())
            .Select(m => $"{m.OriginProvinceCode}::{m.DestProvinceCode}::{m.ServiceLevel}::{m.BorderGateCode ?? ""}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool matrixDirty = false;
        foreach (var m in LeadTimes)
        {
            var key = $"{m.from}::{m.to}::{m.svc}::{m.gate ?? ""}";
            if (existingMatrix.Contains(key)) continue;
            db.LeadTimeMatrices.Add(new LeadTimeMatrix
            {
                OriginProvinceCode = m.from,
                DestProvinceCode = m.to,
                ServiceLevel = m.svc,
                BorderGateCode = m.gate,
                RoadDistanceKm = m.km,
                TerrainFactor = m.terrain,
                CutOffTime = m.cutoff,
                MinHours = m.minH,
                MaxHours = m.maxH,
                PromisedDays = m.days,
                SlaPenaltyPct = m.penalty,
                IsActive = true
            });
            existingMatrix.Add(key);
            matrixDirty = true;
        }
        if (matrixDirty) await db.SaveChangesAsync();

        // 7. Seed 24 Đại lý 3S/1S/ServiceCenter toàn quốc + Inquiry log (DealerLocator)
        var existingDealers = (await db.DealerLocations.IgnoreQueryFilters().Select(d => d.Code).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool dealerDirty = false;
        foreach (var d in Dealers)
        {
            if (existingDealers.Contains(d.code)) continue;
            db.DealerLocations.Add(new DealerLocation
            {
                Code = d.code,
                Name = d.name,
                DealerTier = d.tier,
                Brand = d.brand,
                ProvinceCode = d.pcode,
                ProvinceName = d.pname,
                DistrictOrWard = d.dist,
                Address = d.addr,
                Latitude = d.lat,
                Longitude = d.lng,
                Services = d.services,
                OperatingHours = d.hours,
                Hotline = d.hotline,
                Email = d.email,
                GeoFenceRadiusKm = d.radiusKm,
                FlagActive = true,
                CreatedAt = DateTime.UtcNow
            });
            existingDealers.Add(d.code);
            dealerDirty = true;
        }
        if (dealerDirty) await db.SaveChangesAsync();

        if (!await db.DealerInquiryLogs.IgnoreQueryFilters().AnyAsync())
        {
            var d1 = await db.DealerLocations.FirstOrDefaultAsync(x => x.Code == "DL-HN-01");
            var d2 = await db.DealerLocations.FirstOrDefaultAsync(x => x.Code == "DL-HCM-01");
            var d3 = await db.DealerLocations.FirstOrDefaultAsync(x => x.Code == "DL-DN-01");
            if (d1 != null && d2 != null && d3 != null)
            {
                db.DealerInquiryLogs.AddRange(
                    new DealerInquiryLog { RequestCode = "DLQ-2026-0001", DealerId = d1.Id, DealerCode = d1.Code, CustomerName = "Nguyễn Minh Hoàng", CustomerPhone = "0902667788", ProductOrVehicle = "Hyundai Santa Fe Hybrid 2026", ServiceType = "TestDrive", Latitude = 21.0285, Longitude = 105.8542, DistanceKm = 6.02, Status = "MATCHED", Note = "Lái thử cuối tuần Cầu Giấy", CreatedAt = DateTime.UtcNow.AddHours(-10) },
                    new DealerInquiryLog { RequestCode = "DLQ-2026-0002", DealerId = d2.Id, DealerCode = d2.Code, CustomerName = "Trần Thanh Tùng", CustomerPhone = "0913556677", ProductOrVehicle = "Hyundai IONIQ 5 EV", ServiceType = "Maintenance", Latitude = 10.7769, Longitude = 106.7009, DistanceKm = 6.73, Status = "CONTACTED", Note = "Bảo dưỡng định kỳ 20.000km + sạc nhanh", CreatedAt = DateTime.UtcNow.AddHours(-5) },
                    new DealerInquiryLog { RequestCode = "DLQ-2026-0003", DealerId = d3.Id, DealerCode = d3.Code, CustomerName = "Lê Thị Hồng Nhung", CustomerPhone = "0982334411", ProductOrVehicle = "Hyundai Creta Cao cấp", ServiceType = "SpareParts", Latitude = 16.0544, Longitude = 108.2022, DistanceKm = 0.98, Status = "COMPLETED", Note = "Thay lọc gió & kiểm tra lốp", CreatedAt = DateTime.UtcNow.AddHours(-2) }
                );
                await db.SaveChangesAsync();
            }
        }
    }

    private static async Task MigrateSchemaAsync(AppDbContext db)
    {
        if (db.Database.IsNpgsql())
            await MigratePostgresAsync(db);
        else if (db.Database.IsSqlite())
            await MigrateSqliteAsync(db);
    }

    public static async Task MigratePostgresAsync(AppDbContext db)
    {
        var sql = new[]
        {
            "CREATE SCHEMA IF NOT EXISTS minigeo",
            @"CREATE TABLE IF NOT EXISTS minigeo.""BorderGatePorts"" (
                ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                ""Code"" text NOT NULL,
                ""CustomsCode"" text NOT NULL DEFAULT '',
                ""Name"" text NOT NULL DEFAULT '',
                ""GateType"" text NOT NULL DEFAULT 'Biên giới bộ',
                ""BorderCountry"" text NOT NULL DEFAULT 'CN',
                ""ProvinceCode"" text NOT NULL DEFAULT '',
                ""AvgClearanceHours"" double precision NOT NULL DEFAULT 6.0,
                ""CongestionDelayHours"" double precision NOT NULL DEFAULT 0.0,
                ""ClearanceFeeVnd"" bigint NOT NULL DEFAULT 0,
                ""OperationalState"" text NOT NULL DEFAULT 'NormalOpen',
                ""AlternativeGateCode"" text NULL,
                ""IsActive"" boolean NOT NULL DEFAULT TRUE
            )",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_BorderGatePorts_Code\" ON minigeo.\"BorderGatePorts\" (\"Code\")",
            "CREATE INDEX IF NOT EXISTS \"IX_BorderGatePorts_ProvinceCode\" ON minigeo.\"BorderGatePorts\" (\"ProvinceCode\")",

            @"CREATE TABLE IF NOT EXISTS minigeo.""FreightRateZones"" (
                ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                ""ZoneCode"" text NOT NULL,
                ""Name"" text NOT NULL DEFAULT '',
                ""OriginRegion"" text NOT NULL DEFAULT 'Toàn quốc',
                ""DestTier"" text NOT NULL DEFAULT 'Nội miền',
                ""VolumetricDivisor"" integer NOT NULL DEFAULT 5000,
                ""BaseRateVnd"" bigint NOT NULL DEFAULT 0,
                ""PerExtraKgVnd"" bigint NOT NULL DEFAULT 0,
                ""FuelSurchargePct"" double precision NOT NULL DEFAULT 0.0,
                ""OdaSurchargeVnd"" bigint NOT NULL DEFAULT 0,
                ""CodFeePct"" double precision NOT NULL DEFAULT 0.0,
                ""MinFeeVnd"" bigint NOT NULL DEFAULT 0,
                ""IsActive"" boolean NOT NULL DEFAULT TRUE
            )",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_FreightRateZones_ZoneCode\" ON minigeo.\"FreightRateZones\" (\"ZoneCode\")",

            @"CREATE TABLE IF NOT EXISTS minigeo.""LeadTimeMatrices"" (
                ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                ""OriginProvinceCode"" text NOT NULL DEFAULT '',
                ""DestProvinceCode"" text NOT NULL DEFAULT '',
                ""ServiceLevel"" text NOT NULL DEFAULT 'Standard',
                ""BorderGateCode"" text NULL,
                ""RoadDistanceKm"" double precision NOT NULL DEFAULT 0.0,
                ""TerrainFactor"" double precision NOT NULL DEFAULT 1.0,
                ""CutOffTime"" text NOT NULL DEFAULT '16:30',
                ""MinHours"" double precision NOT NULL DEFAULT 0.0,
                ""MaxHours"" double precision NOT NULL DEFAULT 0.0,
                ""PromisedDays"" integer NOT NULL DEFAULT 2,
                ""SlaPenaltyPct"" double precision NOT NULL DEFAULT 5.0,
                ""IsActive"" boolean NOT NULL DEFAULT TRUE
            )",
            "CREATE INDEX IF NOT EXISTS \"IX_LeadTimeMatrices_OriginProvinceCode_DestProvinceCode_ServiceLevel\" ON minigeo.\"LeadTimeMatrices\" (\"OriginProvinceCode\", \"DestProvinceCode\", \"ServiceLevel\")",

            "ALTER TABLE minigeo.\"Provinces\" ADD COLUMN IF NOT EXISTS \"Latitude\" double precision NULL",
            "ALTER TABLE minigeo.\"Provinces\" ADD COLUMN IF NOT EXISTS \"Longitude\" double precision NULL",
            "ALTER TABLE minigeo.\"Provinces\" ADD COLUMN IF NOT EXISTS \"AreaKm2\" double precision NULL",
            "ALTER TABLE minigeo.\"Provinces\" ADD COLUMN IF NOT EXISTS \"Population\" bigint NULL",
            "ALTER TABLE minigeo.\"Provinces\" ADD COLUMN IF NOT EXISTS \"AdminCenter\" text NULL",
            "ALTER TABLE minigeo.\"Provinces\" ADD COLUMN IF NOT EXISTS \"BoundaryGeoJson\" text NULL",
            "ALTER TABLE minigeo.\"Provinces\" ADD COLUMN IF NOT EXISTS \"TaxAuthorityCode\" text NULL",
            "ALTER TABLE minigeo.\"Provinces\" ADD COLUMN IF NOT EXISTS \"DefaultZoneCode\" text NULL",

            "ALTER TABLE minigeo.\"Wards\" ADD COLUMN IF NOT EXISTS \"OldDistrict\" text NULL",
            "ALTER TABLE minigeo.\"Wards\" ADD COLUMN IF NOT EXISTS \"Latitude\" double precision NULL",
            "ALTER TABLE minigeo.\"Wards\" ADD COLUMN IF NOT EXISTS \"Longitude\" double precision NULL",
            "ALTER TABLE minigeo.\"Wards\" ADD COLUMN IF NOT EXISTS \"IsRemoteOda\" boolean NOT NULL DEFAULT FALSE",
            "ALTER TABLE minigeo.\"Wards\" ADD COLUMN IF NOT EXISTS \"GeographyTier\" text NULL",

            "ALTER TABLE minigeo.\"OldProvinces\" ADD COLUMN IF NOT EXISTS \"OldCode\" text NOT NULL DEFAULT ''",

            "ALTER TABLE minigeo.\"BorderGatePorts\" ADD COLUMN IF NOT EXISTS \"CustomsCode\" text NOT NULL DEFAULT ''",
            "ALTER TABLE minigeo.\"BorderGatePorts\" ADD COLUMN IF NOT EXISTS \"CongestionDelayHours\" double precision NOT NULL DEFAULT 0.0",
            "ALTER TABLE minigeo.\"BorderGatePorts\" ADD COLUMN IF NOT EXISTS \"ClearanceFeeVnd\" bigint NOT NULL DEFAULT 0",
            "ALTER TABLE minigeo.\"BorderGatePorts\" ADD COLUMN IF NOT EXISTS \"OperationalState\" text NOT NULL DEFAULT 'NormalOpen'",
            "ALTER TABLE minigeo.\"BorderGatePorts\" ADD COLUMN IF NOT EXISTS \"AlternativeGateCode\" text NULL",
            "ALTER TABLE minigeo.\"BorderGatePorts\" ADD COLUMN IF NOT EXISTS \"IsActive\" boolean NOT NULL DEFAULT TRUE",

            "ALTER TABLE minigeo.\"FreightRateZones\" ADD COLUMN IF NOT EXISTS \"OdaSurchargeVnd\" bigint NOT NULL DEFAULT 0",
            "ALTER TABLE minigeo.\"FreightRateZones\" ADD COLUMN IF NOT EXISTS \"CodFeePct\" double precision NOT NULL DEFAULT 0.0",
            "ALTER TABLE minigeo.\"FreightRateZones\" ADD COLUMN IF NOT EXISTS \"MinFeeVnd\" bigint NOT NULL DEFAULT 0",
            "ALTER TABLE minigeo.\"FreightRateZones\" ADD COLUMN IF NOT EXISTS \"IsActive\" boolean NOT NULL DEFAULT TRUE",

            "ALTER TABLE minigeo.\"LeadTimeMatrices\" ADD COLUMN IF NOT EXISTS \"BorderGateCode\" text NULL",
            "ALTER TABLE minigeo.\"LeadTimeMatrices\" ADD COLUMN IF NOT EXISTS \"TerrainFactor\" double precision NOT NULL DEFAULT 1.0",
            "ALTER TABLE minigeo.\"LeadTimeMatrices\" ADD COLUMN IF NOT EXISTS \"CutOffTime\" text NOT NULL DEFAULT '16:30'",
            "ALTER TABLE minigeo.\"LeadTimeMatrices\" ADD COLUMN IF NOT EXISTS \"SlaPenaltyPct\" double precision NOT NULL DEFAULT 5.0",
            "ALTER TABLE minigeo.\"LeadTimeMatrices\" ADD COLUMN IF NOT EXISTS \"IsActive\" boolean NOT NULL DEFAULT TRUE",

            @"CREATE TABLE IF NOT EXISTS minigeo.""DealerLocations"" (
                ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                ""Code"" text NOT NULL,
                ""Name"" text NOT NULL DEFAULT '',
                ""DealerTier"" text NOT NULL DEFAULT '3S',
                ""Brand"" text NOT NULL DEFAULT 'Hyundai',
                ""ProvinceCode"" text NOT NULL DEFAULT '',
                ""ProvinceName"" text NOT NULL DEFAULT '',
                ""DistrictOrWard"" text NOT NULL DEFAULT '',
                ""Address"" text NOT NULL DEFAULT '',
                ""Latitude"" double precision NOT NULL DEFAULT 0.0,
                ""Longitude"" double precision NOT NULL DEFAULT 0.0,
                ""Services"" text NOT NULL DEFAULT 'Sales, Service, SpareParts',
                ""OperatingHours"" text NOT NULL DEFAULT '08:00 - 18:00',
                ""Hotline"" text NOT NULL DEFAULT '',
                ""Email"" text NOT NULL DEFAULT '',
                ""GeoFenceRadiusKm"" double precision NOT NULL DEFAULT 15.0,
                ""FlagActive"" boolean NOT NULL DEFAULT TRUE,
                ""CreatedAt"" timestamp NOT NULL DEFAULT now()
            )",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_DealerLocations_Code\" ON minigeo.\"DealerLocations\" (\"Code\")",
            "CREATE INDEX IF NOT EXISTS \"IX_DealerLocations_ProvinceCode\" ON minigeo.\"DealerLocations\" (\"ProvinceCode\")",

            @"CREATE TABLE IF NOT EXISTS minigeo.""DealerInquiryLogs"" (
                ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                ""RequestCode"" text NOT NULL,
                ""DealerId"" integer NOT NULL,
                ""DealerCode"" text NOT NULL DEFAULT '',
                ""CustomerName"" text NOT NULL DEFAULT '',
                ""CustomerPhone"" text NOT NULL DEFAULT '',
                ""ProductOrVehicle"" text NOT NULL DEFAULT '',
                ""ServiceType"" text NOT NULL DEFAULT 'TestDrive',
                ""Latitude"" double precision NOT NULL DEFAULT 0.0,
                ""Longitude"" double precision NOT NULL DEFAULT 0.0,
                ""DistanceKm"" double precision NOT NULL DEFAULT 0.0,
                ""Status"" text NOT NULL DEFAULT 'MATCHED',
                ""Note"" text NULL,
                ""CreatedAt"" timestamp NOT NULL DEFAULT now()
            )",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_DealerInquiryLogs_RequestCode\" ON minigeo.\"DealerInquiryLogs\" (\"RequestCode\")",
            "CREATE INDEX IF NOT EXISTS \"IX_DealerInquiryLogs_DealerId\" ON minigeo.\"DealerInquiryLogs\" (\"DealerId\")"
        };
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
        foreach (var s in sql)
        {
            try
            {
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = s;
                await cmd.ExecuteNonQueryAsync();
            }
            catch (Exception ex) { Console.Error.WriteLine($"[MiniGeo MigratePostgres] {ex.Message}"); }
        }
    }

    private static async Task MigrateSqliteAsync(AppDbContext db)
    {
        var ddl = new[]
        {
            @"CREATE TABLE IF NOT EXISTS ""BorderGatePorts"" (
                ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_BorderGatePorts"" PRIMARY KEY AUTOINCREMENT,
                ""Code"" TEXT NOT NULL,
                ""CustomsCode"" TEXT NOT NULL DEFAULT '',
                ""Name"" TEXT NOT NULL DEFAULT '',
                ""GateType"" TEXT NOT NULL DEFAULT 'Biên giới bộ',
                ""BorderCountry"" TEXT NOT NULL DEFAULT 'CN',
                ""ProvinceCode"" TEXT NOT NULL DEFAULT '',
                ""AvgClearanceHours"" REAL NOT NULL DEFAULT 6.0,
                ""CongestionDelayHours"" REAL NOT NULL DEFAULT 0.0,
                ""ClearanceFeeVnd"" INTEGER NOT NULL DEFAULT 0,
                ""OperationalState"" TEXT NOT NULL DEFAULT 'NormalOpen',
                ""AlternativeGateCode"" TEXT NULL,
                ""IsActive"" INTEGER NOT NULL DEFAULT 1
            )",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_BorderGatePorts_Code\" ON \"BorderGatePorts\" (\"Code\")",
            "CREATE INDEX IF NOT EXISTS \"IX_BorderGatePorts_ProvinceCode\" ON \"BorderGatePorts\" (\"ProvinceCode\")",

            @"CREATE TABLE IF NOT EXISTS ""FreightRateZones"" (
                ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_FreightRateZones"" PRIMARY KEY AUTOINCREMENT,
                ""ZoneCode"" TEXT NOT NULL,
                ""Name"" TEXT NOT NULL DEFAULT '',
                ""OriginRegion"" TEXT NOT NULL DEFAULT 'Toàn quốc',
                ""DestTier"" TEXT NOT NULL DEFAULT 'Nội miền',
                ""VolumetricDivisor"" INTEGER NOT NULL DEFAULT 5000,
                ""BaseRateVnd"" INTEGER NOT NULL DEFAULT 0,
                ""PerExtraKgVnd"" INTEGER NOT NULL DEFAULT 0,
                ""FuelSurchargePct"" REAL NOT NULL DEFAULT 0.0,
                ""OdaSurchargeVnd"" INTEGER NOT NULL DEFAULT 0,
                ""CodFeePct"" REAL NOT NULL DEFAULT 0.0,
                ""MinFeeVnd"" INTEGER NOT NULL DEFAULT 0,
                ""IsActive"" INTEGER NOT NULL DEFAULT 1
            )",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_FreightRateZones_ZoneCode\" ON \"FreightRateZones\" (\"ZoneCode\")",

            @"CREATE TABLE IF NOT EXISTS ""LeadTimeMatrices"" (
                ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_LeadTimeMatrices"" PRIMARY KEY AUTOINCREMENT,
                ""OriginProvinceCode"" TEXT NOT NULL DEFAULT '',
                ""DestProvinceCode"" TEXT NOT NULL DEFAULT '',
                ""ServiceLevel"" TEXT NOT NULL DEFAULT 'Standard',
                ""BorderGateCode"" TEXT NULL,
                ""RoadDistanceKm"" REAL NOT NULL DEFAULT 0.0,
                ""TerrainFactor"" REAL NOT NULL DEFAULT 1.0,
                ""CutOffTime"" TEXT NOT NULL DEFAULT '16:30',
                ""MinHours"" REAL NOT NULL DEFAULT 0.0,
                ""MaxHours"" REAL NOT NULL DEFAULT 0.0,
                ""PromisedDays"" INTEGER NOT NULL DEFAULT 2,
                ""SlaPenaltyPct"" REAL NOT NULL DEFAULT 5.0,
                ""IsActive"" INTEGER NOT NULL DEFAULT 1
            )",
            "CREATE INDEX IF NOT EXISTS \"IX_LeadTimeMatrices_OriginProvinceCode_DestProvinceCode_ServiceLevel\" ON \"LeadTimeMatrices\" (\"OriginProvinceCode\", \"DestProvinceCode\", \"ServiceLevel\")",

            @"CREATE TABLE IF NOT EXISTS ""DealerLocations"" (
                ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_DealerLocations"" PRIMARY KEY AUTOINCREMENT,
                ""Code"" TEXT NOT NULL,
                ""Name"" TEXT NOT NULL DEFAULT '',
                ""DealerTier"" TEXT NOT NULL DEFAULT '3S',
                ""Brand"" TEXT NOT NULL DEFAULT 'Hyundai',
                ""ProvinceCode"" TEXT NOT NULL DEFAULT '',
                ""ProvinceName"" TEXT NOT NULL DEFAULT '',
                ""DistrictOrWard"" TEXT NOT NULL DEFAULT '',
                ""Address"" TEXT NOT NULL DEFAULT '',
                ""Latitude"" REAL NOT NULL DEFAULT 0.0,
                ""Longitude"" REAL NOT NULL DEFAULT 0.0,
                ""Services"" TEXT NOT NULL DEFAULT 'Sales, Service, SpareParts',
                ""OperatingHours"" TEXT NOT NULL DEFAULT '08:00 - 18:00',
                ""Hotline"" TEXT NOT NULL DEFAULT '',
                ""Email"" TEXT NOT NULL DEFAULT '',
                ""GeoFenceRadiusKm"" REAL NOT NULL DEFAULT 15.0,
                ""FlagActive"" INTEGER NOT NULL DEFAULT 1,
                ""CreatedAt"" TEXT NOT NULL DEFAULT ''
            )",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_DealerLocations_Code\" ON \"DealerLocations\" (\"Code\")",
            "CREATE INDEX IF NOT EXISTS \"IX_DealerLocations_ProvinceCode\" ON \"DealerLocations\" (\"ProvinceCode\")",

            @"CREATE TABLE IF NOT EXISTS ""DealerInquiryLogs"" (
                ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_DealerInquiryLogs"" PRIMARY KEY AUTOINCREMENT,
                ""RequestCode"" TEXT NOT NULL,
                ""DealerId"" INTEGER NOT NULL,
                ""DealerCode"" TEXT NOT NULL DEFAULT '',
                ""CustomerName"" TEXT NOT NULL DEFAULT '',
                ""CustomerPhone"" TEXT NOT NULL DEFAULT '',
                ""ProductOrVehicle"" TEXT NOT NULL DEFAULT '',
                ""ServiceType"" TEXT NOT NULL DEFAULT 'TestDrive',
                ""Latitude"" REAL NOT NULL DEFAULT 0.0,
                ""Longitude"" REAL NOT NULL DEFAULT 0.0,
                ""DistanceKm"" REAL NOT NULL DEFAULT 0.0,
                ""Status"" TEXT NOT NULL DEFAULT 'MATCHED',
                ""Note"" TEXT NULL,
                ""CreatedAt"" TEXT NOT NULL DEFAULT ''
            )",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_DealerInquiryLogs_RequestCode\" ON \"DealerInquiryLogs\" (\"RequestCode\")",
            "CREATE INDEX IF NOT EXISTS \"IX_DealerInquiryLogs_DealerId\" ON \"DealerInquiryLogs\" (\"DealerId\")"
        };
        foreach (var s in ddl)
            await db.Database.ExecuteSqlRawAsync(s);

        await AddSqliteColumnIfMissing(db, "Provinces", "Latitude", "REAL NULL");
        await AddSqliteColumnIfMissing(db, "Provinces", "Longitude", "REAL NULL");
        await AddSqliteColumnIfMissing(db, "Provinces", "AreaKm2", "REAL NULL");
        await AddSqliteColumnIfMissing(db, "Provinces", "Population", "INTEGER NULL");
        await AddSqliteColumnIfMissing(db, "Provinces", "AdminCenter", "TEXT NULL");
        await AddSqliteColumnIfMissing(db, "Provinces", "BoundaryGeoJson", "TEXT NULL");
        await AddSqliteColumnIfMissing(db, "Provinces", "TaxAuthorityCode", "TEXT NULL");
        await AddSqliteColumnIfMissing(db, "Provinces", "DefaultZoneCode", "TEXT NULL");
        await AddSqliteColumnIfMissing(db, "Wards", "OldDistrict", "TEXT NULL");
        await AddSqliteColumnIfMissing(db, "Wards", "Latitude", "REAL NULL");
        await AddSqliteColumnIfMissing(db, "Wards", "Longitude", "REAL NULL");
        await AddSqliteColumnIfMissing(db, "Wards", "IsRemoteOda", "INTEGER NOT NULL DEFAULT 0");
        await AddSqliteColumnIfMissing(db, "Wards", "GeographyTier", "TEXT NULL");
        await AddSqliteColumnIfMissing(db, "OldProvinces", "OldCode", "TEXT NOT NULL DEFAULT ''");
        await AddSqliteColumnIfMissing(db, "BorderGatePorts", "CongestionDelayHours", "REAL NOT NULL DEFAULT 0.0");
        await AddSqliteColumnIfMissing(db, "BorderGatePorts", "ClearanceFeeVnd", "INTEGER NOT NULL DEFAULT 0");
        await AddSqliteColumnIfMissing(db, "BorderGatePorts", "OperationalState", "TEXT NOT NULL DEFAULT 'NormalOpen'");
        await AddSqliteColumnIfMissing(db, "BorderGatePorts", "AlternativeGateCode", "TEXT NULL");
        await AddSqliteColumnIfMissing(db, "BorderGatePorts", "IsActive", "INTEGER NOT NULL DEFAULT 1");
        await AddSqliteColumnIfMissing(db, "FreightRateZones", "OdaSurchargeVnd", "INTEGER NOT NULL DEFAULT 0");
        await AddSqliteColumnIfMissing(db, "FreightRateZones", "CodFeePct", "REAL NOT NULL DEFAULT 0.0");
        await AddSqliteColumnIfMissing(db, "FreightRateZones", "MinFeeVnd", "INTEGER NOT NULL DEFAULT 0");
        await AddSqliteColumnIfMissing(db, "FreightRateZones", "IsActive", "INTEGER NOT NULL DEFAULT 1");
        await AddSqliteColumnIfMissing(db, "LeadTimeMatrices", "BorderGateCode", "TEXT NULL");
        await AddSqliteColumnIfMissing(db, "LeadTimeMatrices", "TerrainFactor", "REAL NOT NULL DEFAULT 1.0");
        await AddSqliteColumnIfMissing(db, "LeadTimeMatrices", "CutOffTime", "TEXT NOT NULL DEFAULT '16:30'");
        await AddSqliteColumnIfMissing(db, "LeadTimeMatrices", "SlaPenaltyPct", "REAL NOT NULL DEFAULT 5.0");
        await AddSqliteColumnIfMissing(db, "LeadTimeMatrices", "IsActive", "INTEGER NOT NULL DEFAULT 1");
    }

    private static bool IsSafeIdent(string s) => !string.IsNullOrEmpty(s) && System.Text.RegularExpressions.Regex.IsMatch(s, "^[A-Za-z0-9_]+$");

    private static async Task AddSqliteColumnIfMissing(AppDbContext db, string table, string col, string def)
    {
        if (!IsSafeIdent(table) || !IsSafeIdent(col)) throw new ArgumentException("Invalid SQLite identifier.");
        if (string.IsNullOrWhiteSpace(def) || def.Contains(';') || def.Contains("--") || def.Contains("/*"))
            throw new ArgumentException("Invalid SQLite column definition.");
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = string.Concat("PRAGMA table_info(\"", table, "\");");
        var exists = false;
        using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                if (string.Equals(reader.GetString(1), col, StringComparison.OrdinalIgnoreCase))
                {
                    exists = true;
                    break;
                }
            }
        }
        if (!exists)
        {
            var alterSql = string.Concat("ALTER TABLE \"", table, "\" ADD COLUMN \"", col, "\" ", def, ";");
#pragma warning disable EF1002
            await db.Database.ExecuteSqlRawAsync(alterSql);
#pragma warning restore EF1002
        }
    }
}
