namespace Pharos.Infrastructure.Pitches;

public sealed record Point(string Title, string Text);
public sealed record Change(string Before, string After);

/// <summary>Everything the pitch writer must know about one project in one language. The AI builds on it; without AI it is used as written.</summary>
public sealed record PitchPlaybook(
    string Sender,
    string Buyer,
    string Product,
    string Never,
    string Opening,
    string Value,
    string CallToAction,
    IReadOnlyList<Point> Pains,
    IReadOnlyList<Change> Changes,
    IReadOnlyList<Point> Steps)
{
    public static PitchPlaybook For(string slug, bool english) => (slug.ToLowerInvariant(), english) switch
    {
        ("denttag", false) => DentTagAr,
        ("denttag", true) => DentTagEn,
        ("supermalaab", false) => SuperMalaabAr,
        ("supermalaab", true) => SuperMalaabEn,
        ("yallabroker", false) => YallaBrokerAr,
        ("yallabroker", true) => YallaBrokerEn,
        (_, true) => PharosEn,
        _ => PharosAr
    };

    private static readonly PitchPlaybook PharosAr = new(
        "فريق PHAROSLINE",
        "صاحب الشركة أو المدير المسؤول عن المبيعات والتشغيل",
        "وكالة بتبني مواقع وتطبيقات وأنظمة ERP وCRM وأتمتة بالذكاء الاصطناعي للشركات في مصر",
        "ما تعرضش كل خدماتنا مرة واحدة. اختار الخدمة الأقرب لمشكلة العميل بس.",
        "غالباً جزء من عملائكم بيسأل ومايلاقيش رد سريع، فيروح لغيركم.",
        "بنبني نظام واحد يرد على العميل ويسجل طلبه ويوصله للشخص الصح، من غير شغل يدوي.",
        "ينفع نتكلم 10 دقائق ونوريكم شكل النظام على شغلكم؟",
        [new("العميل بيسأل ومايلاقيش رد", "الرسائل بتيجي في أوقات مختلفة، والتأخير في الرد بيضيّع البيعة."),
         new("البيانات متفرقة", "شيتات إكسل ورسائل واتساب ودفاتر، ومفيش مكان واحد يوريك الصورة كاملة."),
         new("شغل متكرر كل يوم", "فريقك بيعيد نفس الخطوات بإيده بدل ما يركز في البيع والخدمة.")],
        [new("الرد حسب مين فاضي", "رد فوري وتسجيل تلقائي لكل طلب"),
         new("شيتات متفرقة لكل قسم", "لوحة واحدة للمبيعات والطلبات والفواتير"),
         new("متابعة بالذاكرة", "تنبيه بكل عميل محتاج متابعة")],
        [new("مكالمة قصيرة", "نفهم طريقة شغلكم والمشكلة الأهم."),
         new("تصور واضح", "نبعت لكم شكل الحل وخطواته ومدته وسعره."),
         new("تنفيذ على مراحل", "تستلموا وتجربوا كل جزء قبل اللي بعده."),
         new("تشغيل ومتابعة", "ندرب الفريق ونفضل معاكم بعد التسليم.")]);

    private static readonly PitchPlaybook PharosEn = new(
        "The PHAROSLINE team",
        "the owner or the manager responsible for sales and operations",
        "an agency that builds websites, apps, ERP/CRM systems and AI automation for companies in Egypt",
        "Do not list every service. Pick the one closest to the customer's problem.",
        "Some of your customers probably ask a question, wait too long for a reply, and go elsewhere.",
        "We build one system that answers the customer, records the request and sends it to the right person, without manual work.",
        "Could we take 10 minutes to show you how it would look for your business?",
        [new("Customers wait for a reply", "Messages arrive at all hours, and a slow answer loses the sale."),
         new("Data in many places", "Spreadsheets, WhatsApp chats and notebooks, with no single view."),
         new("The same work every day", "Your team repeats manual steps instead of selling and serving.")],
        [new("Replies depend on who is free", "An instant answer, and every request recorded"),
         new("A spreadsheet per department", "One dashboard for sales, orders and invoices"),
         new("Follow-up from memory", "A reminder for every customer who needs one")],
        [new("A short call", "We learn how you work and what hurts most."),
         new("A clear proposal", "You get the solution, the steps, the time and the price."),
         new("Delivery in stages", "You receive and try each part before the next."),
         new("Launch and support", "We train the team and stay with you.")]);

    private static readonly PitchPlaybook SuperMalaabAr = new(
        "فريق سوبر ملعب",
        "صاحب الملعب أو مدير الحجوزات",
        "تطبيق حجز ملاعب كورة وبادل وتنظيم بطولات، مع لوحة لصاحب الملعب",
        "ما تعرضش تصميم مواقع أو برمجة. العرض هو انضمام الملعب للتطبيق بس.",
        "أكيد عندكم ساعات بتتملي كل يوم، وساعات تانية الملعب بيفضل فيها فاضي.",
        "سوبر ملعب بيعرض ساعاتكم الفاضية للاعيبة ويخليهم يحجزوا من الموبايل، وجدول الحجز بيتحدث لوحده فمايحصلش تضارب.",
        "ينفع مكالمة 10 دقائق نضيف فيها ملعبكم ونظبط المواعيد؟",
        [new("ساعات فاضية كل يوم", "فترات الضهر ونص الأسبوع بتعدي من غير حجز ومن غير حد يسوّق لها."),
         new("الحجز على الواتساب", "رسايل ومكالمات طول اليوم، ومواعيد ممكن تتضارب أو تتلغي في آخر لحظة."),
         new("تنظيم البطولات متعب", "تسجيل الفرق وجدول الماتشات والنتايج كله بيتعمل بالإيد.")],
        [new("تليفون بيرن طول اليوم", "اللاعب يشوف المتاح ويحجز من الموبايل"),
         new("دفتر أو شيت للمواعيد", "جدول واحد بيتحدث لحظياً من غير تضارب"),
         new("بطولة بتتنظم بالورقة والقلم", "تسجيل الفرق والجدول والنتايج من التطبيق")],
        [new("ابعتوا بيانات الملعب", "الصور والعنوان وأسعار كل فترة."),
         new("نجهز صفحتكم", "نضيف الملعب ومواعيده ونراجعها معاكم."),
         new("جربوا اللوحة", "نوريكم إزاي تقفلوا موعد أو تضيفوا حجز ثابت."),
         new("استقبلوا الحجوزات", "الملعب يظهر للاعيبة وتبدأ الحجوزات توصلكم.")]);

    private static readonly PitchPlaybook SuperMalaabEn = new(
        "The SuperMalaab team",
        "the venue owner or bookings manager",
        "a booking app for football and padel venues, with a dashboard for the owner and tournament tools",
        "Never offer websites or software projects. The only offer is listing the venue on the app.",
        "Some of your hours fill up every day, while others leave the court empty.",
        "SuperMalaab shows your free hours to players, lets them book from their phone, and keeps one live schedule so bookings never clash.",
        "Could we take 10 minutes to add your venue and set up its hours?",
        [new("Empty hours every day", "Midday and midweek slots pass with nobody promoting them."),
         new("Bookings over WhatsApp", "Calls and messages all day, with clashes and late cancellations."),
         new("Tournaments take effort", "Teams, fixtures and results are all handled by hand.")],
        [new("A phone that never stops", "Players see free slots and book themselves"),
         new("A notebook or a spreadsheet", "One live schedule with no clashes"),
         new("Tournaments on paper", "Teams, fixtures and results in the app")],
        [new("Send the venue details", "Photos, address and prices for each period."),
         new("We set up your page", "We add the hours and review them with you."),
         new("Try the dashboard", "See how to block a slot or add a fixed booking."),
         new("Receive bookings", "Players find the venue and start booking.")]);

    private static readonly PitchPlaybook DentTagAr = new(
        "فريق DentTag",
        "صاحب معمل الأسنان أو مديره",
        "نظام لإدارة معامل الأسنان: الحالات والفنيين وحسابات الدكاترة والخامات",
        "ده لمعامل الأسنان بس، مش للعيادات. ما تعرضش تصميم مواقع.",
        "لما دكتور يتصل يسأل على حالته، بتاخدوا وقت قد إيه علشان تعرفوا هي فين وعند مين؟",
        "DentTag بيسجل كل حالة من الاستلام للتسليم، ويوريك هي عند أنهي فني، ويطلّع كشف حساب كل دكتور جاهز.",
        "ينفع نوريكم النظام على حالة حقيقية من عندكم في 10 دقائق؟",
        [new("الحالة ضايعة بين الرسايل", "اللون والمقاس وميعاد التسليم متوزعين بين الواتساب والورق."),
         new("مين شغال على إيه؟", "علشان تعرف الحالة فين لازم تلف على الفنيين وتسأل."),
         new("حسابات الدكاترة", "آخر كل شهر وقت طويل في تجميع الكشوف ومراجعة المتأخرات.")],
        [new("ورقة مع كل حالة", "كل بيانات الحالة في مكان واحد"),
         new("تسأل الفنيين واحد واحد", "تشوف كل حالة في أنهي مرحلة من شاشتك"),
         new("كشوف حساب بالإيد", "كشف كل دكتور جاهز وقت ما تطلبه")],
        [new("تجربة قصيرة", "نوريكم النظام على حالة من شغلكم."),
         new("تجهيز الحساب", "نضيف الدكاترة والفنيين والأسعار."),
         new("تدريب الفريق", "كل فني يعرف يسجل مرحلته."),
         new("شغل يومي", "تبدأوا بالحالات الجديدة وإحنا متابعين معاكم.")]);

    private static readonly PitchPlaybook DentTagEn = new(
        "The DentTag team",
        "the dental lab owner or manager",
        "a system for running dental labs: cases, technicians, doctor accounts and materials",
        "For dental labs only, never clinics. Never offer websites.",
        "When a doctor calls about a case, how long does it take to find out where it is?",
        "DentTag records every case from intake to delivery, shows which technician has it, and keeps each doctor's statement ready.",
        "Could we show you the system on one of your real cases in 10 minutes?",
        [new("Case details get lost", "Shade, size and due date are split between WhatsApp and paper."),
         new("Who is working on what?", "To find a case you have to walk around and ask."),
         new("Doctor accounts", "Every month-end takes hours of collecting and checking statements.")],
        [new("A paper slip with each case", "All case details in one place"),
         new("Asking technicians one by one", "See the stage of every case on your screen"),
         new("Statements by hand", "Each doctor's statement ready when you need it")],
        [new("A short demo", "We show the system on a case from your lab."),
         new("Account setup", "We add your doctors, technicians and prices."),
         new("Team training", "Each technician learns to record a stage."),
         new("Daily work", "You start with new cases while we follow up.")]);

    private static readonly PitchPlaybook YallaBrokerAr = new(
        "فريق يلا بروكر",
        "رئيس قطاع المبيعات أو المدير التجاري في شركة التطوير العقاري",
        "منصة بتجمع المطورين وشركات التسويق العقاري: الوحدات والأسعار والعملاء والعمولات في مكان واحد، ومساعد ذكي بيرد على البروكرز",
        "الكلام لشركات التطوير العقاري بس، مش لشركات التسويق. ما تقولش إن عندنا عدد عملاء أو مبيعات. ما تعرضش تصميم مواقع.",
        "لما بتغيّروا سعر وحدة، كام بروكر بيفضل يبيع بالشيت القديم؟",
        "يلا بروكر بيخلي كل شركات التسويق تشوف وحداتكم وأسعاركم بعد آخر تحديث، ومساعد ذكي باسم شركتكم يرد على أسئلة البروكرز. والمنصة مابتاخدش أي نسبة من البيع.",
        "ينفع نوريكم المنصة على مشروع واحد من مشروعاتكم في 15 دقيقة؟",
        [new("أسعار قديمة في السوق", "السعر بيتغير الصبح، والبروكر لسه ماسك شيت من أسبوعين."),
         new("نفس السؤال كل يوم", "المتاح والمقدم والتقسيط، وفريقكم بيرد على كل جروب واتساب لوحده."),
         new("مين سجّل العميل الأول؟", "بيانات العميل بتضيع وسط الرسايل وبيحصل خلاف على العمولة.")],
        [new("شيت إكسل على جروبات الواتساب", "تحديث واحد يوصل لكل شركات التسويق"),
         new("فريقكم بيرد على كل بروكر", "مساعد ذكي بيرد من بيانات مشروعاتكم"),
         new("خلاف على مين جاب العميل", "كل عميل متسجل بوقت ثابت مايتغيرش")],
        [new("عرض على مشروع واحد", "نوريكم المنصة على مشروع من اختياركم."),
         new("تسجيل الشركة", "ترفعوا أوراق الشركة ونراجعها."),
         new("رفع الوحدات", "ترفعوا شيت الإكسل بتاعكم زي ما هو وتراجعوا قبل النشر."),
         new("دعوة شركات التسويق", "تختاروا مين يشوف إيه، وتبدأوا تستقبلوا العملاء.")]);

    private static readonly PitchPlaybook YallaBrokerEn = new(
        "The YallaBroker team",
        "the head of sales or commercial director at a real estate developer",
        "a platform that connects developers with brokerage companies: units, prices, leads and commissions in one place, with an AI assistant that answers brokers",
        "Write to real estate developers only, never to brokerages. Never claim customer counts or sales. Never offer websites.",
        "When you change a unit price, how many brokers keep selling from the old sheet?",
        "YallaBroker shows every brokerage your units and prices as of the last update, and an AI assistant under your name answers brokers. The platform takes no share of any sale.",
        "Could we show you the platform on one of your projects in 15 minutes?",
        [new("Old prices in the market", "The price changes in the morning, but the broker still has a two-week-old sheet."),
         new("The same question every day", "Availability, down payment, instalments: your team answers each WhatsApp group alone."),
         new("Who registered the client first?", "Client details get lost in chats and end in a commission dispute.")],
        [new("A spreadsheet in WhatsApp groups", "One update that reaches every brokerage"),
         new("Your team answers every broker", "An AI assistant answers from your project data"),
         new("Disputes over who brought the client", "Every client registered with a fixed time")],
        [new("A demo on one project", "We show the platform on a project you choose."),
         new("Company registration", "You upload the company papers and we review them."),
         new("Upload the units", "Use your own Excel sheet as it is, and review before publishing."),
         new("Invite brokerages", "You decide who sees what, and start receiving clients.")]);
}
