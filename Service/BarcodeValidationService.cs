using System;
using System.Linq;
using System.Text.RegularExpressions;
using GroCartAPI.IService;

namespace GroCartAPI.Service
{
    public class BarcodeValidationService : IBarcodeValidationService
    {
        public BarcodeValidationResult Validate(string rawBarcode)
        {
            if (string.IsNullOrWhiteSpace(rawBarcode))
            {
                return new BarcodeValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "Barcode string is empty."
                };
            }

            // Strip spaces, dashes, leading/trailing non-alphanumeric
            string clean = Regex.Replace(rawBarcode.Trim(), @"[\s\-]", "");

            if (!clean.All(char.IsDigit))
            {
                return new BarcodeValidationResult
                {
                    IsValid = false,
                    CleanBarcode = clean,
                    ErrorMessage = "Barcode contains non-numeric characters."
                };
            }

            string standardType = clean.Length switch
            {
                8 => "EAN-8",
                12 => "UPC-A",
                13 => "EAN-13",
                14 => "GTIN-14",
                _ => "CUSTOM"
            };

            bool isChecksumValid = false;
            if (clean.Length is 8 or 12 or 13 or 14)
            {
                isChecksumValid = IsGs1ChecksumValid(clean);
            }

            string? countryPrefix = null;
            if (clean.Length == 13)
            {
                if (clean.StartsWith("890")) countryPrefix = "India (GS1 India)";
                else if (clean.StartsWith("500") || clean.StartsWith("509")) countryPrefix = "United Kingdom";
                else if (clean.StartsWith("400") || clean.StartsWith("440")) countryPrefix = "Germany";
                else if (clean.StartsWith("00") || clean.StartsWith("09")) countryPrefix = "USA / Canada";
                else if (clean.StartsWith("690") || clean.StartsWith("699")) countryPrefix = "China";
            }

            return new BarcodeValidationResult
            {
                IsValid = isChecksumValid || clean.Length >= 6,
                CleanBarcode = clean,
                StandardType = standardType,
                CountryPrefix = countryPrefix,
                ErrorMessage = isChecksumValid ? null : "Checksum calculation warning: check digit did not match standard GS1 modulo-10 algorithm."
            };
        }

        public bool IsGs1ChecksumValid(string barcode)
        {
            if (string.IsNullOrEmpty(barcode) || barcode.Length < 8) return false;

            int sum = 0;
            // Iterate from right (excluding check digit) to left
            int checkDigit = barcode[^1] - '0';
            bool multiplyByThree = true;

            for (int i = barcode.Length - 2; i >= 0; i--)
            {
                int digit = barcode[i] - '0';
                sum += digit * (multiplyByThree ? 3 : 1);
                multiplyByThree = !multiplyByThree;
            }

            int calculatedCheck = (10 - (sum % 10)) % 10;
            return calculatedCheck == checkDigit;
        }
    }
}

