// 
// Copyright (c) NickAc. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;

namespace NickAc.LightPOS.Backend.Currency
{
    /// <summary>
    /// The payment methods of the application, given explicitly by the composition in Program.
    /// </summary>
    /// <remarks>
    /// Payment methods used to be discovered with MEF in every assembly of the working directory,
    /// so any DLL placed there was loaded and run (S2).
    /// </remarks>
    public class CurrencyManager
    {
        public CurrencyManager(IEnumerable<AbstractCurrency> currencies)
        {
            Currencies = currencies.ToList();
        }

        public List<AbstractCurrency> Currencies { get; }

        public void LoadCurrencies()
        {
            foreach (var currency in Currencies) currency.Init();
        }
    }
}
