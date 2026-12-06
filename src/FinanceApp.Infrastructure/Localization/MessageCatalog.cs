using FinanceApp.Application.Abstractions;

namespace FinanceApp.Infrastructure.Localization;

/// <summary>
/// English/Arabic API messages keyed by the stable error codes of Domain.ErrorCodes.
/// Keeping the code and the text separate lets the Flutter client translate locally when it prefers to.
/// </summary>
public sealed class MessageCatalog : IMessageLocalizer
{
    private static readonly Dictionary<string, (string En, string Ar)> Messages = new(StringComparer.Ordinal)
    {
        ["VALIDATION_FAILED"] = ("One or more validation errors occurred.", "حدث خطأ في أحد الحقول المدخلة."),
        ["INVALID_CREDENTIALS"] = ("The workspace code, email or password is incorrect.", "رمز مساحة العمل أو البريد الإلكتروني أو كلمة المرور غير صحيحة."),
        ["USER_PENDING_APPROVAL"] = ("Your account is waiting for administrator approval.", "حسابك في انتظار موافقة المدير."),
        ["USER_REJECTED"] = ("Your access request was rejected.", "تم رفض طلب الانضمام الخاص بك."),
        ["USER_DISABLED"] = ("This account has been disabled.", "تم تعطيل هذا الحساب."),
        ["ACCOUNT_LOCKED"] = ("Too many failed attempts. Try again in {0} minutes.", "محاولات فاشلة كثيرة. أعد المحاولة بعد {0} دقيقة."),
        ["EMAIL_ALREADY_USED"] = ("This email is already registered in the workspace.", "هذا البريد الإلكتروني مسجل بالفعل في مساحة العمل."),
        ["WORKSPACE_NOT_FOUND"] = ("No workspace matches this code.", "لا توجد مساحة عمل بهذا الرمز."),
        ["WORKSPACE_CODE_TAKEN"] = ("This workspace code is already used.", "رمز مساحة العمل مستخدم بالفعل."),
        ["NOT_FOUND"] = ("The requested resource was not found.", "العنصر المطلوب غير موجود."),
        ["FORBIDDEN"] = ("You do not have permission to perform this action.", "ليس لديك صلاحية لتنفيذ هذا الإجراء."),
        ["UNAUTHORIZED"] = ("You must sign in first.", "يجب تسجيل الدخول أولا."),
        ["STOCK_INSUFFICIENT"] = ("Not enough stock for {0} ({1}). Available: {2}", "لا يوجد مخزون كاف للصنف {0} ({1}). المتاح: {2}"),
        ["STOCK_CODE_DUPLICATE"] = ("This item code is already used.", "كود الصنف مستخدم بالفعل."),
        ["STOCK_BARCODE_DUPLICATE"] = ("This barcode is already used by another item.", "هذا الباركود مستخدم لصنف آخر."),
        ["BARCODE_NOT_FOUND"] = ("No item has this barcode.", "لا يوجد صنف بهذا الباركود."),
        ["WALK_IN_MUST_PAY_IN_FULL"] = ("A cash customer sale must be paid in full. Choose a client to sell on credit.", "بيع العميل النقدي يجب أن يدفع بالكامل. اختر عميلا للبيع الآجل."),
        ["CLIENT_PHONE_DUPLICATE"] = ("A client with this phone number already exists.", "يوجد عميل بنفس رقم الهاتف بالفعل."),
        ["DISCOUNT_EXCEEDS_SUBTOTAL"] = ("The discount cannot exceed the subtotal.", "لا يمكن أن يتجاوز الخصم الإجمالي الفرعي."),
        ["INVALID_INSTALLMENT_PLAN"] = ("The installment plan is not valid.", "خطة التقسيط غير صحيحة."),
        ["DOCUMENT_ALREADY_VOIDED"] = ("This document is already voided.", "تم إلغاء هذا المستند بالفعل."),
        ["CONCURRENCY_CONFLICT"] = ("Another change was saved first. Please retry.", "تم حفظ تغيير آخر أولا. أعد المحاولة."),
        ["HOST_CANNOT_BE_DISABLED"] = ("The workspace host cannot be disabled.", "لا يمكن تعطيل منشئ مساحة العمل."),
        ["INVALID_REFERENCE"] = ("A referenced value is not valid.", "هناك قيمة مرجعية غير صحيحة."),
        ["UNEXPECTED_ERROR"] = ("An unexpected error occurred.", "حدث خطأ غير متوقع."),
        ["FIELD_REQUIRED"] = ("This field is required.", "هذا الحقل مطلوب."),
        ["FIELD_LENGTH"] = ("This field must be between {0} and {1} characters.", "يجب أن يتراوح طول هذا الحقل بين {0} و{1} حرفا."),
        ["PASSWORD_TOO_SHORT"] = ("The password must be at least {0} characters.", "يجب أن تكون كلمة المرور {0} أحرف على الأقل."),
        ["INVALID_ROLE"] = ("Choose a valid role.", "اختر صلاحية صحيحة."),
        ["USER_NOT_PENDING"] = ("This user is not waiting for approval.", "هذا المستخدم ليس في انتظار الموافقة."),
        ["INVALID_TOKEN"] = ("Your session has expired. Please sign in again.", "انتهت صلاحية جلستك. سجل الدخول مرة أخرى."),
        ["STOCK_IN_LINES_REQUIRED"] = ("Add at least one item line.", "أضف سطر صنف واحد على الأقل."),
        ["QUANTITY_POSITIVE"] = ("The quantity must be greater than zero.", "يجب أن تكون الكمية أكبر من صفر."),
        ["VALUE_NOT_NEGATIVE"] = ("The value cannot be negative.", "لا يمكن أن تكون القيمة سالبة."),
        ["STOCK_ITEM_ARCHIVED"] = ("This item is archived and cannot be used.", "هذا الصنف مؤرشف ولا يمكن استخدامه."),
        ["PHONE_INVALID"] = ("The customer number must be 11 digits starting with 01.", "رقم العميل يجب أن يكون 11 رقما ويبدأ بـ 01."),
        ["CUSTOMER_REQUIRED"] = ("Enter the customer's mobile number before paying.", "أدخل رقم موبايل العميل قبل الدفع."),
        ["SHIFT_NOT_OPEN"] = ("Open your shift before selling.", "افتح الوردية قبل البيع."),
        ["SALE_LINES_REQUIRED"] = ("Add at least one item line.", "أضف سطر صنف واحد على الأقل."),
        ["AMOUNT_POSITIVE"] = ("The amount must be greater than zero.", "يجب أن يكون المبلغ أكبر من صفر."),
        ["REASON_REQUIRED"] = ("A reason is required for an adjustment.", "السبب مطلوب للتسوية."),
        ["INVALID_ADJUSTMENT_TYPE"] = ("Choose debit or credit.", "اختر مدين أو دائن."),
        ["INVALID_INSTALLMENT_PLAN"] = ("The payment plan is not valid. Choose a due date or the number of installments.", "خطة السداد غير صحيحة. اختر تاريخ استحقاق أو عدد الأقساط."),
        ["INVALID_LANGUAGE"] = ("The language must be English or Arabic.", "يجب أن تكون اللغة الإنجليزية أو العربية."),
        ["INVALID_THEME"] = ("The theme must be light or dark.", "يجب أن يكون المظهر فاتحا أو داكنا."),
        ["EXPORT_FORMAT_UNSUPPORTED"] = ("Only CSV is produced by the API; PDF and XLSX are exported by the desktop client.", "الواجهة تصدر CSV فقط، أما PDF وExcel فيتم تصديرهما من التطبيق."),
        ["RATE_LIMITED"] = ("Too many attempts. Wait a minute and try again.", "محاولات كثيرة. انتظر دقيقة ثم أعد المحاولة."),
    };

    public string Get(string code, string? language)
    {
        var lang = string.Equals(language, "ar", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        if (!Messages.TryGetValue(code, out var pair))
        {
            return code;
        }

        return lang == 1 ? pair.Ar : pair.En;
    }

    public string Get(string code, string? language, params object?[] arguments)
    {
        var template = Get(code, language);
        if (arguments.Length == 0)
        {
            return template;
        }

        try
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, template, arguments);
        }
        catch (FormatException)
        {
            return template;
        }
    }
}
