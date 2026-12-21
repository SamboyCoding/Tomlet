using System;
using Tomlet.Exceptions;
using Tomlet.Models;
using Tomlet.Tests.TestModelClasses;
using Xunit;

namespace Tomlet.Tests;

public class ExceptionTests
{
    private TomlDocument GetDocument(string resource) => new TomlParser().Parse(resource);
    private TomlDocument GetDocument10(string resource) => new TomlParser(new TomlParserOptions { SpecVersion = TomlSpecVersion.Toml1_0 }).Parse(resource);
    
    private static void AssertThrows<T>(Action what) where T: Exception
    {
        Assert.Throws<T>(() =>
        {
            try
            {
                what();
            }
            catch (Exception e)
            {
                var _ = e.Message; //Call this for coverage idc
                throw;
            }
        });
    }

    private static void AssertThrows<T>(Func<object> what) where T: Exception
    {
        Assert.Throws<T>(() =>
        {
            try
            {
                what();
            }
            catch (Exception e)
            {
                var _ = e.Message; //Call this for coverage idc
                throw;
            }
        });
    }

    [Fact]
    public void InvalidInlineTablesThrow() => 
        AssertThrows<InvalidTomlInlineTableException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlBadInlineTableExample));

    [Fact]
    public void InvalidEscapesThrow() =>
        AssertThrows<InvalidTomlEscapeException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlBadEscapeExample));
    
    [Fact]
    public void InvalidNumbersThrow() => 
        AssertThrows<InvalidTomlNumberException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlBadNumberExample));
    
    [Fact]
    public void InvalidDatesThrow() =>
        AssertThrows<InvalidTomlDateTimeException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlBadDateExample));
    
    [Fact]
    public void TruncatedFilesThrow() =>
        AssertThrows<TomlEndOfFileException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlTruncatedFileExample));

    [Fact]
    public void MissingKeysThrow() =>
        AssertThrows<NoTomlKeyException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlMissingKeyExample));
    
    [Fact]
    public void TimesWithOffsetsButNoDateThrow() =>
        AssertThrows<TimeOffsetOnTomlDateOrTimeException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlLocalTimeWithOffsetExample));
    
    [Fact]
    public void IncorrectlyFormattedArraysThrow() =>
        AssertThrows<TomlArraySyntaxException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlBadArrayExample));
    
    [Fact]
    public void DateTimesWithNoSeparatorThrow() =>
        AssertThrows<TomlDateTimeMissingSeparatorException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlDateTimeWithNoSeparatorExample));
    
    [Fact]
    public void DatesWithUnnecessarySeparatorThrow() =>
        AssertThrows<TomlDateTimeUnnecessarySeparatorException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlUnnecessaryDateTimeSeparatorExample));
    
    [Fact]
    public void ImplyingAValueIsATableViaDottedKeyInADocumentWhenItIsNotThrows() =>
        AssertThrows<TomlDottedKeyParserException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlBadDottedKeyExample));

    [Fact]
    public void ImplyingAValueIsATableViaDottedKeyWhenItIsNotThrows()
    {
        var doc = GetDocument(TestResources.ArrayOfEmptyStringTestInput);
        AssertThrows<TomlDottedKeyException>(() => doc.Put("Array.a", "foo"));
    }
    
    [Fact]
    public void BadEnumValueThrows() =>
        AssertThrows<TomlEnumParseException>(() => TomletMain.To<TomlTestClassWithEnum>(DeliberatelyIncorrectTestResources.TomlBadEnumExample));

    [Fact]
    public void ReDefiningASubTableAsASubTableArrayThrowsAnException() => 
        AssertThrows<TomlKeyRedefinitionException>(() => GetDocument(DeliberatelyIncorrectTestResources.ReDefiningSubTableAsSubTableArrayTestInput));

    [Fact]
    public void RedefiningAKeyAsATableNameThrowsAnException() => 
        AssertThrows<TomlKeyRedefinitionException>(() => GetDocument(DeliberatelyIncorrectTestResources.KeyRedefinitionViaTableTestInput));
    
    [Fact]
    public void RedefiningAnEnumKeyAsATableEntryThrowsAnException() => 
        AssertThrows<TomlTableRedefinitionException>(() => GetDocument(DeliberatelyIncorrectTestResources.EnumKeyRedefinitionViaTableTestInput));
    
    [Fact]
    public void DefiningATableArrayWithTheSameNameAsATableThrowsAnException() => 
        AssertThrows<TomlTableArrayAlreadyExistsAsNonArrayException>(() => GetDocument(DeliberatelyIncorrectTestResources.DefiningAsArrayWhenAlreadyTableTestInput));

    [Fact]
    public void ReDefiningAnArrayAsATableArrayThrowsAnException() => 
        AssertThrows<TomlNonTableArrayUsedAsTableArrayException>(() => GetDocument(DeliberatelyIncorrectTestResources.ReDefiningAnArrayAsATableArrayIsAnErrorTestInput));
    
    [Fact]
    public void InlineTablesWithNewlinesThrowAnException() => 
        AssertThrows<NewLineInTomlInlineTableException>(() => GetDocument10(DeliberatelyIncorrectTestResources.TomlInlineTableWithNewlineExample));
    
    [Fact]
    public void DoubleDottedKeysThrowAnException() => 
        AssertThrows<TomlDoubleDottedKeyException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlDoubleDottedKeyExample));
    
    [Fact]
    public void MissingTheCommaInAnInlineTableThrows() => 
        AssertThrows<TomlInlineTableSeparatorException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlInlineTableWithMissingSeparatorExample));

    [Fact]
    public void ConvertingAPrimitiveToADocumentThrows() =>
        AssertThrows<TomlPrimitiveToDocumentException>(() => TomletMain.DocumentFrom("hello"));
    
    [Fact]
    public void BadTomlStringThrows() =>
        AssertThrows<TomlStringException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlBadStringExample));

    [Fact]
    public void TripleQuotedKeysThrow() => 
        AssertThrows<TomlTripleQuotedKeyException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlTripleQuotedKeyExample));
    
    [Fact]
    public void WhitespaceInKeyThrows() => 
        AssertThrows<TomlWhitespaceInKeyException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlWhitespaceInKeyExample));
    
    [Fact]
    public void MissingEqualsSignThrows() => 
        AssertThrows<TomlMissingEqualsException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlMissingEqualsExample));
    
    [Fact]
    public void TripleSingleQuoteInStringThrows() => 
        AssertThrows<TripleQuoteInTomlMultilineLiteralException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlTripleSingleQuoteInStringExample));
    
    [Fact]
    public void TripleDoubleQuoteInStringThrows() => 
        AssertThrows<TripleQuoteInTomlMultilineSimpleStringException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlTripleDoubleQuoteInStringExample));
    
    [Fact]
    public void UnterminatedKeyThrows() => 
        AssertThrows<UnterminatedTomlKeyException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlUnterminatedQuotedKeyExample));
    
    [Fact]
    public void UnterminatedStringThrows() =>
        AssertThrows<UnterminatedTomlStringException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlUnterminatedStringExample));
    
    [Fact]
    public void UnterminatedTableArrayThrows() => 
        AssertThrows<UnterminatedTomlTableArrayException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlUnterminatedTableArrayExample));
    
    [Fact]
    public void UnterminatedTableNameThrows() => 
        AssertThrows<UnterminatedTomlTableNameException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlUnterminatedTableExample));
    
    [Fact]
    public void AttemptingToModifyInlineTablesThrowsAnException() => 
        AssertThrows<TomlTableLockedException>(() => GetDocument(DeliberatelyIncorrectTestResources.InlineTableLockedTestInput));
    
    [Fact]
    public void ReDefiningATableThrowsAnException() => 
        AssertThrows<TomlTableRedefinitionException>(() => GetDocument(DeliberatelyIncorrectTestResources.TableRedefinitionTestInput));
    
    [Fact]
    public void UnicodeControlCharsThrowAnException() => 
        AssertThrows<TomlUnescapedUnicodeControlCharException>(() => GetDocument(DeliberatelyIncorrectTestResources.TomlNullBytesExample));

    //These are all runtime mistakes on otherwise-valid TOML documents, so they aren't in the DeliberatelyIncorrectTestResources file.
    
    [Fact]
    public void UnInstantiableObjectsThrow() => 
        AssertThrows<TomlInstantiationException>(() => TomletMain.To<IConvertible>(""));

    [Fact]
    public void MultipleParameterizedConstructorsThrow() =>
        AssertThrows<TomlInstantiationException>(() => TomletMain.To<ClassWithMultipleParameterizedConstructors>(""));
    
    [Fact]
    public void AbstractClassDeserializationThrows() =>
        AssertThrows<TomlInstantiationException>(() => TomletMain.To<AbstractClass>(""));
    
    [Fact]
    public void MismatchingTypesInPrimitiveMappingThrows() => 
        AssertThrows<TomlTypeMismatchException>(() => TomletMain.To<float>(GetDocument("MyFloat = \"hello\"").GetValue("MyFloat")));

    [Fact]
    public void GettingAValueWhichDoesntExistThrows() =>
        AssertThrows<TomlNoSuchValueException>(() => GetDocument("MyString = \"hello\"").GetValue("MyFloat"));
    
    [Fact]
    public void MismatchingTypesInDeserializationThrow() => 
        AssertThrows<TomlPropertyTypeMismatchException>(() => TomletMain.To<SimplePropertyTestClass>("MyFloat = \"hello\""));

    [Fact]
    public void AskingATableForTheValueAssociatedWithAnInvalidKeyThrows() =>
        AssertThrows<InvalidTomlKeyException>(() => GetDocument("").GetBoolean("\"I am invalid'"));
    
    [Fact]
    public void SettingAnInlineCommentToIncludeANewlineThrows() => 
        AssertThrows<TomlNewlineInInlineCommentException>(() => TomlDocument.CreateEmpty().Comments.InlineComment = "hello\nworld");

    [Fact]
    public void BadKeysThrow()
    {
        var doc = GetDocument("");
        
        //A key with both quotes
        AssertThrows<InvalidTomlKeyException>(() => doc.GetLong("\"hello'"));
    }

    [Theory]
    [InlineData("a = 01")]
    [InlineData("a = -01")]
    [InlineData("a = 0X1")]
    [InlineData("a = 0O1")]
    [InlineData("a = 0B1")]
    [InlineData("a = 03.14")]
    [InlineData("a = 1.")]
    [InlineData("a = -.5")]
    [InlineData("a = 1_.2")]
    [InlineData("a = 1._2")]
    [InlineData("a = 1e_2")]
    [InlineData("a = 1_e2")]
    public void InvalidToml10NumbersThrow(string input) =>
        AssertThrows<InvalidTomlNumberException>(() => GetDocument(input));

    [Theory]
    [InlineData("a = \"\\ue\"")]
    [InlineData("a = \"\\U0000\"")]
    [InlineData("a = \"\\uD801\"")]
    [InlineData("a = \"\"\"\\uD801\"\"\"")]
    [InlineData("a = \"\"\"\\Ux\"\"\"")]
    public void InvalidUnicodeEscapesThrow(string input) =>
        AssertThrows<InvalidTomlEscapeException>(() => GetDocument(input));

    [Theory]
    [InlineData("a = \"\"\"unterminated")]
    [InlineData("a = '''unterminated")]
    [InlineData("a = \"\"\"\\\"\"\"")]
    public void UnterminatedMultilineStringsThrow(string input) =>
        AssertThrows<UnterminatedTomlStringException>(() => GetDocument(input));

    [Theory]
    [InlineData("a = [")]
    [InlineData("a = {")]
    public void UnclosedCollectionThrows(string input) =>
        AssertThrows<TomlEndOfFileException>(() => GetDocument(input));

    [Fact]
    public void TrailingCommaInToml10InlineTableThrows() =>
        AssertThrows<TomlInlineTableSeparatorException>(() => GetDocument10("a = { b = 1, }"));

    [Fact]
    public void DoubleCommaInInlineTableThrows() =>
        AssertThrows<InvalidTomlInlineTableException>(() => GetDocument("a = { b = 1,, c = 2 }"));

    [Theory]
    [InlineData("[fruit]\napple.color = \"red\"\n[fruit.apple]")]
    [InlineData("[a.b.c]\nz = 9\n[a]\nb.c.t = 1")]
    public void InvalidDottedKeyTableRedefinitionsThrow(string input) =>
        AssertThrows<TomlTableRedefinitionException>(() => GetDocument(input));

    [Fact]
    public void ExtendingInlineTableWithSubTableHeaderThrows() =>
        AssertThrows<TomlTableLockedException>(() => GetDocument("a = {}\n[a.b]"));

    [Theory]
    [InlineData("! = 1")]
    [InlineData("bare!key = 1")]
    [InlineData("[bare!key]")]
    [InlineData("μ = 1")]
    [InlineData("\u3000foo = 1")]
    public void InvalidBareKeyCharactersThrow(string input) =>
        AssertThrows<InvalidTomlKeyException>(() => GetDocument(input));

    [Theory]
    [InlineData("a = 1\r")]
    [InlineData("a = 1 # \f")]
    [InlineData("\f")]
    [InlineData("\v")]
    public void BareCrAndForbiddenControlCharsThrow(string input) =>
        AssertThrows<TomlUnescapedUnicodeControlCharException>(() => GetDocument(input));

    [Theory]
    [InlineData("a = 24:00:00")]
    [InlineData("a = 17:45")]
    [InlineData("a = 1:32:00")]
    [InlineData("a = 1997-09-09T09:09:09+09")]
    public void InvalidToml10DateTimesThrow(string input) =>
        AssertThrows<InvalidTomlDateTimeException>(() => GetDocument10(input));

    [Fact]
    public void ThreeDigitYearThrows() =>
        AssertThrows<InvalidTomlNumberException>(() => GetDocument("a = 199-09-09"));
}