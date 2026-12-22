using System.Globalization;
using FinanceTracker.Domain.Places;

namespace FinanceTracker.Tests.Unit.Domain.Places;

[Category("Domain")]
public class PlaceNamesTests
{
    [Test]
    [Arguments("CORNER SHOP", "Corner Shop")]
    [Arguments("Corner Shop", "Corner Shop")]
    [Arguments("corner shop", "corner shop")]
    [Arguments("  CORNER   SHOP  ", "Corner Shop")]
    public async Task Name_PlainName_IsKept(string description, string expected)
    {
        // Act
        string name = NameInEnglish(description);

        // Assert
        await Assert.That(name).IsEqualTo(expected);
    }

    [Test]
    [Arguments("CARD PAYMENT TO CORNER SHOP", "Corner Shop")]
    [Arguments("DEBIT CARD PAYMENT TO CORNER SHOP", "Corner Shop")]
    [Arguments("CARD PAYMENT CORNER SHOP", "Corner Shop")]
    [Arguments("CONTACTLESS PAYMENT CORNER SHOP", "Corner Shop")]
    [Arguments("CONTACTLESS CORNER SHOP", "Corner Shop")]
    [Arguments("POS CORNER SHOP", "Corner Shop")]
    [Arguments("VIS CORNER SHOP", "Corner Shop")]
    [Arguments("CD 1234 CORNER SHOP", "Corner Shop")]
    [Arguments("DD SAMPLE ENERGY", "Sample Energy")]
    [Arguments("BILL PAYMENT TO SAMPLE WATER", "Sample Water")]
    [Arguments("card payment to Corner Shop", "Corner Shop")]
    public async Task Name_HowItWasPaid_IsTakenOff(string description, string expected)
    {
        // Act
        string name = NameInEnglish(description);

        // Assert
        await Assert.That(name).IsEqualTo(expected);
    }

    [Test]
    [Arguments("CARD FACTORY", "Card Factory")]
    [Arguments("POS", "Pos")]
    [Arguments("CARD PAYMENT", "Card Payment")]
    public async Task Name_PaymentWordsThatAreTheName_AreKept(string description, string expected)
    {
        // Act
        string name = NameInEnglish(description);

        // Assert
        await Assert.That(name).IsEqualTo(expected);
    }

    [Test]
    [Arguments("CORNER SHOP ON 05 DEC", "Corner Shop")]
    [Arguments("CORNER SHOP ON 05 DEC 2026", "Corner Shop")]
    [Arguments("CORNER SHOP 05DEC", "Corner Shop")]
    [Arguments("CORNER SHOP 05/12/26", "Corner Shop")]
    [Arguments("CORNER SHOP 2026-12-05", "Corner Shop")]
    [Arguments("CORNER SHOP 05.12 14:32", "Corner Shop")]
    [Arguments("CORNER SHOP DEC 05", "Corner Shop")]
    [Arguments("CARD PAYMENT TO CORNER SHOP ON 05 DECEMBER", "Corner Shop")]
    public async Task Name_Dates_AreTakenOff(string description, string expected)
    {
        // Act
        string name = NameInEnglish(description);

        // Assert
        await Assert.That(name).IsEqualTo(expected);
    }

    [Test]
    [Arguments("MAY FAIR CAFE", "May Fair Cafe")]
    [Arguments("ON THE GO DELI", "On The Go Deli")]
    [Arguments("CAFE ON MAIN", "Cafe On Main")]
    public async Task Name_MonthOrOnWithoutADate_IsKept(string description, string expected)
    {
        // Act
        string name = NameInEnglish(description);

        // Assert
        await Assert.That(name).IsEqualTo(expected);
    }

    [Test]
    [Arguments("CORNER SHOP ****1234", "Corner Shop")]
    [Arguments("CORNER SHOP XXXX1234", "Corner Shop")]
    [Arguments("CORNER SHOP CARD 1234", "Corner Shop Card")]
    [Arguments("GROCER STORES 3456", "Grocer Stores")]
    [Arguments("GROCER STORES #3456", "Grocer Stores")]
    [Arguments("PETROL STATION 0042 SOMETOWN", "Petrol Station Sometown")]
    public async Task Name_CardAndStoreNumbers_AreTakenOff(string description, string expected)
    {
        // Act
        string name = NameInEnglish(description);

        // Assert
        await Assert.That(name).IsEqualTo(expected);
    }

    [Test]
    [Arguments("ACME LTD REF INVOICE", "Acme Ltd")]
    [Arguments("ACME LTD REF: ABCDEF", "Acme Ltd")]
    [Arguments("ACME LTD REFERENCE ABCDEF", "Acme Ltd")]
    [Arguments("ACME LTD AB12CD34", "Acme Ltd")]
    [Arguments("REF ACME LTD", "Ref Acme Ltd")]
    public async Task Name_References_AreTakenOff(string description, string expected)
    {
        // Act
        string name = NameInEnglish(description);

        // Assert
        await Assert.That(name).IsEqualTo(expected);
    }

    [Test]
    [Arguments("CORNER SHOP SOMETOWN GB", "Corner Shop Sometown")]
    [Arguments("CORNER SHOP SOMETOWN GBR", "Corner Shop Sometown")]
    [Arguments("CORNER SHOP GBP", "Corner Shop")]
    [Arguments("CORNER SHOP VIA APPLE PAY", "Corner Shop")]
    [Arguments("CORNER SHOP GOOGLE PAY", "Corner Shop")]
    [Arguments("CORNER SHOP SOMETOWN GB APPLE PAY", "Corner Shop Sometown")]
    [Arguments("GB", "Gb")]
    public async Task Name_CountryCurrencyAndWallet_AreTakenOff(string description, string expected)
    {
        // Act
        string name = NameInEnglish(description);

        // Assert
        await Assert.That(name).IsEqualTo(expected);
    }

    [Test]
    [Arguments("SQ *CORNER CAFE", "Corner Cafe")]
    [Arguments("SQ*CORNER CAFE", "Corner Cafe")]
    [Arguments("SUMUP *CORNER CAFE", "Corner Cafe")]
    [Arguments("ZETTLE_*CORNER CAFE", "Corner Cafe")]
    [Arguments("PAYPAL *GAME STORE", "Game Store")]
    [Arguments("ONLINE SHOP*AB1CD2EF", "Online Shop")]
    [Arguments("TAXI APP *TRIP", "Taxi App")]
    [Arguments("PAYPAL *SQ *CORNER CAFE", "Corner Cafe")]
    [Arguments("1234*CORNER CAFE", "Corner Cafe")]
    public async Task Name_PaymentServicesAndOrderNumbers_AreTakenOff(string description, string expected)
    {
        // Act
        string name = NameInEnglish(description);

        // Assert
        await Assert.That(name).IsEqualTo(expected);
    }

    [Test]
    [Arguments("CARD PAYMENT TO SQ *CORNER CAFE ON 05 DEC", "Corner Cafe")]
    [Arguments("CONTACTLESS GROCER STORES 3456 SOMETOWN GB ON 04 DEC", "Grocer Stores Sometown")]
    [Arguments("POS 1234 05DEC26 PETROL STATION 0042 ****9876 GB", "Petrol Station")]
    public async Task Name_EverythingTogether_LeavesThePlace(string description, string expected)
    {
        // Act
        string name = NameInEnglish(description);

        // Assert
        await Assert.That(name).IsEqualTo(expected);
    }

    [Test]
    [Arguments("MARKS & SONS", "Marks & Sons")]
    [Arguments("ONLINE-SHOP.COM", "Online-Shop.Com")]
    [Arguments("- CORNER SHOP -", "Corner Shop")]
    public async Task Name_PunctuationInTheName_IsKept(string description, string expected)
    {
        // Act
        string name = NameInEnglish(description);

        // Assert
        await Assert.That(name).IsEqualTo(expected);
    }

    [Test]
    [Arguments("7ELEVENSHOP", "Elevenshop")]
    [Arguments("12345", "12345")]
    [Arguments("****", "****")]
    public async Task Name_NothingLeft_FallsBack(string description, string expected)
    {
        // Act
        string name = NameInEnglish(description);

        // Assert
        await Assert.That(name).IsEqualTo(expected);
    }

    [Test]
    public async Task Name_SameShopDifferentDays_IsTheSamePlace()
    {
        // Act
        string first = NameInEnglish("CARD PAYMENT TO CORNER SHOP 1234 ON 01 DEC");
        string second = NameInEnglish("CONTACTLESS CORNER SHOP 5678 ON 05 DEC GB");

        // Assert
        await Assert.That(PlaceNames.Key(first)).IsEqualTo(PlaceNames.Key(second));
    }

    [Test]
    [Arguments("Corner shop", "CORNERSHOP")]
    [Arguments("CORNER-SHOP!", "CORNERSHOP")]
    [Arguments("Shop 2", "SHOP2")]
    [Arguments("", "")]
    public async Task Key_IsLettersAndDigitsInCapitals(string name, string expected)
    {
        // Act
        string key = PlaceNames.Key(name);

        // Assert
        await Assert.That(key).IsEqualTo(expected);
    }

    /// <summary>
    /// The place's name in British English, as title case follows the culture.
    /// </summary>
    private static string NameInEnglish(string description)
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("en-GB");

        try
        {
            return PlaceNames.Name(description);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
